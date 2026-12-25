using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Npgsql;
using UserApi.Data;

namespace UserApi
{
    public class Program
    {
        private const long MigrationAdvisoryLockId = 7_264_684_683_690_001;

        public static async Task Main(string[] args)
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

            var migrationOnly = args.Contains("--migrate", StringComparer.Ordinal);
            var migrateAndSeed = args.Contains("--migrate-and-seed", StringComparer.Ordinal);
            var seedOnly = args.Contains("--seed", StringComparer.Ordinal);
            var hostArgs = args
                .Where(x => x is not "--migrate" and not "--migrate-and-seed" and not "--seed")
                .ToArray();
            using var host = CreateHostBuilder(hostArgs).Build();

            if (migrationOnly || migrateAndSeed || seedOnly)
            {
                await RunMigrationsAsync(host.Services, migrate: !seedOnly, seed: migrateAndSeed || seedOnly);
                return;
            }

            await host.RunAsync();
        }

        public static IHostBuilder CreateHostBuilder(string[] args) =>
            Host.CreateDefaultBuilder(args)
                .ConfigureWebHostDefaults(webBuilder =>
                {
                    webBuilder.UseStartup<Startup>();
                });

        private static async Task RunMigrationsAsync(IServiceProvider services, bool migrate, bool seed)
        {
            await using var scope = services.CreateAsyncScope();
            var scopedServices = scope.ServiceProvider;
            var db = scopedServices.GetRequiredService<ApiDbContext>();
            var logger = scopedServices.GetRequiredService<ILogger<Program>>();
            // NpgsqlDataSource intentionally omits secrets when EF exposes its connection string.
            // The migration/seed lock must use the original injected connection string instead.
            var configuration = scopedServices.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("DevConnection")
                ?? throw new InvalidOperationException("The PostgreSQL connection string is not configured.");

            await using var lockConnection = new NpgsqlConnection(connectionString);
            await lockConnection.OpenAsync();
            await using var acquireLock = new NpgsqlCommand(
                "SELECT pg_advisory_lock(@lock_id)",
                lockConnection);
            acquireLock.Parameters.AddWithValue("lock_id", MigrationAdvisoryLockId);
            await acquireLock.ExecuteNonQueryAsync();

            try
            {
                if (migrate)
                {
                    logger.LogInformation(
                        "Acquired PostgreSQL advisory lock {MigrationLockId}; applying database migrations.",
                        MigrationAdvisoryLockId);
                    await db.Database.MigrateAsync();
                }

                if (seed)
                {
                    await IdentitySeeder.SeedAsync(scopedServices);
                    await CatalogDataSeeder.SeedAsync(scopedServices);
                    await DeliveryDataSeeder.SeedAsync(scopedServices);
                }

                logger.LogInformation("Database migration command completed successfully.");
            }
            finally
            {
                await using var releaseLock = new NpgsqlCommand(
                    "SELECT pg_advisory_unlock(@lock_id)",
                    lockConnection);
                releaseLock.Parameters.AddWithValue("lock_id", MigrationAdvisoryLockId);
                await releaseLock.ExecuteNonQueryAsync();
            }
        }
    }
}
