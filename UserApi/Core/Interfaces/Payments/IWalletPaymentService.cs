using UserApi.Core.DTOs.Orders;
using UserApi.Core.Models.DTOs.Payments;

namespace UserApi.Core.Interfaces.Payments;

public interface IWalletPaymentService
{
    Task<PaymentTransactionResponseDto> GetForUserAsync(
        Guid paymentTransactionId,
        string userId,
        CancellationToken ct = default);

    Task<PaymentTransactionResponseDto> VerifyForUserAsync(
        Guid paymentTransactionId,
        string userId,
        CancellationToken ct = default);

    Task<OrderRefundDto> CompleteRefundAsync(
        int orderId,
        long refundId,
        CompleteWalletRefundRequestDto request,
        string actorUserId,
        string? correlationId,
        CancellationToken ct = default);
}
