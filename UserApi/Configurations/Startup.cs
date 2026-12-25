using Hangfire;
using Hangfire.Dashboard;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using System.Text.Json.Serialization;
using UserApi.Configuration;
using UserApi.Helper;
using UserApi.Services.Fulfillment;
using UserApi.Middlewares;
using UserApi.Services.Cache;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.SignalR.StackExchangeRedis;
using UserApi.Configurations.Options;
using UserApi.Core.Errors;
using UserApi.Services.Inventory;
using UserApi.Services.Outbox;
using UserApi.Services.Observability;
using UserApi.Services.Security;
using UserApi.Services.Icsco;
using StackExchange.Redis;

namespace UserApi
{
    public class Startup
    {
        public IConfiguration Configuration { get; }

        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public void ConfigureServices(IServiceCollection services)
        {
            if (Configuration["ReverseProxy:TrustedAddress"] is { Length: > 0 } proxy)
            {
                var address = IPAddress.Parse(proxy);
                services.Configure<ForwardedHeadersOptions>(options =>
                {
                    options.ForwardedHeaders = ForwardedHeaders.XForwardedProto;
                    options.KnownNetworks.Clear();
                    options.KnownProxies.Clear();
                    options.KnownProxies.Add(address);
                    options.ForwardLimit = 1;
                    // Require an address list so the middleware checks the immediate sender.
                    options.ForwardedHeaders |= ForwardedHeaders.XForwardedFor;
                    options.RequireHeaderSymmetry = true;
                });
            }

            services.AddOptions<CacheOptions>()
                .Bind(Configuration.GetSection(CacheOptions.SectionName))
                .Validate(options => options.DefaultTtlMinutes > 0, "Redis:DefaultTtlMinutes must be positive.")
                .Validate(options => options.TtlJitterPercent is >= 0 and <= 50, "Redis:TtlJitterPercent must be between 0 and 50.")
                .Validate(options => !options.Enabled || !string.IsNullOrWhiteSpace(options.ConnectionString), "Redis:ConnectionString is required when Redis is enabled.")
                .Validate(options => !options.Enabled || ConnectionMeetsSecurityRequirements(options.ConnectionString, options), "Redis cache connection must use TLS and a non-default ACL user when required.")
                .Validate(options => !options.Enabled || ConnectionMeetsSecurityRequirements(options.EffectiveCoordinationConnectionString, options), "Redis coordination connection must use TLS and a non-default ACL user when required.")
                .ValidateOnStart();
            var redis = Configuration.GetSection(CacheOptions.SectionName).Get<CacheOptions>() ?? new();
            services.AddSingleton<IRedisKeyFactory, RedisKeyFactory>();
            services.AddSingleton<IRedisCacheSerializer, RedisCacheSerializer>();
            services.AddSingleton<ICacheTtlPolicy, CacheTtlPolicy>();
            services.AddSingleton<IRedisConnectionProvider, RedisConnectionProvider>();
            services.AddSingleton<IRedisStore, RedisStore>();
            services.AddSingleton<IRedisRateLimitStore, RedisRateLimitStore>();
            services.AddSingleton<RedisTelemetry>();
            services.AddSingleton<IDistributedRateLimiter, RedisRateLimiter>();
            if (redis.Enabled)
            {
                services.AddSingleton<ICacheService, RedisCacheService>();
            }
            else
            {
                services.AddSingleton<ICacheService, NullCacheService>();
            }
            services.AddScoped<CacheInvalidationService>();

            // Add Core Services
            services.AddCoreServices(Configuration);
            if (redis.Enabled && redis.SignalRBackplaneEnabled)
            {
                services.AddSignalR().AddStackExchangeRedis();
                services.AddOptions<RedisOptions>()
                    .Configure<IRedisConnectionProvider, IRedisKeyFactory>((options, provider, keys) =>
                    {
                        options.ConnectionFactory = _ => provider.GetCoordinationConnectionAsync();
                        options.Configuration.ChannelPrefix = RedisChannel.Literal(
                            keys.Create("signalr", "backplane", "channel", "notification"));
                    });
            }

            // Add Swagger Configuration
            services.AddSwaggerConfiguration();

            // Add JWT Authentication
            services.AddJwtAuthentication(Configuration);
            services.AddAuthorization(options =>
            {
                options.AddPolicy(AuthorizationPolicies.CatalogRead,
                    policy => policy.RequireAuthenticatedUser());
                options.AddPolicy(AuthorizationPolicies.CatalogManage,
                    policy => policy.RequireRole("Admin", "Operator"));
                options.AddPolicy(AuthorizationPolicies.PricingManage,
                    policy => policy.RequireRole("Admin"));
                options.AddPolicy(AuthorizationPolicies.InventoryManage,
                    policy => policy.RequireRole("Admin", "Operator"));
                options.AddPolicy(AuthorizationPolicies.AdminAccess,
                    policy => policy.RequireRole("Admin"));
            });

            // Configure Hangfire
            services.AddHangfireConfiguration(Configuration);
            services.AddHttpContextAccessor();
            // Add CORS Configuration
            services.AddCorsConfiguration();

            // Add Controllers with cycle-safe JSON as a fallback safety net
            services.AddControllers()
                .AddJsonOptions(options =>
                {
                    options.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles;
                    options.JsonSerializerOptions.PropertyNamingPolicy =
                        System.Text.Json.JsonNamingPolicy.CamelCase;
                });
            services.Configure<Microsoft.AspNetCore.Mvc.ApiBehaviorOptions>(options =>
            {
                options.InvalidModelStateResponseFactory = ApiValidationProblemFactory.Create;
            });


        }

        private static bool ConnectionMeetsSecurityRequirements(string connectionString, CacheOptions options)
        {
            if (!options.RequireTls && !options.RequireAclUser)
                return true;

            try
            {
                var parsed = ConfigurationOptions.Parse(connectionString);
                if (options.RequireTls && !parsed.Ssl)
                    return false;
                if (options.RequireAclUser &&
                    (string.IsNullOrWhiteSpace(parsed.User) ||
                     string.Equals(parsed.User, "default", StringComparison.OrdinalIgnoreCase)))
                    return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            if (Configuration["ReverseProxy:TrustedAddress"] is { Length: > 0 })
                app.UseForwardedHeaders();

            if (env.IsDevelopment())
            {
                app.UseSwagger();
                app.UseSwaggerUI(c =>
                    c.SwaggerEndpoint("/swagger/v1/swagger.json", "User API v1"));
            }

            // Hangfire
            app.UseHangfireDashboard("/hangfire", new DashboardOptions
            {
                Authorization = new[] { new HangfireDashboardAuthorizationFilter() }
            });

            RecurringJob.AddOrUpdate<FulfillmentOrderStateSyncJob>(
                "fulfillment-order-state-sync",
                job => job.SyncOpenOrdersAsync(),
                "*/5 * * * *");

            var moduleOptions = app.ApplicationServices.GetRequiredService<IOptions<IcscoModuleOptions>>().Value;
            if (moduleOptions.Enabled)
            {
                RecurringJob.AddOrUpdate<IcscoModuleRecoveryJob>("icsco-module-recovery",
                    job => job.ExecuteAsync(CancellationToken.None), "*/5 * * * *");
                RecurringJob.AddOrUpdate<IcscoDesiredStateReconcileJob>("icsco-module-desired-state",
                    job => job.ExecuteAsync(CancellationToken.None), $"*/{Math.Max(1, moduleOptions.ReconcileIntervalSeconds / 60)} * * * *");
            }

            var outboxOptions = app.ApplicationServices
                .GetRequiredService<IOptions<OutboxOptions>>()
                .Value;

            if (outboxOptions.Enabled)
            {
                RecurringJob.AddOrUpdate<OutboxDispatchJob>(
                    "outbox-dispatch",
                    job => job.DispatchBatchAsync(CancellationToken.None),
                    outboxOptions.DispatcherCron);

                RecurringJob.AddOrUpdate<OutboxDispatchJob>(
                    "outbox-cleanup",
                    job => job.CleanupPublishedAsync(CancellationToken.None),
                    Cron.Daily);
            }

            var reservationOptions = app.ApplicationServices
                .GetRequiredService<IOptions<InventoryReservationOptions>>()
                .Value;

            if (reservationOptions.Enabled)
            {
                RecurringJob.AddOrUpdate<InventoryReservationExpirationJob>(
                    "inventory-reservation-expiration",
                    job => job.ReleaseExpiredReservationsAsync(CancellationToken.None),
                    reservationOptions.ExpirationJobCron);
            }

            // Middleware Pipeline
            app.UseMiddleware<InvariantCultureMiddleware>();
            app.UseMiddleware<ExceptionMiddleware>();

            app.UseRouting();
            app.UseCors();
            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapHub<NotificationHub>("/notificationHub");
                endpoints.MapControllers();
            });
        }


    }

    internal sealed class HangfireDashboardAuthorizationFilter : IDashboardAuthorizationFilter
    {
        public bool Authorize(DashboardContext context)
        {
            var httpContext = context.GetHttpContext();
            return httpContext.User.Identity?.IsAuthenticated == true &&
                   httpContext.User.IsInRole("Admin");
        }
    }
}
