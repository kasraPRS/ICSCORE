using Hangfire;
using Hangfire.PostgreSql;

namespace UserApi.Configuration
{
    public static class HangfireConfiguration
    {
        public static void AddHangfireConfiguration(this IServiceCollection services, IConfiguration configuration)
        {
            var connectionString = configuration.GetConnectionString("HangfireConnection");

            services.AddHangfire(config =>
            {
                config.UsePostgreSqlStorage(options => options.UseNpgsqlConnection(connectionString));
            });

            services.AddHangfireServer();
        }
    }
}
