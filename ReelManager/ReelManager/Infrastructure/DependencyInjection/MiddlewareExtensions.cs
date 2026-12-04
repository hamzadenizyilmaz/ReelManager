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
            app.UseForwardedHeaders(fh);
        }

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseMiddleware<SecurityHeadersMiddleware>();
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
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    ctx.Response.ContentType = "application/problem+json";
                    var err = new ErrorResponse
                    {
                        Title = "Installer Locked",
                        Status = 403,
                        Code = "INSTALLER_LOCKED",
                        Detail = "ReelManager is already installed and the installer is permanently locked.",
                        Instance = ctx.Request.Path,
                        CorrelationId = ctx.Items["CorrelationId"]?.ToString() ?? ctx.TraceIdentifier
                    };
                    await ctx.Response.WriteAsync(JsonSerializer.Serialize(err, JsonDefaults.Web));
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
                c.SwaggerEndpoint("/api/reelmanager.json", "ReelManager API 1.0.0");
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
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMiddleware<OperationAuditMiddleware>();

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

        // Unknown /api/* MUST return RFC 7807 JSON 404, NEVER index.html
        app.Map("/api/{**catchAll}", (HttpContext ctx) =>
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            ctx.Response.ContentType = "application/problem+json";
            var err = new ErrorResponse
            {
                Title = "Not Found",
                Status = 404,
                Code = "API_ENDPOINT_NOT_FOUND",
                Detail = $"API endpoint '{ctx.Request.Path}' was not found.",
                Instance = ctx.Request.Path,
                CorrelationId = ctx.Items["CorrelationId"]?.ToString() ?? ctx.TraceIdentifier
            };
            return ctx.Response.WriteAsync(JsonSerializer.Serialize(err, JsonDefaults.Web));
        });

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
