namespace UserApi.Core.DTOs.Fulfillment;

public class FulfillmentProductSyncResponseDto
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public string ProductCode { get; set; } = "";
    public string? FulfillmentProductCode { get; set; }
    public bool IsSyncedWithFulfillment { get; set; }
    public DateTime? FulfillmentSyncedAt { get; set; }
}
