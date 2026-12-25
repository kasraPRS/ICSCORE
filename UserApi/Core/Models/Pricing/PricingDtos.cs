namespace UserApi.Core.Models.Pricing;

public record PricingRequest(
    string? CustomerId,
    int? ShoppingBasketId,
    IReadOnlyList<PricingRequestItem> Items,
    decimal? Latitude,
    decimal? Longitude,
    string? CouponCode = null,
    string? IdempotencyKey = null);

public record PricingRequestItem(int ProductId, decimal Quantity);

public record PricingResult(
    string Currency,
    long? QuoteId,
    DateTime CalculatedAtUtc,
    DateTime? ValidUntilUtc,
    int? RuleSetId,
    int RuleSetVersion,
    string ConfigurationHash,
    string RequestFingerprint,
    string ResultHash,
    int? ServiceAreaId,
    string? ServiceAreaName,
    int? ServiceAreaGeometryVersion,
    decimal? ServiceAreaMinimumOrderAmount,
    decimal ItemsGrossAmount,
    decimal ItemDiscountAmount,
    decimal OrderDiscountAmount,
    decimal SubtotalAmount,
    decimal DeliveryFee,
    decimal DeliveryDiscountAmount,
    decimal ServiceFee,
    decimal TaxAmount,
    decimal RoundingAdjustment,
    decimal GrandTotal,
    bool IsApproximate,
    IReadOnlyList<string> ApproximationReasons,
    string RoundingPolicyCode,
    int RoundingPolicyVersion,
    IReadOnlyList<PricingLineResult> Lines,
    IReadOnlyList<PricingAdjustmentResult> Adjustments,
    IReadOnlyList<PricingDiagnostic> Diagnostics);

public record PricingLineResult(
    int ProductId,
    string ProductNameSnapshot,
    string ProductSkuSnapshot,
    decimal Quantity,
    string? Unit,
    decimal BaseUnitPrice,
    decimal EffectiveUnitPrice,
    decimal GrossAmount,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal NetAmount,
    int? PriceListId,
    int? PriceListVersion,
    string UnitPriceSource,
    string CalculationDetailsJson);

public record PricingAdjustmentResult(
    string Type,
    string Scope,
    string? SourceId,
    string? Code,
    string Description,
    decimal Amount,
    int Priority,
    string RuleVersion,
    string MetadataJson);

public record PricingDiagnostic(string Code, string Message, string Severity);

public record PricingReconciliationResult(
    int OrderId,
    decimal OriginalAmount,
    decimal RecalculatedAmount,
    decimal DifferenceAmount,
    decimal DifferencePercentage,
    bool IsWithinTolerance,
    string ReasonCode,
    PricingResult RecalculatedPricing);
