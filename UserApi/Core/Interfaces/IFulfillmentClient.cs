using UserApi.Core.DTOs.Fulfillment.Requests;
using UserApi.Core.DTOs.Fulfillment.Responses;

namespace UserApi.Core.Services.Fulfillment
{
    public interface IFulfillmentClient
    {
        Task<TokenResponseDto> GetTokenAsync(CancellationToken ct = default);

        Task<InsertGoodTypeResponseDto> InsertGoodTypeAsync(
            InsertGoodTypeRequestDto request,
            CancellationToken ct = default);

        Task<GetOrderStateResponseDto> GetOrderStateAsync(
            string trackingCode,
            CancellationToken ct = default);
    }
}
