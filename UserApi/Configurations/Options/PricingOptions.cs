using System.ComponentModel.DataAnnotations;

namespace UserApi.Configurations.Options;

public class PricingOptions
{
    public const string SectionName = "Pricing";

    [Range(1, 1440)]
    public int QuoteValidityMinutes { get; set; } = 15;

    [Required]
    [MaxLength(10)]
    public string Currency { get; set; } = "IRR";

    [Range(0, 6)]
    public int MoneyScale { get; set; } = 0;

    public MidpointRounding MidpointRounding { get; set; } = MidpointRounding.AwayFromZero;

    [Range(0, 1)]
    public decimal TaxRate { get; set; } = 0m;

    [Range(0, 1)]
    public decimal ServiceFeeRate { get; set; } = 0m;

    [Range(0, double.MaxValue)]
    public decimal ServiceFeeFixedAmount { get; set; } = 0m;

    public string RoundingPolicyCode { get; set; } = "IRR-0DP-AWAY_FROM_ZERO";
    public int RoundingPolicyVersion { get; set; } = 1;
    public string TaxPolicyCode { get; set; } = "NO_TAX";
    public string ServiceFeePolicyCode { get; set; } = "ZERO_SERVICE_FEE";
    public string DiscountPolicyCode { get; set; } = "NO_OFFERS_OR_COUPONS";
}
