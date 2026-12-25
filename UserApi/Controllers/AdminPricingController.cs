using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Data;

namespace UserApi.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/pricing")]
public class AdminPricingController : ControllerBase
{
    private readonly ApiDbContext _db;
    private readonly IPricingEngine _pricing;

    public AdminPricingController(ApiDbContext db, IPricingEngine pricing)
    {
        _db = db;
        _pricing = pricing;
    }

    [HttpGet("quotes/{id:long}")]
    public async Task<IActionResult> GetQuote(long id, CancellationToken ct)
    {
        var quote = await _db.PricingQuotes.AsNoTracking()
            .Include(x => x.Lines)
            .Include(x => x.Adjustments)
            .FirstOrDefaultAsync(x => x.PricingQuoteId == id, ct);

        return quote is null ? NotFound() : Ok(new
        {
            QuoteId = quote.PricingQuoteId,
            quote.QuoteNumber,
            quote.ShoppingBasketId,
            quote.CustomerId,
            quote.Currency,
            quote.Status,
            quote.RuleSetVersion,
            quote.ConfigurationHash,
            quote.RequestFingerprint,
            quote.ResultHash,
            quote.CreatedAtUtc,
            quote.ValidUntilUtc,
            quote.UsedAtUtc,
            quote.ItemsGrossAmount,
            quote.ItemDiscountAmount,
            quote.OrderDiscountAmount,
            quote.SubtotalAmount,
            quote.DeliveryFee,
            quote.DeliveryDiscountAmount,
            quote.ServiceFee,
            quote.TaxAmount,
            quote.RoundingAdjustment,
            quote.GrandTotal,
            quote.ServiceAreaId,
            quote.ServiceAreaName,
            Lines = quote.Lines.OrderBy(x => x.PricingQuoteLineId).Select(x => new
            {
                x.ProductId,
                x.ProductNameSnapshot,
                x.ProductSkuSnapshot,
                x.Quantity,
                x.Unit,
                x.BaseUnitPrice,
                x.EffectiveUnitPrice,
                x.GrossAmount,
                x.DiscountAmount,
                x.TaxAmount,
                x.NetAmount,
                x.PriceListId,
                x.PriceListVersion,
                x.UnitPriceSource
            }),
            Adjustments = quote.Adjustments.OrderBy(x => x.Priority).Select(x => new
            {
                x.Type,
                x.Scope,
                x.Code,
                x.Description,
                x.Amount,
                x.RuleVersion
            })
        });
    }

    [HttpGet("rule-sets")]
    public async Task<IActionResult> RuleSets(CancellationToken ct) =>
        Ok(await _db.PricingRuleSets.AsNoTracking()
            .OrderByDescending(x => x.Version)
            .Select(x => new
            {
                x.PricingRuleSetId,
                x.Version,
                x.Status,
                x.EffectiveFromUtc,
                x.EffectiveToUtc,
                x.Currency,
                x.RoundingPolicyCode,
                x.RoundingPolicyVersion,
                x.TaxPolicyCode,
                x.ServiceFeePolicyCode,
                x.DiscountPolicyCode,
                x.PublishedAtUtc,
                x.ConfigurationHash
            })
            .ToListAsync(ct));

    [HttpGet("discrepancies")]
    public async Task<IActionResult> Discrepancies(CancellationToken ct) =>
        Ok(await _db.PricingDiscrepancyAudits.AsNoTracking()
            .OrderByDescending(x => x.FinalizedAtUtc)
            .Take(100)
            .Select(x => new
            {
                x.PricingDiscrepancyAuditId,
                x.ShoppingBasketId,
                x.PricingQuoteId,
                x.CustomerOrderId,
                x.PreviewAmount,
                x.FinalAmount,
                x.DifferenceAmount,
                x.DifferencePercentage,
                x.PreviewCreatedAtUtc,
                x.FinalizedAtUtc,
                x.PreviewRuleVersion,
                x.FinalRuleVersion,
                x.ReasonCode,
                x.CorrelationId
            })
            .ToListAsync(ct));

    [HttpPost("orders/{orderId:int}/reconcile")]
    public async Task<IActionResult> Reconcile(int orderId, CancellationToken ct) =>
        Ok(await _pricing.RepriceOrderAsync(orderId, ct));
}
