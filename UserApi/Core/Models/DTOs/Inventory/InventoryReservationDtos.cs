using UserApi.Core.Models.Inventory;

namespace UserApi.Core.Models.DTOs.Inventory;

public sealed class CreateInventoryReservationRequestDto
{
    public int? BasketId { get; set; }
    public string? CheckoutId { get; set; }
    public int? OrderId { get; set; }
    public string? IdempotencyKey { get; set; }
    public int? ExpirationMinutes { get; set; }
    public List<CreateInventoryReservationItemDto> Items { get; set; } = new();
}

public sealed class CreateInventoryReservationItemDto
{
    public int ProductId { get; set; }
    public decimal Quantity { get; set; }
}

public sealed class ReleaseInventoryReservationRequestDto
{
    public string? Reason { get; set; }
}

public sealed class InventoryReservationResponseDto
{
    public long InventoryReservationId { get; set; }
    public string ReservationNumber { get; set; } = "";
    public string? UserId { get; set; }
    public int? BasketId { get; set; }
    public string? CheckoutId { get; set; }
    public int? OrderId { get; set; }
    public InventoryReservationStatus Status { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? CapturedAt { get; set; }
    public DateTime? ReleasedAt { get; set; }
    public string? ReleaseReason { get; set; }
    public IReadOnlyList<InventoryReservationItemResponseDto> Items { get; set; } = Array.Empty<InventoryReservationItemResponseDto>();
}

public sealed class InventoryReservationItemResponseDto
{
    public long InventoryReservationItemId { get; set; }
    public int ProductId { get; set; }
    public string ProductSku { get; set; } = "";
    public string ProductName { get; set; } = "";
    public decimal Quantity { get; set; }
    public InventoryReservationStatus Status { get; set; }
}

public sealed class InventoryReservationQueryDto
{
    public InventoryReservationStatus? Status { get; set; }
    public int? ProductId { get; set; }
    public string? Sku { get; set; }
    public string? UserId { get; set; }
    public int? BasketId { get; set; }
    public string? CheckoutId { get; set; }
    public int? OrderId { get; set; }
    public DateTime? CreatedFrom { get; set; }
    public DateTime? CreatedTo { get; set; }
    public DateTime? ExpiresFrom { get; set; }
    public DateTime? ExpiresTo { get; set; }
    public string? ReleaseReason { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public string? SortBy { get; set; }
    public bool Desc { get; set; } = true;
}

public sealed class PagedInventoryReservationResponseDto
{
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public IReadOnlyList<InventoryReservationResponseDto> Items { get; set; } = Array.Empty<InventoryReservationResponseDto>();
}
