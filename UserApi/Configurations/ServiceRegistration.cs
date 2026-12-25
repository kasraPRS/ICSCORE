using System.Net;
using System.Net.Sockets;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces;
using UserApi.Core.Interfaces.Auth;
using UserApi.Core.Interfaces.Inventory;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Interfaces.Outbox;
using UserApi.Core.Interfaces.Payments;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models;
using UserApi.Core.Repositories;
using UserApi.Core.Services;
using UserApi.Core.Services.Fulfillment;
using UserApi.Data;
using UserApi.Data.Repositories;
using UserApi.Helper;
using UserApi.Helpers;
using UserApi.Services;
using UserApi.Services.Auth;
using UserApi.Services.Fleet;
using UserApi.Services.Fulfillment;
using UserApi.Services.Inventory;
using UserApi.Services.Orders;
using UserApi.Services.Observability;
using UserApi.Services.Outbox;
using UserApi.Services.Payments;
using UserApi.Services.Pricing;
using UserApi.Services.ServiceAreas;
using UserApi.Services.Icsco;
using UserApi.Integration.Messaging;
namespace UserApi.Configuration
{
    public static class ServiceRegistration
    {
        public static void AddCoreServices(this IServiceCollection services, IConfiguration configuration)
        {
            Console.WriteLine($"Fulfillment BaseUrl = '{configuration["Fulfillment:BaseUrl"]}'");

            var databaseConnectionString = configuration.GetConnectionString("DevConnection")
                ?? throw new InvalidOperationException("ConnectionStrings:DevConnection is required.");
            services.AddSingleton(_ =>
            {
                var dataSourceBuilder = new NpgsqlDataSourceBuilder(databaseConnectionString);
                dataSourceBuilder.UseNetTopologySuite();
                return dataSourceBuilder.Build();
            });
            services.AddDbContext<ApiDbContext>((provider, options) =>
                options.UseNpgsql(
                    provider.GetRequiredService<NpgsqlDataSource>(),
                    npgsql => npgsql.UseNetTopologySuite()));

            services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                if (string.Equals(configuration["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase))
                {
                    options.Password.RequireNonAlphanumeric = false;
                    // The local Compose seed job can opt out of uppercase validation.
                    options.Password.RequireUppercase = configuration.GetValue("AdminSeed:RequireUppercase", true);
                }
            })
                .AddEntityFrameworkStores<ApiDbContext>()
                .AddDefaultTokenProviders();

            services.AddScoped<IUserRepository, UserRepository>();
            services.AddScoped<IWalletRepository, WalletRepository>();
            services.AddScoped<IOtpRepository, OtpRepository>();
            services.AddScoped<IUserService, UserService>();
            services.AddScoped<IOtpService, OtpService>();

            services.AddScoped<ICardDetailRepository, CardDetailRepository>();
            services.AddScoped<ICardDetailService, CardDetailService>();
            services.AddScoped<IUserAddressService, UserAddressService>();
            services.AddScoped<IDeliveryScheduleRepository, DeliveryScheduleRepository>();
            services.AddScoped<IDeliveryScheduleService, DeliveryScheduleService>();
            services.AddScoped<IAdminDeliveryRepository, AdminDeliveryRepository>();
            services.AddScoped<IAdminDeliveryService, AdminDeliveryService>();
            services.AddScoped<FleetService>();
            services.AddScoped<FleetMissionService>();
            services.AddScoped<FleetSnapshotService>();
            services.AddScoped<IContactRepository, ContactRepository>();
            services.AddScoped<IContactService, ContactService>();
            services.AddScoped<IContactCommandRepository, ContactCommandRepository>();

            services.AddScoped<FulfillmentOrderStateSyncJob>();
            services.AddScoped<IInventoryReservationService, InventoryReservationService>();
            services.AddScoped<InventoryReservationExpirationJob>();
            services.AddScoped<IOrderStateMachine, OrderStateMachine>();
            services.AddScoped<OrderRegistrationService>();
            services.AddScoped<OrderExpirationJob>();
            services.AddScoped<IPricingEngine, PricingEngine>();
            services.AddScoped<IOutboxWriter, OutboxWriter>();
            services.AddScoped<IOutboxDispatcher, OutboxDispatcher>();
            services.AddScoped<IWalletPaymentService, WalletPaymentService>();
            services.AddScoped<IAuthSessionService, AuthSessionService>();
            services.AddSingleton<OperationalTelemetry>();
            services.AddScoped<IOutboxEventHandler, LegacyFulfillmentRegistrationHandler>();
            services.AddScoped<IOutboxEventHandler, RefundCompletedAuditHandler>();
            services.AddScoped<OutboxDispatchJob>();

            services.AddSingleton<IJwtHelper, JwtHelper>();

            services.AddScoped<IProductRepository, ProductRepository>();
            services.AddScoped<IProductService, ProductService>();
            services.AddScoped<ICategoryService, CategoryService>();
            services.AddScoped<IFulfillmentIntegrationService, FulfillmentIntegrationService>();

            services.AddHttpClient<IFulfillmentClient, FulfillmentHttpClient>((sp, client) =>
            {
                var options = sp.GetRequiredService<IOptions<FulfillmentOptions>>().Value;

                if (string.IsNullOrWhiteSpace(options.BaseUrl))
                {
                    throw new InvalidOperationException("Fulfillment:BaseUrl is required.");
                }

                client.BaseAddress = new Uri(options.BaseUrl);
            });

            services.AddAutoMapper(_ => { }, typeof(ContactProfile).Assembly);
            services.AddSignalR();

            services.Configure<JwtConfig>(configuration.GetSection("JwtConfig"));
            services.AddSingleton(sp => sp.GetRequiredService<IOptions<JwtConfig>>().Value);

            //RabbitMQ
            services.Configure<RabbitMqOptions>(
                configuration.GetSection("RabbitMQ"));
            services.AddSingleton<IRabbitMqPublisher, RabbitMqPublisher>();
            services.AddScoped<IOutboxEventHandler, OperationalAssignmentReadyHandler>();

            // services.Configure<FulfillmentOptions>(configuration.GetSection("Fulfillment"));
            services.Configure<OutboxOptions>(configuration.GetSection(OutboxOptions.SectionName));
            services.Configure<InventoryReservationOptions>(configuration.GetSection(InventoryReservationOptions.SectionName));
            services.Configure<CardSecurityOptions>(configuration.GetSection(CardSecurityOptions.SectionName));
            services.AddOptions<AuthSessionOptions>()
                .Bind(configuration.GetSection(AuthSessionOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddScoped<ICardFingerprintService, CardFingerprintService>();
            services.AddOptions<PricingOptions>()
                .Bind(configuration.GetSection(PricingOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();
            services.AddOptions<ServiceAreaOptions>()
                .Bind(configuration.GetSection(ServiceAreaOptions.SectionName))
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddScoped<IServiceAreaGeometryService, ServiceAreaGeometryService>();
            services.AddScoped<IH3IndexService, H3IndexService>();
            services.AddScoped<ServiceAreaLookupService>();
            services.AddScoped<IServiceAreaLookupService, CachedServiceAreaLookupService>();
            services.AddScoped<IServiceAreaH3RebuildService, ServiceAreaH3RebuildService>();
            services.AddScoped<IServiceAreaService, ServiceAreaService>();

            services.AddMediatR(options =>
            {
                options.RegisterServicesFromAssembly(typeof(ServiceRegistration).Assembly);
            });

            services.AddOptions<IcscoOptions>()
                .Bind(configuration.GetSection(IcscoOptions.SectionName))
                .Validate(options => !options.Enabled || Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var uri) &&
                    uri.Scheme is "http" or "https", "Icsco:BaseUrl must be an absolute HTTP(S) URL when enabled.")
                .Validate(options => !options.Enabled || !string.IsNullOrWhiteSpace(options.ClientId),
                    "Icsco:ClientId is required when enabled.")
                .Validate(options => !options.Enabled || !string.IsNullOrWhiteSpace(options.ClientSecret),
                    "Icsco:ClientSecret is required when enabled.")
                .Validate(options => !options.Enabled || options.Scopes is { Length: > 0 },
                    "At least one Icsco:Scopes entry is required when enabled.")
                .ValidateOnStart();
            services.AddOptions<IcscoWebhookOptions>()
                .Bind(configuration.GetSection(IcscoWebhookOptions.SectionName))
                .Validate(options => !options.Enabled || !string.IsNullOrWhiteSpace(options.SigningSecret),
                    "IcscoWebhook:SigningSecret is required when enabled.")
                .ValidateOnStart();
            services.AddOptions<IcscoModuleOptions>()
                .Bind(configuration.GetSection(IcscoModuleOptions.SectionName))
                .Validate(options => !options.Enabled || options.TrustedKeys.Length >= options.RequiredReleaseSignatures,
                    "IcscoModules must configure at least the required number of locally trusted release keys when enabled.")
                .Validate(options => !options.Enabled || options.TrustPolicies.Length > 0,
                    "IcscoModules must configure at least one local module trust policy when enabled.")
                .Validate(options => !options.Enabled || options.AllowedArtifactRegistryHosts is { Length: > 0 },
                    "IcscoModules must configure at least one locally trusted artifact registry host when enabled.")
                .Validate(options => !options.Enabled || Path.IsPathFullyQualified(options.RuntimeBrokerSocketPath) &&
                    !options.RuntimeBrokerSocketPath.Contains("..", StringComparison.Ordinal),
                    "IcscoModules RuntimeBrokerSocketPath must be an absolute safe path when enabled.")
                .Validate(options => !options.Enabled || Path.IsPathFullyQualified(options.ArtifactRoot) &&
                    !options.ArtifactRoot.Contains("..", StringComparison.Ordinal),
                    "IcscoModules ArtifactRoot must be an absolute safe path when enabled.")
                .Validate(options => !options.Enabled || options.TrustPolicies.All(policy =>
                    policy.ExpectedSourceRepositories.Length > 0 && policy.ExpectedBuilders.Length > 0 && policy.ExpectedWorkflows.Length > 0),
                    "IcscoModules trust policies must pin source repository, builder and workflow identities when enabled.")
                .ValidateOnStart();
            services.AddHttpClient<IIcscoProviderClient, IcscoProviderClient>((provider, client) =>
            {
                var options = provider.GetRequiredService<IOptions<IcscoOptions>>().Value;
                client.BaseAddress = Uri.TryCreate(options.BaseUrl, UriKind.Absolute, out var baseAddress) ?
                    new Uri(baseAddress.AbsoluteUri.TrimEnd('/') + "/") : new Uri("http://localhost:8080/");
                client.Timeout = TimeSpan.FromSeconds(30);
            });
            services.AddScoped<IcscoWebhookReceiver>();
            services.AddScoped<IcscoDesiredStateReconcileJob>();
            services.AddScoped<IcscoModuleRecoveryJob>();
            services.AddScoped<IIcscoModuleInstaller, IcscoModuleInstaller>();
            services.AddSingleton<IModuleTrustEvaluator, LocalModuleTrustEvaluator>();
            services.AddSingleton<IModuleStager, SecureModuleStager>();
            services.AddScoped<IModuleCapabilityAuthorizer, ModuleRuntimeBroker>();
            services.AddScoped<IModuleGatewayAuthorizer, ModuleGatewayAuthorizer>();
            services.AddSingleton<IVerifiedModuleRuntimeBroker, UnixVerifiedModuleRuntimeBroker>();
            services.AddHttpClient("installed-module-runtime", client => client.Timeout = TimeSpan.FromSeconds(3));
            services.AddHttpClient("icsco-module-artifacts", (provider, client) =>
                    client.Timeout = TimeSpan.FromSeconds(provider.GetRequiredService<IOptions<IcscoModuleOptions>>().Value.DownloadTimeoutSeconds))
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    AllowAutoRedirect = false,
                    ConnectCallback = async (context, cancellationToken) =>
                    {
                        DnsEndPoint endpoint = context.DnsEndPoint;
                        IPAddress[] addresses = await Dns.GetHostAddressesAsync(endpoint.Host, cancellationToken);
                        IcscoModuleOptions moduleOptions = configuration.GetSection(IcscoModuleOptions.SectionName).Get<IcscoModuleOptions>() ?? new();
                        bool developmentLocal = string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase) &&
                            moduleOptions.AllowDevelopmentArtifactRegistry &&
                            (string.Equals(endpoint.Host, "host.docker.internal", StringComparison.OrdinalIgnoreCase) || IPAddress.TryParse(endpoint.Host, out IPAddress? parsed) && IPAddress.IsLoopback(parsed));
                        IPAddress? address = addresses.FirstOrDefault(address => developmentLocal || IsPublicArtifactRegistryAddress(address));
                        if (address is null) throw new HttpRequestException("Artifact registry destination is not public.");
                        Socket socket = new(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                        await socket.ConnectAsync(new IPEndPoint(address, endpoint.Port), cancellationToken);
                        return new NetworkStream(socket, ownsSocket: true);
                    }
                });
            services.AddSingleton<ITrustedArtifactRegistryClient, TrustedArtifactRegistryClient>();
            services.AddSingleton(TimeProvider.System);
        }

        private static bool IsPublicArtifactRegistryAddress(IPAddress address)
        {
            if (IPAddress.IsLoopback(address) || address.IsIPv6LinkLocal || address.IsIPv6SiteLocal || address.IsIPv6Multicast)
                return false;
            if (address.AddressFamily == AddressFamily.InterNetworkV6) return address.GetAddressBytes()[0] is not (0xfc or 0xfd);
            byte[] bytes = address.GetAddressBytes();
            return bytes[0] is not (0 or 10 or 127) && !(bytes[0] == 169 && bytes[1] == 254) &&
                !(bytes[0] == 172 && bytes[1] is >= 16 and <= 31) && !(bytes[0] == 192 && bytes[1] == 168);
        }
    }
}
