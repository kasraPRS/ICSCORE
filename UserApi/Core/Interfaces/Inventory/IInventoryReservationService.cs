using UserApi.Core.Models.DTOs.Inventory;

namespace UserApi.Core.Interfaces.Inventory;

public interface IInventoryReservationService
{
    Task<InventoryReservationResponseDto> CreateAsync(
        CreateInventoryReservationRequestDto request,
        string? userId,
        string? createdBy,
        CancellationToken ct = default);

    Task<InventoryReservationResponseDto> CaptureForPaidOrderAsync(
        int orderId,
        string paymentTransactionId,
        CancellationToken ct = default);

    Task<InventoryReservationResponseDto> ReleaseAsync(
        long reservationId,
        string reason,
        string? userId,
        bool requireOwnership,
        CancellationToken ct = default);

    Task<int> ReleaseExpiredBatchAsync(int batchSize, CancellationToken ct = default);

    Task<InventoryReservationResponseDto?> GetAsync(
        long reservationId,
        string? userId,
        bool requireOwnership,
        CancellationToken ct = default);

    Task<InventoryReservationResponseDto?> GetByOrderAsync(
        int orderId,
        string? userId,
        bool requireOwnership,
        CancellationToken ct = default);

    Task<PagedInventoryReservationResponseDto> QueryAsync(
        InventoryReservationQueryDto query,
        CancellationToken ct = default);
}
