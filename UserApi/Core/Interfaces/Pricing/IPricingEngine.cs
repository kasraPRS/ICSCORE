using UserApi.Core.Models.Pricing;

namespace UserApi.Core.Interfaces.Pricing;

public interface IPricingEngine
{
    Task<PricingQuote> CreateQuoteAsync(PricingRequest request, CancellationToken ct = default);
    Task<PricingQuote> ValidateQuoteForCheckoutAsync(long quoteId, PricingRequest request, CancellationToken ct = default);
    Task<PricingResult> CalculateAsync(PricingRequest request, CancellationToken ct = default);
    Task<PricingReconciliationResult> RepriceOrderAsync(int orderId, CancellationToken ct = default);
    bool IsExpired(PricingQuote quote);
}
