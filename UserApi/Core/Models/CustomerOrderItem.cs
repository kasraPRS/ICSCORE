using System.Text.Json.Serialization;
namespace UserApi.Core.Models
{
    public class CustomerOrderItem
    {
        public int CustomerOrderItemId { get; set; }
        public int CustomerOrderId { get; set; }
        public int ProductId { get; set; }
        public string ProductCode { get; set; } = null!;
        public string ProductName { get; set; } = null!;
        public decimal Count { get; set; }
        public decimal OrderItemValue { get; set; }
        public decimal? CodValue { get; set; }
        [JsonIgnore]
        public CustomerOrder CustomerOrder { get; set; } = null!;
        [JsonIgnore]
        public Product Product { get; set; } = null!;
        public decimal UnitPrice { get; set; }
        public decimal TotalPrice { get; set; }
        public string ProductNameSnapshot { get; set; } = "";
        public string ProductSkuSnapshot { get; set; } = "";
        public decimal BaseUnitPrice { get; set; }
        public decimal EffectiveUnitPrice { get; set; }
        public decimal GrossAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal NetAmount { get; set; }
        public int? PriceListId { get; set; }
        public int? PriceListVersion { get; set; }
        public string? Unit { get; set; }
        public string? PriceSource { get; set; }
        public string? PricingDetailsJson { get; set; }
    }
}
