namespace UserApi.Core.Models.Pricing;

public class PricingQuoteAdjustment
{
    public long PricingQuoteAdjustmentId { get; set; }
    public long PricingQuoteId { get; set; }
    public PricingQuote Quote { get; set; } = null!;
    public string Type { get; set; } = "";
    public string Scope { get; set; } = "";
    public string? SourceId { get; set; }
    public string? Code { get; set; }
    public string Description { get; set; } = "";
    public decimal Amount { get; set; }
    public int Priority { get; set; }
    public string RuleVersion { get; set; } = "";
    public string MetadataJson { get; set; } = "{}";
}
