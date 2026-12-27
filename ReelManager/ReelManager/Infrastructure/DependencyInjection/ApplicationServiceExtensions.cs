using ReelManager.Infrastructure.SignalR;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.DAL.Connections;
using ReelManager.DAL.Schema;
using ReelManager.DAL.Transactions;
using ReelManager.Infrastructure.Authentication;
using ReelManager.Infrastructure.Authorization;
using ReelManager.Infrastructure.BackgroundServices;
using ReelManager.Infrastructure.Configuration;
using ReelManager.Services.Authentication;
using ReelManager.Services.Backup;
using ReelManager.Services.BOM;
using ReelManager.Services.Components;
using ReelManager.Services.Configuration;
using ReelManager.Services.Dashboard;
using ReelManager.Services.Database;
using ReelManager.Services.Installer;
using ReelManager.Services.Inventory;
using ReelManager.Services.Production;
using ReelManager.Services.Purchasing;
using ReelManager.Services.Reels;
using ReelManager.Services.System;
using ReelManager.Services.Tools;
using ReelManager.Services.Updates;
using ReelManager.Services.Operations;
using ReelManager.Services.Webhooks;

namespace ReelManager.Infrastructure.DependencyInjection;

public static class ApplicationServiceExtensions
{
    public static IServiceCollection AddReelManagerCore(
        this IServiceCollection services,
        IConfiguration config,
        IWebHostEnvironment env,
        bool isCli)
    {
        services.AddReelManagerOptions(config);

        // Data Protection keys persisted outside Git
        var secOpts = config.GetSection(SecurityOptions.Section).Get<SecurityOptions>() ?? new SecurityOptions();
        var keysDir = Path.IsPathRooted(secOpts.DataProtectionKeysPath)
            ? secOpts.DataProtectionKeysPath
            : Path.Combine(env.ContentRootPath, secOpts.DataProtectionKeysPath);
        Directory.CreateDirectory(keysDir);
        services.AddDataProtection()
            .PersistKeysToFileSystem(new DirectoryInfo(keysDir))
            .SetApplicationName("ReelManager");

        // Single-Source-of-Truth Configuration Services
        services.AddSingleton<AtomicConfigurationWriter>();
        services.AddSingleton<IAppSettingsValidator, AppSettingsValidator>();
        services.AddSingleton<IAppSettingsService, AppSettingsService>();
        services.AddSingleton<AppSettingsMigrationService>();

        // DAL (Microsoft SQL Server via Microsoft.Data.SqlClient + Dapper + ADO.NET — NO Entity Framework)
        services.AddSingleton<IDbConnectionFactory, DbConnectionFactory>();
        services.AddSingleton<ITransactionManager, TransactionManager>();
        services.AddSingleton<IDatabaseSchemaManager, DatabaseSchemaManager>();

        // Application Services
        services.AddScoped<InstallerService>();
        services.AddScoped<AuthService>();
        services.AddScoped<PasswordResetService>();
        services.AddScoped<DashboardService>();
        services.AddScoped<ComponentService>();
        services.AddScoped<ComponentImportService>();
        services.AddScoped<ReelService>();
        services.AddScoped<InventoryService>();
        services.AddScoped<EngineeringService>();
        services.AddScoped<ProductionService>();
        services.AddScoped<ProcurementService>();
        services.AddScoped<ToolsAndReportingService>();
        services.AddScoped<SystemAdminService>();
        services.AddSingleton<MaintenanceGate>();
        services.AddSingleton<SchemaGate>();
        services.AddScoped<BackupService>();
        services.AddScoped<UpdateCenterService>();
        services.AddScoped<UserAdminService>();
        services.AddScoped<WebhookService>();
        services.AddScoped<HealthService>();
        services.AddScoped<MaintenanceService>();
        services.AddSingleton<JobMonitor>();
        services.AddSingleton<StockAnnouncer>();
        services.AddScoped<LegacyMigrationService>();

        services.AddHttpClient();
        services.AddMemoryCache();
        services.AddSignalR();

        if (!isCli)
        {
            services.AddHostedService<MaintenanceBackgroundService>();
            services.AddHostedService<WebhookDispatcher>();
        }

        services.AddControllers()
            .ConfigureApiBehaviorOptions(options =>
            {
                options.InvalidModelStateResponseFactory = action =>
                    new BadRequestObjectResult(ErrorCatalog.Create(action.HttpContext, "BAD_REQUEST", 400))
                    { ContentTypes = { "application/problem+json" } };
            })
            .AddJsonOptions(o =>
            {
                o.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
                o.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
                o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
                o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
                o.JsonSerializerOptions.Converters.Add(new UtcDateTimeConverter());
            });

        services.AddReelManagerAuthentication(config, secOpts);
        services.AddReelManagerRateLimiting(config);
        services.AddReelManagerCors(config);
        services.AddReelManagerOpenApi();

        return services;
    }

    private static void AddReelManagerAuthentication(this IServiceCollection services, IConfiguration config, SecurityOptions secOpts)
    {
        var authOpts = config.GetSection(ReelManager.Options.AuthenticationOptions.Section).Get<ReelManager.Options.AuthenticationOptions>() ?? new ReelManager.Options.AuthenticationOptions();

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = "SmartAuth";
            options.DefaultChallengeScheme = "SmartAuth";
        })
        .AddPolicyScheme("SmartAuth", "JWT or API Key", options =>
        {
            options.ForwardDefaultSelector = ctx =>
            {
                if (ctx.Request.Headers.ContainsKey(ApiKeyAuthenticationHandler.HeaderName) &&
                    !ctx.Request.Headers.ContainsKey("Authorization"))
                {
                    return ApiKeyAuthenticationHandler.SchemeName;
                }
                return JwtBearerDefaults.AuthenticationScheme;
            };
        })
        .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(ApiKeyAuthenticationHandler.SchemeName, _ => { })
        .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
        {
            options.RequireHttpsMetadata = secOpts.EnableHttps;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = authOpts.Jwt.Issuer,
                ValidateAudience = true,
                ValidAudience = authOpts.Jwt.Audience,
                ValidateIssuerSigningKey = true,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            };
            options.Events = new JwtBearerEvents
            {
                OnMessageReceived = ctx =>
                {
                    var cookieOpts = ctx.HttpContext.RequestServices.GetRequiredService<IOptionsMonitor<ReelManager.Options.AuthenticationOptions>>().CurrentValue.Cookie;
                    if (string.IsNullOrEmpty(ctx.Token) && !ctx.Request.Headers.ContainsKey("Authorization"))
                    {
                        if (ctx.Request.Cookies.TryGetValue(cookieOpts.Name, out var cookieToken) && !string.IsNullOrWhiteSpace(cookieToken))
                        {
                            ctx.Token = cookieToken;
                            ctx.HttpContext.Items["CookieSession"] = true;
                        }
                        else if (ctx.Request.Path.StartsWithSegments("/hubs") && ctx.Request.Query.TryGetValue("access_token", out var qToken))
                        {
                            ctx.Token = qToken;
                        }
                    }

                    var settings = ctx.HttpContext.RequestServices.GetRequiredService<IAppSettingsService>();
                    ctx.Options.TokenValidationParameters.IssuerSigningKey =
                        new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.JwtSigningKey));
                    return Task.CompletedTask;
                },
                OnTokenValidated = async ctx =>
                {
                    var userIdStr = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                    var sid = ctx.Principal?.FindFirstValue("sid");
                    var sstamp = ctx.Principal?.FindFirstValue("sstamp");
                    if (!long.TryParse(userIdStr, out var userId))
                    {
                        ctx.Fail("Invalid token subject.");
                        return;
                    }
                    var auth = ctx.HttpContext.RequestServices.GetRequiredService<AuthService>();
                    var (valid, changeRequired) = await auth.ValidateSessionAndStampAsync(userId, sid, sstamp);
                    if (valid && changeRequired) ctx.HttpContext.Items["PasswordChangeRequired"] = true;
                    if (!valid)
                    {
                        ctx.Fail("Session revoked or security stamp invalidated.");
                        return;
                    }
                    // Active browser sessions slide. Idle ones end after Authentication:Cookie:ExpirationMinutes.
                    var lifetime = ctx.SecurityToken.ValidTo - ctx.SecurityToken.ValidFrom;
                    if (ctx.HttpContext.Items.ContainsKey("CookieSession") && !ctx.Response.HasStarted &&
                        ctx.SecurityToken.ValidTo - DateTime.UtcNow < lifetime / 2 &&
                        await auth.RenewWebSessionAsync(userId, sid!) is string renewed)
                        SessionCookie.Append(ctx.HttpContext, ctx.HttpContext.RequestServices
                            .GetRequiredService<IOptionsMonitor<ReelManager.Options.AuthenticationOptions>>().CurrentValue.Cookie, renewed);
                }
            };
        });

        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
        services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        services.AddAuthorization(options => options.AddPolicy("UserSession", policy =>
            policy.RequireAuthenticatedUser().RequireClaim("sid")));
    }

    private static void AddReelManagerRateLimiting(this IServiceCollection services, IConfiguration config)
    {
        var rl = config.GetSection(RateLimitOptions.Section).Get<RateLimitOptions>() ?? new RateLimitOptions();
        services.AddRateLimiter(opt =>
        {
            opt.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            opt.AddPolicy("login", ctx => RateLimitPartition.GetFixedWindowLimiter(
                ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(5, rl.LoginPermitLimit),
                    Window = TimeSpan.FromSeconds(Math.Max(10, rl.WindowSeconds)),
                    QueueLimit = 0
                }));
            opt.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
                RateLimitPartition.GetFixedWindowLimiter(
                    ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = Math.Max(60, rl.ApiPermitLimit),
                        Window = TimeSpan.FromSeconds(Math.Max(10, rl.WindowSeconds)),
                        QueueLimit = 0
                    }));
        });
    }

    private static void AddReelManagerCors(this IServiceCollection services, IConfiguration config)
    {
        var cors = config.GetSection(CorsOptions.Section).Get<CorsOptions>() ?? new CorsOptions();
        services.AddCors(opt =>
        {
            opt.AddPolicy("ReelManagerCors", p =>
            {
                if (cors.AllowedOrigins.Length > 0)
                {
                    p.WithOrigins(cors.AllowedOrigins)
                     .AllowAnyHeader()
                     .AllowAnyMethod()
                     .AllowCredentials();
                }
            });
        });
    }

    private static void AddReelManagerOpenApi(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(c =>
        {
            c.SwaggerDoc("reelmanager", new OpenApiInfo
            {
                Title = "ReelManager API",
                Version = ApplicationOptions.Current,
                Description = "Open-source electronic component, physical reel, inventory, BOM, production, and procurement API (AGPL-3.0). Unversioned /api routes."
            });
            c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "JWT Bearer token (Desktop/CLI). Web SPA uses Secure HttpOnly cookie."
            });
            c.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Name = ApiKeyAuthenticationHandler.HeaderName,
                Description = "Scoped API Key"
            });
        });
    }
}
