using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Pricing;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models.Pricing;
using UserApi.Data;

namespace UserApi.Services.Pricing;

public class PricingEngine : IPricingEngine
{
    private readonly ApiDbContext _db;
    private readonly IServiceAreaLookupService _serviceAreaLookup;
    private readonly PricingOptions _options;
    private readonly TimeProvider _timeProvider;
    private static readonly JsonSerializerOptions StableJsonOptions = new(JsonSerializerDefaults.Web);

    public PricingEngine(ApiDbContext db, IServiceAreaLookupService serviceAreaLookup, IOptions<PricingOptions> options, TimeProvider? timeProvider = null)
    {
        _db = db;
        _serviceAreaLookup = serviceAreaLookup;
        _options = options.Value;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<PricingResult> CalculateAsync(PricingRequest request, CancellationToken ct = default)
    {
        var now = UtcNow;
        ValidateRequest(request);

        var ruleSet = await ResolveRuleSetAsync(now, ct);
        var configurationHash = ComputeConfigurationHash(ruleSet);
        var requestFingerprint = ComputeRequestFingerprint(request);
        var productIds = request.Items.Select(x => x.ProductId).Distinct().OrderBy(x => x).ToList();

        var products = await _db.Products.AsNoTracking()
            .Include(x => x.Unit)
            .Where(x => productIds.Contains(x.ProductId) && x.IsActive)
            .ToDictionaryAsync(x => x.ProductId, ct);

        if (products.Count != productIds.Count)
            throw new BusinessException(OrderErrors.ProductNotFound);

        var prices = await ResolvePricesAsync(productIds, now, ct);
        var lines = new List<PricingLineResult>();

        foreach (var item in request.Items.OrderBy(x => x.ProductId))
        {
            if (!prices.TryGetValue(item.ProductId, out var price))
                throw new BusinessException(OrderErrors.InvalidAmount, $"No active price was found for product {item.ProductId}.");

            var product = products[item.ProductId];
            var baseUnitPrice = RoundMoney(price.PriceIRR);
            var gross = RoundMoney(baseUnitPrice * item.Quantity);
            var net = gross;
            lines.Add(new PricingLineResult(
                item.ProductId,
                product.NameFa,
                product.SKU,
                item.Quantity,
                product.Unit.Symbol ?? product.Unit.Name,
                baseUnitPrice,
                baseUnitPrice,
                gross,
                0m,
                0m,
                net,
                price.PriceListId,
                price.PriceListVersion,
                "ProductPrices.ActiveByPriceListPriority",
                JsonSerializer.Serialize(new
                {
                    price.ProductPriceId,
                    price.PriceListId,
                    price.PriceListName,
                    price.ValidFrom,
                    price.ValidTo,
                    SelectionReason = "Active price list, priority/name/id deterministic tie-break, latest valid price."
                }, StableJsonOptions)));
        }

        var itemsGross = RoundMoney(lines.Sum(x => x.GrossAmount));
        var itemDiscounts = RoundMoney(lines.Sum(x => x.DiscountAmount));
        var orderDiscounts = 0m;
        var subtotal = RoundMoney(itemsGross - itemDiscounts - orderDiscounts);
        if (subtotal < 0)
            subtotal = 0m;

        int? serviceAreaId = null;
        string? serviceAreaName = null;
        int? serviceAreaGeometryVersion = null;
        decimal? minimumOrder = null;
        var deliveryFee = 0m;
        var diagnostics = new List<PricingDiagnostic>();
        var approximationReasons = new List<string>();

        if (request.Latitude is not null || request.Longitude is not null)
        {
            var serviceArea = await _serviceAreaLookup.EnsureServiceableAsync(
                request.Latitude,
                request.Longitude,
                subtotal,
                now,
                ct);

            serviceAreaId = serviceArea.ServiceAreaId;
            serviceAreaName = serviceArea.ServiceAreaName;
            serviceAreaGeometryVersion = serviceArea.GeometryVersion;
            minimumOrder = serviceArea.MinimumOrderAmount;
            deliveryFee = RoundMoney(serviceArea.DeliveryFee ?? 0m);
        }
        else
        {
            const string reason = "DELIVERY_LOCATION_MISSING";
            approximationReasons.Add(reason);
            diagnostics.Add(new PricingDiagnostic(reason, "Delivery fee was not calculated because coordinates were not provided.", "Info"));
        }

        if (string.IsNullOrWhiteSpace(request.CustomerId))
        {
            const string reason = "CUSTOMER_CONTEXT_MISSING";
            approximationReasons.Add(reason);
            diagnostics.Add(new PricingDiagnostic(reason, "Customer context was not provided; this quote cannot be consumed for checkout.", "Info"));
        }

        var serviceFee = RoundMoney(_options.ServiceFeeFixedAmount + subtotal * _options.ServiceFeeRate);
        var taxBase = subtotal + deliveryFee + serviceFee;
        var tax = RoundMoney(taxBase * _options.TaxRate);
        var unroundedGrandTotal = subtotal + deliveryFee + serviceFee + tax;
        var grandTotal = RoundMoney(unroundedGrandTotal);
        var roundingAdjustment = RoundMoney(grandTotal - unroundedGrandTotal);

        if (grandTotal < 0)
            throw new BusinessException(OrderErrors.InvalidAmount);

        var adjustments = new List<PricingAdjustmentResult>();
        if (!string.IsNullOrWhiteSpace(request.CouponCode))
        {
            adjustments.Add(new PricingAdjustmentResult(
                "Coupon",
                "Order",
                null,
                NormalizeCoupon(request.CouponCode),
                "Coupon infrastructure is present, but no operational coupon model exists in the current backend.",
                0m,
                0,
                ruleSet.Version.ToString(),
                "{\"reason\":\"COUPON_MODEL_NOT_CONFIGURED\"}"));
        }

        var resultHash = ComputeHash(new
        {
            ruleSet.Version,
            configurationHash,
            requestFingerprint,
            Lines = lines.Select(x => new { x.ProductId, x.Quantity, x.BaseUnitPrice, x.GrossAmount, x.NetAmount, x.PriceListId, x.PriceListVersion }),
            subtotal,
            deliveryFee,
            serviceFee,
            tax,
            roundingAdjustment,
            grandTotal,
            serviceAreaId
        });

        return new PricingResult(
            ruleSet.Currency,
            null,
            now,
            null,
            ruleSet.PricingRuleSetId == 0 ? null : ruleSet.PricingRuleSetId,
            ruleSet.Version,
            configurationHash,
            requestFingerprint,
            resultHash,
            serviceAreaId,
            serviceAreaName,
            serviceAreaGeometryVersion,
            minimumOrder,
            itemsGross,
            itemDiscounts,
            orderDiscounts,
            subtotal,
            deliveryFee,
            0m,
            serviceFee,
            tax,
            roundingAdjustment,
            grandTotal,
            approximationReasons.Count > 0,
            approximationReasons,
            ruleSet.RoundingPolicyCode,
            ruleSet.RoundingPolicyVersion,
            lines,
            adjustments,
            diagnostics);
    }

    public async Task<PricingQuote> CreateQuoteAsync(PricingRequest request, CancellationToken ct = default)
    {
        var result = await CalculateAsync(request, ct);
        var quote = new PricingQuote
        {
            QuoteNumber = $"PQ-{UtcNow:yyyyMMddHHmmssfff}-{RandomNumberGenerator.GetInt32(1000, 9999)}",
            ShoppingBasketId = request.ShoppingBasketId,
            CustomerId = request.CustomerId,
            Currency = result.Currency,
            Status = PricingQuoteStatuses.Active,
            PricingRuleSetId = result.RuleSetId,
            RuleSetVersion = result.RuleSetVersion,
            ConfigurationHash = result.ConfigurationHash,
            ItemsGrossAmount = result.ItemsGrossAmount,
            ItemDiscountAmount = result.ItemDiscountAmount,
            OrderDiscountAmount = result.OrderDiscountAmount,
            SubtotalAmount = result.SubtotalAmount,
            DeliveryFee = result.DeliveryFee,
            DeliveryDiscountAmount = result.DeliveryDiscountAmount,
            ServiceFee = result.ServiceFee,
            TaxAmount = result.TaxAmount,
            RoundingAdjustment = result.RoundingAdjustment,
            GrandTotal = result.GrandTotal,
            ServiceAreaId = result.ServiceAreaId,
            ServiceAreaName = result.ServiceAreaName,
            ServiceAreaGeometryVersion = result.ServiceAreaGeometryVersion,
            ServiceAreaMinimumOrderAmount = result.ServiceAreaMinimumOrderAmount,
            AppliedCouponCode = NormalizeCoupon(request.CouponCode),
            CreatedAtUtc = result.CalculatedAtUtc,
            ValidUntilUtc = result.CalculatedAtUtc.AddMinutes(_options.QuoteValidityMinutes),
            IsApproximate = result.IsApproximate,
            ApproximationReasonsJson = JsonSerializer.Serialize(result.ApproximationReasons, StableJsonOptions),
            RequestFingerprint = result.RequestFingerprint,
            ResultHash = result.ResultHash,
            RoundingPolicyCode = result.RoundingPolicyCode,
            RoundingPolicyVersion = result.RoundingPolicyVersion,
            Lines = result.Lines.Select(x => new PricingQuoteLine
            {
                ProductId = x.ProductId,
                ProductNameSnapshot = x.ProductNameSnapshot,
                ProductSkuSnapshot = x.ProductSkuSnapshot,
                Quantity = x.Quantity,
                Unit = x.Unit,
                BaseUnitPrice = x.BaseUnitPrice,
                EffectiveUnitPrice = x.EffectiveUnitPrice,
                GrossAmount = x.GrossAmount,
                DiscountAmount = x.DiscountAmount,
                TaxAmount = x.TaxAmount,
                NetAmount = x.NetAmount,
                PriceListId = x.PriceListId,
                PriceListVersion = x.PriceListVersion,
                UnitPriceSource = x.UnitPriceSource,
                CalculationDetailsJson = x.CalculationDetailsJson
            }).ToList(),
            Adjustments = result.Adjustments.Select(x => new PricingQuoteAdjustment
            {
                Type = x.Type,
                Scope = x.Scope,
                SourceId = x.SourceId,
                Code = x.Code,
                Description = x.Description,
                Amount = x.Amount,
                Priority = x.Priority,
                RuleVersion = x.RuleVersion,
                MetadataJson = x.MetadataJson
            }).ToList()
        };

        _db.PricingQuotes.Add(quote);
        await _db.SaveChangesAsync(ct);
        return quote;
    }

    public async Task<PricingQuote> ValidateQuoteForCheckoutAsync(long quoteId, PricingRequest request, CancellationToken ct = default)
    {
        var fingerprint = ComputeRequestFingerprint(request);
        var quote = await _db.PricingQuotes
            .Include(x => x.Lines)
            .Include(x => x.Adjustments)
            .FirstOrDefaultAsync(x => x.PricingQuoteId == quoteId, ct);

        if (quote is null)
            throw new BusinessException(OrderErrors.InvalidAmount, "Pricing quote was not found.");

        if (quote.CustomerId != request.CustomerId || quote.ShoppingBasketId != request.ShoppingBasketId)
            throw new BusinessException(OrderErrors.InvalidAmount, "Pricing quote does not belong to this checkout context.");

        if (quote.Status != PricingQuoteStatuses.Active || quote.UsedAtUtc is not null)
            throw new BusinessException(OrderErrors.IdempotencyConflict, "Pricing quote has already been consumed or invalidated.");

        if (quote.IsApproximate)
            throw new BusinessException(OrderErrors.PricingQuoteApproximate);

        if (IsExpired(quote))
        {
            quote.Status = PricingQuoteStatuses.Expired;
            quote.InvalidatedAtUtc = UtcNow;
            await _db.SaveChangesAsync(ct);
            throw new BusinessException(OrderErrors.PricingQuoteExpired);
        }

        if (!string.Equals(quote.RequestFingerprint, fingerprint, StringComparison.Ordinal))
            throw new BusinessException(OrderErrors.PricingQuoteBasketChanged);

        return quote;
    }

    public bool IsExpired(PricingQuote quote) => UtcNow >= quote.ValidUntilUtc;

    public async Task<PricingReconciliationResult> RepriceOrderAsync(int orderId, CancellationToken ct = default)
    {
        var order = await _db.CustomerOrders.AsNoTracking()
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.CustomerOrderId == orderId, ct);

        if (order is null)
            throw new BusinessException(OrderErrors.NotFound);

        var result = await CalculateAsync(new PricingRequest(
            order.UserId,
            order.ShoppingBasketId,
            order.Items.Select(x => new PricingRequestItem(x.ProductId, x.Count)).ToList(),
            order.Latitude,
            order.Longitude), ct);

        var difference = result.GrandTotal - order.TotalAmount;
        var percentage = order.TotalAmount == 0 ? 0 : Math.Round(difference / order.TotalAmount * 100m, 4, MidpointRounding.AwayFromZero);

        return new PricingReconciliationResult(
            order.CustomerOrderId,
            order.TotalAmount,
            result.GrandTotal,
            difference,
            percentage,
            difference == 0,
            difference == 0 ? "MATCH" : "REPRICE_DIFFERENCE",
            result);
    }

    private async Task<PricingRuleSet> ResolveRuleSetAsync(DateTime now, CancellationToken ct)
    {
        var existing = await _db.PricingRuleSets.AsNoTracking()
            .Where(x => x.Status == "Published" && x.Currency == _options.Currency)
            .Where(x => x.EffectiveFromUtc <= now && (x.EffectiveToUtc == null || x.EffectiveToUtc >= now))
            .OrderByDescending(x => x.Version)
            .ThenByDescending(x => x.EffectiveFromUtc)
            .ThenBy(x => x.PricingRuleSetId)
            .FirstOrDefaultAsync(ct);

        if (existing is not null)
            return existing;

        var fallback = new PricingRuleSet
        {
            Version = 1,
            Currency = _options.Currency,
            RoundingPolicyCode = _options.RoundingPolicyCode,
            RoundingPolicyVersion = _options.RoundingPolicyVersion,
            TaxPolicyCode = _options.TaxPolicyCode,
            ServiceFeePolicyCode = _options.ServiceFeePolicyCode,
            DiscountPolicyCode = _options.DiscountPolicyCode
        };
        fallback.ConfigurationHash = ComputeConfigurationHash(fallback);
        return fallback;
    }

    private async Task<Dictionary<int, PriceSelection>> ResolvePricesAsync(IReadOnlyList<int> productIds, DateTime now, CancellationToken ct)
    {
        var rows = await _db.ProductPrices.AsNoTracking()
            .Include(x => x.PriceList)
            .Where(x => productIds.Contains(x.ProductId))
            .Where(x => x.PriceList.IsActive)
            .Where(x => x.ValidFrom <= now && (x.ValidTo == null || x.ValidTo >= now))
            .Select(x => new PriceSelection(
                x.ProductId,
                x.ProductPriceId,
                x.PriceListId,
                x.PriceList.Name,
                x.PriceList.Currency,
                x.PriceList.Priority,
                x.PriceList.Version,
                x.PriceIRR,
                x.ValidFrom,
                x.ValidTo))
            .ToListAsync(ct);

        return rows
            .Where(x => x.Currency == _options.Currency)
            .GroupBy(x => x.ProductId)
            .ToDictionary(
                x => x.Key,
                x => x.OrderByDescending(p => p.PriceListName == "Regular")
                    .ThenByDescending(p => p.PriceListPriority)
                    .ThenBy(p => p.PriceListName)
                    .ThenBy(p => p.PriceListId)
                    .ThenByDescending(p => p.ValidFrom)
                    .ThenByDescending(p => p.PriceListVersion)
                    .ThenBy(p => p.ProductPriceId)
                    .First());
    }

    private decimal RoundMoney(decimal value)
    {
        var rounded = Math.Round(value, _options.MoneyScale, _options.MidpointRounding);
        return rounded == 0m ? 0m : rounded;
    }

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    private static void ValidateRequest(PricingRequest request)
    {
        if (request.Items.Count == 0)
            throw new BusinessException(OrderErrors.NoItems);

        if (request.Items.Any(x => x.Quantity <= 0))
            throw new BusinessException(OrderErrors.InvalidItemCount);
    }

    private static string? NormalizeCoupon(string? code) =>
        string.IsNullOrWhiteSpace(code) ? null : code.Trim().ToUpperInvariant();

    private static string ComputeRequestFingerprint(PricingRequest request) =>
        ComputeHash(new
        {
            request.CustomerId,
            request.ShoppingBasketId,
            Items = request.Items
                .OrderBy(x => x.ProductId)
                .Select(x => new { x.ProductId, x.Quantity }),
            Latitude = request.Latitude?.ToString("0.######"),
            Longitude = request.Longitude?.ToString("0.######"),
            CouponCode = NormalizeCoupon(request.CouponCode)
        });

    private static string ComputeConfigurationHash(PricingRuleSet ruleSet) =>
        ComputeHash(new
        {
            ruleSet.Version,
            ruleSet.Currency,
            ruleSet.RoundingPolicyCode,
            ruleSet.RoundingPolicyVersion,
            ruleSet.TaxPolicyCode,
            ruleSet.ServiceFeePolicyCode,
            ruleSet.DiscountPolicyCode
        });

    private static string ComputeHash(object value)
    {
        var json = JsonSerializer.Serialize(value, StableJsonOptions);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    private sealed record PriceSelection(
        int ProductId,
        int ProductPriceId,
        int PriceListId,
        string PriceListName,
        string Currency,
        int PriceListPriority,
        int PriceListVersion,
        long PriceIRR,
        DateTime ValidFrom,
        DateTime? ValidTo);
}
