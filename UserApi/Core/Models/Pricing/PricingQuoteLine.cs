namespace UserApi.Core.Models.Pricing;

public class PricingQuoteLine
{
    public long PricingQuoteLineId { get; set; }
    public long PricingQuoteId { get; set; }
    public PricingQuote Quote { get; set; } = null!;
    public int ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = "";
    public string ProductSkuSnapshot { get; set; } = "";
    public decimal Quantity { get; set; }
    public string? Unit { get; set; }
    public decimal BaseUnitPrice { get; set; }
    public decimal EffectiveUnitPrice { get; set; }
    public decimal GrossAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal NetAmount { get; set; }
    public int? PriceListId { get; set; }
    public int? PriceListVersion { get; set; }
    public string UnitPriceSource { get; set; } = "";
    public string CalculationDetailsJson { get; set; } = "{}";
}
