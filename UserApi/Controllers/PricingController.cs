using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Core.Models.Pricing;
using UserApi.Data;

namespace UserApi.Controllers;

[ApiController]
[Route("api/pricing")]
public class PricingController : ControllerBase
{
    private readonly ApiDbContext _db;
    private readonly IPricingEngine _pricing;

    public PricingController(ApiDbContext db, IPricingEngine pricing)
    {
        _db = db;
        _pricing = pricing;
    }

    public record CreatePricingQuoteRequest(
        int? ShoppingBasketId,
        List<PricingRequestItem> Items,
        decimal? Latitude,
        decimal? Longitude,
        string? CouponCode);

    [HttpPost("quotes")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> CreateQuote([FromBody] CreatePricingQuoteRequest request, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var quote = await _pricing.CreateQuoteAsync(
            new PricingRequest(userId, request.ShoppingBasketId, request.Items, request.Latitude, request.Longitude, request.CouponCode),
            ct);

        return Ok(ToQuoteDto(quote));
    }

    [HttpGet("quotes/{id:long}")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> GetQuote(long id, CancellationToken ct)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var quote = await LoadQuoteAsync(id, ct);
        if (quote is null)
            return NotFound();

        if (quote.CustomerId != userId)
            return Forbid();

        return Ok(ToQuoteDto(quote));
    }

    private async Task<PricingQuote?> LoadQuoteAsync(long id, CancellationToken ct) =>
        await _db.PricingQuotes.AsNoTracking()
            .Include(x => x.Lines)
            .Include(x => x.Adjustments)
            .FirstOrDefaultAsync(x => x.PricingQuoteId == id, ct);

    private static object ToQuoteDto(PricingQuote quote) => new
    {
        QuoteId = quote.PricingQuoteId,
        quote.QuoteNumber,
        quote.ShoppingBasketId,
        quote.Currency,
        quote.Status,
        quote.RuleSetVersion,
        quote.ConfigurationHash,
        quote.RequestFingerprint,
        quote.ResultHash,
        quote.CreatedAtUtc,
        quote.ValidUntilUtc,
        quote.UsedAtUtc,
        quote.CustomerOrderId,
        quote.IsApproximate,
        ApproximationReasons = string.IsNullOrWhiteSpace(quote.ApproximationReasonsJson)
            ? Array.Empty<string>()
            : System.Text.Json.JsonSerializer.Deserialize<string[]>(quote.ApproximationReasonsJson) ?? Array.Empty<string>(),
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
        quote.ServiceAreaGeometryVersion,
        quote.ServiceAreaMinimumOrderAmount,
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
    };
}
