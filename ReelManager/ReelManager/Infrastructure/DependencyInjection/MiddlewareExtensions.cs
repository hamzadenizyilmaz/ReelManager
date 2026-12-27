using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using ReelManager.Contracts.Configuration;
using ReelManager.Infrastructure.SignalR;
using ReelManager.Middleware;

namespace ReelManager.Infrastructure.DependencyInjection;

public static class MiddlewareExtensions
{
    public static WebApplication UseReelManagerPipeline(this WebApplication app)
    {
        var proxyOpts = app.Services.GetRequiredService<IOptions<ReverseProxyOptions>>().Value;
        if (proxyOpts.KnownProxies.Length > 0 || proxyOpts.KnownNetworks.Length > 0)
        {
            var fh = new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto,
                ForwardLimit = Math.Clamp(proxyOpts.ForwardLimit, 1, 5)
            };
            foreach (var proxy in proxyOpts.KnownProxies)
                if (IPAddress.TryParse(proxy, out var ip)) fh.KnownProxies.Add(ip);
            foreach (var network in proxyOpts.KnownNetworks)
                if (System.Net.IPNetwork.TryParse(network, out var range)) fh.KnownIPNetworks.Add(range);
            app.UseForwardedHeaders(fh);
        }

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<OperationAuditMiddleware>();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseStatusCodePages(async page =>
        {
            var ctx = page.HttpContext;
            if (!ctx.Request.Path.StartsWithSegments("/api")) return;
            var code = ctx.Response.StatusCode switch
            {
                400 => "BAD_REQUEST", 401 => "UNAUTHORIZED", 403 => "FORBIDDEN", 404 => "API_ENDPOINT_NOT_FOUND",
                405 => "METHOD_NOT_ALLOWED", 413 => "TOO_LARGE", 415 => "MEDIA_TYPE", 429 => "RATE_LIMIT", _ => null
            };
            if (code is not null) await ErrorCatalog.WriteAsync(ctx, code, ctx.Response.StatusCode);
        });
        app.UseMiddleware<SecurityShieldMiddleware>();

        // Backend-enforced Installer Lock: block all /api/installer/* endpoints except /status once installed
        app.Use(async (ctx, next) =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api/installer", StringComparison.OrdinalIgnoreCase) &&
                !ctx.Request.Path.Equals("/api/installer/status", StringComparison.OrdinalIgnoreCase))
            {
                var settings = ctx.RequestServices.GetRequiredService<IAppSettingsService>();
                if (settings.IsInstalled)
                {
                    await ErrorCatalog.WriteAsync(ctx, "INSTALLER_LOCKED", 403);
                    return;
                }
            }
            await next();
        });

        var secOpts = app.Services.GetRequiredService<IOptions<SecurityOptions>>().Value;
        if (secOpts.EnableHsts)
        {
            app.UseHsts();
        }

        app.UseCors("ReelManagerCors");

        var swaggerOpts = app.Services.GetRequiredService<IOptions<SwaggerOptions>>().Value;
        if (swaggerOpts.Enabled)
        {
            app.UseSwagger(c => { c.RouteTemplate = "api/{documentName}.json"; });
            app.MapGet("/api/openapi.json", () => Results.Redirect("/api/reelmanager.json")).ExcludeFromDescription();
            app.UseSwaggerUI(c =>
            {
                c.RoutePrefix = "api/docs";
                c.SwaggerEndpoint("/api/reelmanager.json", $"ReelManager API {ApplicationOptions.Current}");
                c.DocumentTitle = "ReelManager API Documentation";
            });
        }

        app.UseDefaultFiles();
        app.UseStaticFiles(new StaticFileOptions
        {
            OnPrepareResponse = ctx =>
            {
                if (ctx.File.Name.Equals("index.html", StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Context.Response.Headers.CacheControl = "no-cache, no-store, must-revalidate";
                }
                else if (ctx.Context.Request.Path.StartsWithSegments("/assets"))
                {
                    ctx.Context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                }
            }
        });

        app.UseRouting();
        app.UseRateLimiter();
        if (secOpts.EnableCsrfProtection)
        {
            app.Use(async (ctx, next) =>
            {
                var request = ctx.Request;
                var cookie = ctx.RequestServices.GetRequiredService<IOptionsMonitor<AuthenticationOptions>>().CurrentValue.Cookie;
                if (request.Path.StartsWithSegments("/api") && request.Cookies.ContainsKey(cookie.Name) &&
                    !HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) &&
                    !HttpMethods.IsOptions(request.Method) && !request.Headers.ContainsKey("Authorization") &&
                    !request.Headers.ContainsKey("X-Api-Key") && request.Headers["X-ReelManager-Client"] != "web")
                {
                    await ErrorCatalog.WriteAsync(ctx, "FORBIDDEN", 403);
                    return;
                }
                await next();
            });
        }
        var gate = app.Services.GetRequiredService<Services.Backup.MaintenanceGate>();
        var schemaGate = app.Services.GetRequiredService<Services.Operations.SchemaGate>();
        app.Use(async (ctx, next) =>
        {
            // Notification sockets stay open for hours and must not block a restore.
            if (ctx.Request.Path.StartsWithSegments("/hubs"))
            {
                await next();
                return;
            }
            if (!gate.TryEnter())
            {
                await ErrorCatalog.WriteAsync(ctx, "MAINTENANCE_BUSY", 503);
                return;
            }
            try
            {
                if (!Services.Operations.SchemaGate.IsOpen(ctx.Request.Path) && !await schemaGate.IsCurrentAsync(ctx.RequestAborted))
                    await ErrorCatalog.WriteAsync(ctx, "SCHEMA_OUTDATED", 503);
                else await next();
            }
            finally { gate.Exit(); }
        });
        app.UseAuthentication();
        app.Use(async (ctx, next) =>
        {
            if (ctx.Items["PasswordChangeRequired"] is true)
            {
                var endpoint = ctx.GetEndpoint();
                var action = endpoint?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
                var permitted = action?.ControllerName switch
                {
                    "Account" => action.ActionName is "GetProfile" or "ChangePassword",
                    "Auth" => action.ActionName is "Login" or "Logout" or "Refresh" or "ForgotPassword" or "ResetPassword",
                    "Installer" => action.ActionName == "GetStatus",
                    _ => false
                };
                if (!permitted && (ctx.Request.Path.StartsWithSegments("/api") || ctx.Request.Path.StartsWithSegments("/hubs")))
                {
                    await ErrorCatalog.WriteAsync(ctx, "PASSWORD_CHANGE_REQUIRED", 403);
                    return;
                }
            }
            await next();
        });
        app.UseAuthorization();

        app.MapGet("/api", (IAppSettingsService settings) =>
            Results.Ok(ApiResponse<object>.Ok(new
            {
                Name = settings.Application.Name,
                Version = settings.Application.Version,
                Installed = settings.IsInstalled,
                License = "AGPL-3.0",
                Docs = "/api/docs"
            }))).AllowAnonymous();

        app.MapControllers();
        app.MapHub<NotificationHub>("/hubs/notifications");

        // Unknown /api/* MUST return RFC 9457 JSON 404, NEVER index.html
        app.Map("/api/{**catchAll}", UnmatchedApiRoute.HandleAsync);

        // React SPA fallback for non-API routes
        app.MapFallback(async ctx =>
        {
            var indexPath = Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html");
            if (File.Exists(indexPath))
            {
                ctx.Response.ContentType = "text/html; charset=utf-8";
                await ctx.Response.SendFileAsync(indexPath);
            }
            else
            {
                ctx.Response.StatusCode = StatusCodes.Status200OK;
                ctx.Response.ContentType = "text/plain; charset=utf-8";
                await ctx.Response.WriteAsync("ReelManager API is running. Build ClientApp into wwwroot or run Vite dev server.");
            }
        });

        return app;
    }
}
