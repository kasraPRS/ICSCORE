using UserApi.Core.DTOs.Fulfillment;
using UserApi.Core.Models;

namespace UserApi.Core.Services.Fulfillment
{
    public interface IFulfillmentIntegrationService
    {
        Task<FulfillmentProductSyncResponseDto> SyncProductAsync(int productId, CancellationToken ct = default);

        Task<CustomerOrder> RefreshOrderStateAsync(
            int customerOrderId,
            CancellationToken ct = default);
    }
}