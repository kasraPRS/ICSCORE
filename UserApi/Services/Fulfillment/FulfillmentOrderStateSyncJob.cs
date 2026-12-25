using Microsoft.EntityFrameworkCore;
using UserApi.Core.Services.Fulfillment;
using UserApi.Data;

namespace UserApi.Services.Fulfillment;

public class FulfillmentOrderStateSyncJob
{
    private readonly ApiDbContext _db;
    private readonly IFulfillmentIntegrationService _fulfillment;

    public FulfillmentOrderStateSyncJob(
        ApiDbContext db,
        IFulfillmentIntegrationService fulfillment)
    {
        _db = db;
        _fulfillment = fulfillment;
    }

    public async Task SyncOpenOrdersAsync()
    {
        var openOrderIds = await _db.CustomerOrders
            .Where(x =>
                x.FulfillmentTrackingCode != null &&
                x.FulfillmentState != "DELIVERED" &&
                x.FulfillmentState != "CANCELED")
            .OrderBy(x => x.LastFulfillmentSyncAt ?? x.CreatedAt)
            .Take(50)
            .Select(x => x.CustomerOrderId)
            .ToListAsync();

        foreach (var orderId in openOrderIds)
        {
            try
            {
                await _fulfillment.RefreshOrderStateAsync(orderId);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Fulfillment sync failed for order {orderId}: {ex.Message}");
                // بعداً Log اضافه می‌کنیم
            }
        }
    }
}