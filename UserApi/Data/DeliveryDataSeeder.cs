using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Delivery.Entities;

namespace UserApi.Data;

public static class DeliveryDataSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApiDbContext>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DeliveryDataSeeder");

        if (!await db.DeliveryPlanningPolicies.AnyAsync())
        {
            await db.DeliveryPlanningPolicies.AddAsync(DeliveryPlanningPolicy.CreateDefault());
            logger.LogInformation("Seeded default delivery planning policy.");
        }

        if (!await db.DeliveryTimeWindows.AnyAsync())
        {
            var windows = new[]
            {
                DeliveryTimeWindow.Create(new TimeOnly(8, 0), new TimeOnly(10, 0), "صبح زود", 20, 1, "Early Morning"),
                DeliveryTimeWindow.Create(new TimeOnly(10, 0), new TimeOnly(12, 0), "صبح", 20, 2, "Morning"),
                DeliveryTimeWindow.Create(new TimeOnly(14, 0), new TimeOnly(16, 0), "بعدازظهر", 20, 3, "Afternoon"),
                DeliveryTimeWindow.Create(new TimeOnly(16, 0), new TimeOnly(18, 0), "عصر", 20, 4, "Evening"),
            };

            await db.DeliveryTimeWindows.AddRangeAsync(windows);
            logger.LogInformation("Seeded {Count} default delivery time windows.", windows.Length);
        }

        await db.SaveChangesAsync();
    }
}
