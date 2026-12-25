namespace UserApi.Core.Models.Pricing;

public class PricingDiscrepancyAudit
{
    public long PricingDiscrepancyAuditId { get; set; }
    public int? ShoppingBasketId { get; set; }
    public long? PricingQuoteId { get; set; }
    public int? CustomerOrderId { get; set; }
    public decimal PreviewAmount { get; set; }
    public decimal FinalAmount { get; set; }
    public decimal DifferenceAmount { get; set; }
    public decimal DifferencePercentage { get; set; }
    public DateTime PreviewCreatedAtUtc { get; set; }
    public DateTime FinalizedAtUtc { get; set; }
    public int PreviewRuleVersion { get; set; }
    public int FinalRuleVersion { get; set; }
    public string ReasonCode { get; set; } = "";
    public string DetailsJson { get; set; } = "{}";
    public string? CorrelationId { get; set; }
}
