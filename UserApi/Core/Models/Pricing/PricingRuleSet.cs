namespace UserApi.Core.Models.Pricing;

public class PricingRuleSet
{
    public int PricingRuleSetId { get; set; }
    public int Version { get; set; }
    public string Status { get; set; } = "Published";
    public DateTime EffectiveFromUtc { get; set; } = DateTime.UtcNow;
    public DateTime? EffectiveToUtc { get; set; }
    public string Currency { get; set; } = "IRR";
    public string RoundingPolicyCode { get; set; } = "IRR-0DP-AWAY_FROM_ZERO";
    public int RoundingPolicyVersion { get; set; } = 1;
    public string TaxPolicyCode { get; set; } = "NO_TAX";
    public string ServiceFeePolicyCode { get; set; } = "ZERO_SERVICE_FEE";
    public string DiscountPolicyCode { get; set; } = "NO_OFFERS_OR_COUPONS";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? PublishedAtUtc { get; set; } = DateTime.UtcNow;
    public string ConfigurationHash { get; set; } = "";
}
