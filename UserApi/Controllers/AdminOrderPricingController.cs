using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;

namespace UserApi.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/admin/orders")]
public class AdminOrderPricingController : ControllerBase
{
    private readonly ApiDbContext _db;

    public AdminOrderPricingController(ApiDbContext db) => _db = db;

    [HttpGet("{id:int}/pricing-breakdown")]
    public async Task<IActionResult> PricingBreakdown(int id, CancellationToken ct)
    {
        var order = await _db.CustomerOrders.AsNoTracking()
            .Where(x => x.CustomerOrderId == id)
            .Select(x => new
            {
                x.CustomerOrderId,
                x.PricingQuoteId,
                x.PricingRuleSetId,
                x.PricingRuleVersion,
                x.Currency,
                x.ItemsGrossAmount,
                x.ItemDiscountAmount,
                x.OrderDiscountAmount,
                x.SubtotalAmount,
                x.DeliveryFee,
                x.DeliveryDiscountAmount,
                x.ServiceFee,
                x.TaxAmount,
                x.RoundingAdjustment,
                x.GrandTotal,
                x.TotalAmount,
                x.ServiceAreaId,
                x.ServiceAreaName,
                x.PricingCalculatedAtUtc,
                x.PricingValidUntilUtc,
                x.PricingConfigurationHash,
                x.PricingResultHash,
                x.PricingBreakdownJson,
                Items = x.Items.OrderBy(i => i.CustomerOrderItemId).Select(i => new
                {
                    i.ProductId,
                    i.ProductNameSnapshot,
                    i.ProductSkuSnapshot,
                    i.Count,
                    i.BaseUnitPrice,
                    i.EffectiveUnitPrice,
                    i.GrossAmount,
                    i.DiscountAmount,
                    i.TaxAmount,
                    i.NetAmount,
                    i.PriceListId,
                    i.PriceListVersion,
                    i.PriceSource
                })
            })
            .FirstOrDefaultAsync(ct);

        return order is null ? NotFound() : Ok(order);
    }
}
