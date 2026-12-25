namespace UserApi.Core.Models.Pricing;

public class PricingQuote
{
    public long PricingQuoteId { get; set; }
    public string QuoteNumber { get; set; } = "";
    public int? ShoppingBasketId { get; set; }
    public string? CustomerId { get; set; }
    public string Currency { get; set; } = "IRR";
    public string Status { get; set; } = PricingQuoteStatuses.Active;
    public int? PricingRuleSetId { get; set; }
    public int RuleSetVersion { get; set; }
    public string ConfigurationHash { get; set; } = "";
    public decimal ItemsGrossAmount { get; set; }
    public decimal ItemDiscountAmount { get; set; }
    public decimal OrderDiscountAmount { get; set; }
    public decimal SubtotalAmount { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal DeliveryDiscountAmount { get; set; }
    public decimal ServiceFee { get; set; }
    public decimal TaxAmount { get; set; }
    public decimal RoundingAdjustment { get; set; }
    public decimal GrandTotal { get; set; }
    public int? ServiceAreaId { get; set; }
    public string? ServiceAreaName { get; set; }
    public int? ServiceAreaGeometryVersion { get; set; }
    public decimal? ServiceAreaMinimumOrderAmount { get; set; }
    public string? AppliedCouponCode { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ValidUntilUtc { get; set; }
    public DateTime? UsedAtUtc { get; set; }
    public DateTime? InvalidatedAtUtc { get; set; }
    public int? CustomerOrderId { get; set; }
    public bool IsApproximate { get; set; }
    public string? ApproximationReasonsJson { get; set; }
    public int StateVersion { get; set; }
    public string RequestFingerprint { get; set; } = "";
    public string ResultHash { get; set; } = "";
    public string RoundingPolicyCode { get; set; } = "";
    public int RoundingPolicyVersion { get; set; }
    public ICollection<PricingQuoteLine> Lines { get; set; } = new List<PricingQuoteLine>();
    public ICollection<PricingQuoteAdjustment> Adjustments { get; set; } = new List<PricingQuoteAdjustment>();
}

public static class PricingQuoteStatuses
{
    public const string Active = "Active";
    public const string Consumed = "Consumed";
    public const string Used = Consumed;
    public const string Expired = "Expired";
    public const string Invalidated = "Invalidated";
}
