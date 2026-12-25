using System.Globalization;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Delivery;
using UserApi.Data;

namespace UserApi.Core.DTOs.Orders;

public static class OrderMapper
{
    public static async Task<OrderResponseDto?> LoadForUserAsync(
        ApiDbContext db,
        int customerOrderId,
        string userId,
        CancellationToken ct = default)
    {
        var isOwned = await db.CustomerOrders
            .AsNoTracking()
            .AnyAsync(
                order => order.CustomerOrderId == customerOrderId && order.UserId == userId,
                ct);

        return isOwned
            ? await LoadAsync(db, customerOrderId, ct)
            : null;
    }

    public static async Task<OrderResponseDto?> LoadAsync(
        ApiDbContext db,
        int customerOrderId,
        CancellationToken ct = default)
    {
        var order = await db.CustomerOrders
            .AsNoTracking()
            .Where(x => x.CustomerOrderId == customerOrderId)
            .Select(o => new OrderResponseDto
            {
                CustomerOrderId = o.CustomerOrderId,
                ReceiverName = o.ReceiverName,
                ReceiverLastName = o.ReceiverLastName,
                ReceiverCellNumber = o.ReceiverCellNumber,
                ReceiverAddress = o.ReceiverAddress,
                ReceiverPlate = o.ReceiverPlate,
                ReceiverFloor = o.ReceiverFloor,
                ReceiverUnit = o.ReceiverUnit,
                ReceiverZipCode = o.ReceiverZipCode,
                GeoNameId = o.GeoNameId,
                Latitude = o.Latitude,
                Longitude = o.Longitude,
                HasPod = o.HasPod,
                TotalAmount = o.TotalAmount,
                PricingQuoteId = o.PricingQuoteId,
                Currency = o.Currency,
                ItemsGrossAmount = o.ItemsGrossAmount,
                ItemDiscountAmount = o.ItemDiscountAmount,
                OrderDiscountAmount = o.OrderDiscountAmount,
                SubtotalAmount = o.SubtotalAmount,
                DeliveryDiscountAmount = o.DeliveryDiscountAmount,
                ServiceFee = o.ServiceFee,
                TaxAmount = o.TaxAmount,
                RoundingAdjustment = o.RoundingAdjustment,
                GrandTotal = o.GrandTotal,
                PricingRuleVersion = o.PricingRuleVersion,
                PricingValidUntilUtc = o.PricingValidUntilUtc,
                ServiceAreaId = o.ServiceAreaId,
                ServiceAreaName = o.ServiceAreaName,
                ServiceAreaGeometryVersion = o.ServiceAreaGeometryVersion,
                DeliveryFee = o.DeliveryFee,
                ServiceAreaMinimumOrderAmount = o.ServiceAreaMinimumOrderAmount,
                ServiceAreaEvaluatedAt = o.ServiceAreaEvaluatedAt,
                Status = o.Status,
                PaymentStatus = o.PaymentStatus,
                PaymentTransactionId = o.PaymentTransactionId,
                PaidAt = o.PaidAt,
                FulfillmentTrackingCode = o.FulfillmentTrackingCode,
                FulfillmentState = o.FulfillmentState,
                FulfillmentStatePersian = o.FulfillmentStatePersian,
                InventoryReservationId = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (long?)r.InventoryReservationId)
                    .FirstOrDefault(),
                InventoryReservationStatus = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (Core.Models.Inventory.InventoryReservationStatus?)r.Status)
                    .FirstOrDefault(),
                InventoryReservationExpiresAt = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (DateTime?)r.ExpiresAt)
                    .FirstOrDefault(),
                CreatedAt = o.CreatedAt,
                BasketTitle = o.ShoppingBasketTitle,
                BasketCode = o.ShoppingBasketId,
                Items = o.Items
                    .OrderBy(i => i.CustomerOrderItemId)
                    .Select(i => new OrderItemDto
                    {
                        CustomerOrderItemId = i.CustomerOrderItemId,
                        ProductId = i.ProductId,
                        ProductName = i.ProductName,
                        Count = i.Count,
                        UnitPrice = i.UnitPrice,
                        TotalPrice = i.TotalPrice,
                    })
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

        if (order is null)
            return null;

        await ApplyBasketTitleFallbackAsync(db, order, ct);
        await ApplyCoordinatesFallbackAsync(db, customerOrderId, order, ct);

        order.DeliverySchedule = await LoadDeliveryScheduleAsync(db, customerOrderId, ct);
        return order;
    }

    private static bool HasCoordinates(decimal? latitude, decimal? longitude) =>
        latitude is >= -90 and <= 90 &&
        longitude is >= -180 and <= 180 &&
        (latitude != 0 || longitude != 0);

    private static async Task ApplyCoordinatesFallbackAsync(
        ApiDbContext db,
        int customerOrderId,
        OrderResponseDto order,
        CancellationToken ct)
    {
        if (HasCoordinates(order.Latitude, order.Longitude))
            return;

        var match = await db.CustomerOrders
            .AsNoTracking()
            .Where(x => x.CustomerOrderId == customerOrderId)
            .Select(x => new
            {
                x.UserId,
                x.GeoNameId,
                x.ReceiverAddress,
                x.ReceiverCellNumber,
            })
            .FirstOrDefaultAsync(ct);

        if (string.IsNullOrWhiteSpace(match?.UserId))
            return;

        var address = await db.UserAddresses
            .AsNoTracking()
            .Where(a => a.UserId == match.UserId)
            .Where(a =>
                a.GeoNameId == match.GeoNameId ||
                a.ReceiverAddress == match.ReceiverAddress ||
                a.ReceiverCellNumber == match.ReceiverCellNumber)
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new { a.Latitude, a.Longitude })
            .FirstOrDefaultAsync(ct);

        if (address is null || !HasCoordinates(address.Latitude, address.Longitude))
            return;

        order.Latitude = address.Latitude;
        order.Longitude = address.Longitude;
    }

    public static OrderResponseDto FromEntity(
        CustomerOrder order,
        DeliveryScheduleDto? deliverySchedule = null) =>
        new()
        {
            CustomerOrderId = order.CustomerOrderId,
            ReceiverName = order.ReceiverName,
            ReceiverLastName = order.ReceiverLastName,
            ReceiverCellNumber = order.ReceiverCellNumber,
            ReceiverAddress = order.ReceiverAddress,
            ReceiverPlate = order.ReceiverPlate,
            ReceiverFloor = order.ReceiverFloor,
            ReceiverUnit = order.ReceiverUnit,
            ReceiverZipCode = order.ReceiverZipCode,
            GeoNameId = order.GeoNameId,
            Latitude = order.Latitude,
            Longitude = order.Longitude,
            HasPod = order.HasPod,
            TotalAmount = order.TotalAmount,
            PricingQuoteId = order.PricingQuoteId,
            Currency = order.Currency,
            ItemsGrossAmount = order.ItemsGrossAmount,
            ItemDiscountAmount = order.ItemDiscountAmount,
            OrderDiscountAmount = order.OrderDiscountAmount,
            SubtotalAmount = order.SubtotalAmount,
            DeliveryDiscountAmount = order.DeliveryDiscountAmount,
            ServiceFee = order.ServiceFee,
            TaxAmount = order.TaxAmount,
            RoundingAdjustment = order.RoundingAdjustment,
            GrandTotal = order.GrandTotal,
            PricingRuleVersion = order.PricingRuleVersion,
            PricingValidUntilUtc = order.PricingValidUntilUtc,
            ServiceAreaId = order.ServiceAreaId,
            ServiceAreaName = order.ServiceAreaName,
            ServiceAreaGeometryVersion = order.ServiceAreaGeometryVersion,
            DeliveryFee = order.DeliveryFee,
            ServiceAreaMinimumOrderAmount = order.ServiceAreaMinimumOrderAmount,
            ServiceAreaEvaluatedAt = order.ServiceAreaEvaluatedAt,
            Status = order.Status,
            PaymentStatus = order.PaymentStatus,
            PaymentTransactionId = order.PaymentTransactionId,
            PaidAt = order.PaidAt,
            FulfillmentTrackingCode = order.FulfillmentTrackingCode,
            FulfillmentState = order.FulfillmentState,
            FulfillmentStatePersian = order.FulfillmentStatePersian,
            CreatedAt = order.CreatedAt,
            BasketTitle = order.ShoppingBasketTitle,
            BasketCode = order.ShoppingBasketId,
            Items = order.Items
                .OrderBy(i => i.CustomerOrderItemId)
                .Select(i => new OrderItemDto
                {
                    CustomerOrderItemId = i.CustomerOrderItemId,
                    ProductId = i.ProductId,
                    ProductName = i.ProductName,
                    Count = i.Count,
                    UnitPrice = i.UnitPrice,
                    TotalPrice = i.TotalPrice,
                })
                .ToList(),
            DeliverySchedule = deliverySchedule,
        };

    public static async Task<DeliveryScheduleDto?> LoadDeliveryScheduleAsync(
        ApiDbContext db,
        int customerOrderId,
        CancellationToken ct = default) =>
        await db.OrderDeliverySchedules
            .AsNoTracking()
            .Where(x => x.CustomerOrderId == customerOrderId)
            .Select(s => new DeliveryScheduleDto
            {
                Mode = s.Mode == DeliveryScheduleMode.Default ? "default" : "custom",
                IntervalDays = s.IntervalDays,
                StartDate = s.StartDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Slots = s.Items
                    .OrderBy(i => i.SequenceNumber)
                    .Select(i => new DeliverySlotDto
                    {
                        Id =
                            i.DeliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                            + "-"
                            + i.StartTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
                        Date = i.DeliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        Time = i.StartTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
                        AvailableCapacity = 0,
                        IsAvailable = true,
                    })
                    .ToList(),
            })
            .FirstOrDefaultAsync(ct);

    public static async Task<IReadOnlyList<OrderSummaryDto>> LoadSummariesForUserAsync(
        ApiDbContext db,
        string userId,
        int pageSize = 50,
        DateTime? beforeCreatedAt = null,
        int? beforeOrderId = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 200);
        var query = db.CustomerOrders
            .AsNoTracking()
            .Where(x => x.UserId == userId);
        if (beforeCreatedAt.HasValue)
        {
            var cursorTime = DateTime.SpecifyKind(beforeCreatedAt.Value, DateTimeKind.Utc);
            var cursorId = beforeOrderId ?? int.MaxValue;
            query = query.Where(x =>
                x.CreatedAt < cursorTime ||
                (x.CreatedAt == cursorTime && x.CustomerOrderId < cursorId));
        }

        var orders = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.CustomerOrderId)
            .Take(pageSize)
            .Select(o => new OrderSummaryDto
            {
                CustomerOrderId = o.CustomerOrderId,
                TotalAmount = o.TotalAmount,
                PricingQuoteId = o.PricingQuoteId,
                Currency = o.Currency,
                GrandTotal = o.GrandTotal,
                ServiceAreaId = o.ServiceAreaId,
                ServiceAreaName = o.ServiceAreaName,
                DeliveryFee = o.DeliveryFee,
                Status = o.Status,
                PaymentStatus = o.PaymentStatus,
                FulfillmentTrackingCode = o.FulfillmentTrackingCode,
                FulfillmentState = o.FulfillmentState,
                FulfillmentStatePersian = o.FulfillmentStatePersian,
                InventoryReservationId = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (long?)r.InventoryReservationId)
                    .FirstOrDefault(),
                InventoryReservationStatus = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (Core.Models.Inventory.InventoryReservationStatus?)r.Status)
                    .FirstOrDefault(),
                InventoryReservationExpiresAt = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (DateTime?)r.ExpiresAt)
                    .FirstOrDefault(),
                CreatedAt = o.CreatedAt,
                ItemCount = o.Items.Count,
                ReceiverAddress = o.ReceiverAddress,
                BasketTitle = o.ShoppingBasketTitle,
                BasketCode = o.ShoppingBasketId,
                ReceiverName = o.ReceiverName,
                ReceiverCellNumber = o.ReceiverCellNumber,
                Latitude = o.Latitude,
                Longitude = o.Longitude,
                DeliveryDates = o.DeliverySchedule != null
                    ? o.DeliverySchedule.Items
                        .Select(i => i.DeliveryDate.ToString("yyyy-MM-dd"))
                        .Distinct()
                        .ToList()
                    : new List<string>(),
            })
            .ToListAsync(ct);

        await ApplyBasketTitleFallbackAsync(db, orders, ct);
        return orders;
    }

    public static async Task<IReadOnlyList<AdminOrderSummaryDto>> LoadAllSummariesAsync(
        ApiDbContext db,
        int pageSize = 50,
        DateTime? beforeCreatedAt = null,
        int? beforeOrderId = null,
        CancellationToken ct = default)
    {
        pageSize = Math.Clamp(pageSize, 1, 200);
        var query = db.CustomerOrders.AsNoTracking();
        if (beforeCreatedAt.HasValue)
        {
            var cursorTime = DateTime.SpecifyKind(beforeCreatedAt.Value, DateTimeKind.Utc);
            var cursorId = beforeOrderId ?? int.MaxValue;
            query = query.Where(x =>
                x.CreatedAt < cursorTime ||
                (x.CreatedAt == cursorTime && x.CustomerOrderId < cursorId));
        }

        var orders = await query
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.CustomerOrderId)
            .Take(pageSize)
            .Select(o => new AdminOrderSummaryDto
            {
                CustomerOrderId = o.CustomerOrderId,
                UserId = o.UserId,
                ReceiverName = o.ReceiverName,
                ReceiverLastName = o.ReceiverLastName,
                ReceiverCellNumber = o.ReceiverCellNumber,
                TotalAmount = o.TotalAmount,
                PricingQuoteId = o.PricingQuoteId,
                Currency = o.Currency,
                GrandTotal = o.GrandTotal,
                ServiceAreaId = o.ServiceAreaId,
                ServiceAreaName = o.ServiceAreaName,
                DeliveryFee = o.DeliveryFee,
                Status = o.Status,
                PaymentStatus = o.PaymentStatus,
                FulfillmentTrackingCode = o.FulfillmentTrackingCode,
                FulfillmentState = o.FulfillmentState,
                FulfillmentStatePersian = o.FulfillmentStatePersian,
                InventoryReservationId = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (long?)r.InventoryReservationId)
                    .FirstOrDefault(),
                InventoryReservationStatus = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (Core.Models.Inventory.InventoryReservationStatus?)r.Status)
                    .FirstOrDefault(),
                InventoryReservationExpiresAt = db.InventoryReservations
                    .Where(r => r.OrderId == o.CustomerOrderId)
                    .Select(r => (DateTime?)r.ExpiresAt)
                    .FirstOrDefault(),
                CreatedAt = o.CreatedAt,
                ItemCount = o.Items.Count,
                ReceiverAddress = o.ReceiverAddress,
                BasketTitle = o.ShoppingBasketTitle,
                BasketCode = o.ShoppingBasketId,
            })
            .ToListAsync(ct);

        await ApplyBasketTitleFallbackAsync(db, orders, ct);
        return orders;
    }

    private static async Task ApplyBasketTitleFallbackAsync(
        ApiDbContext db,
        OrderResponseDto order,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(order.BasketTitle))
            return;

        if (order.BasketCode is not > 0)
            return;

        order.BasketTitle = await db.ShoppingBaskets
            .AsNoTracking()
            .Where(b => b.ShoppingBasketId == order.BasketCode)
            .Select(b => b.Title)
            .FirstOrDefaultAsync(ct);
    }

    private static async Task ApplyBasketTitleFallbackAsync(
        ApiDbContext db,
        IReadOnlyList<OrderSummaryDto> orders,
        CancellationToken ct)
    {
        var missingBasketIds = orders
            .Where(o => string.IsNullOrWhiteSpace(o.BasketTitle) && o.BasketCode is > 0)
            .Select(o => o.BasketCode!.Value)
            .Distinct()
            .ToList();

        if (missingBasketIds.Count == 0)
            return;

        var titles = await db.ShoppingBaskets
            .AsNoTracking()
            .Where(b => missingBasketIds.Contains(b.ShoppingBasketId))
            .ToDictionaryAsync(b => b.ShoppingBasketId, b => b.Title, ct);

        foreach (var order in orders)
        {
            if (!string.IsNullOrWhiteSpace(order.BasketTitle))
                continue;

            if (order.BasketCode is > 0 &&
                titles.TryGetValue(order.BasketCode.Value, out var title))
            {
                order.BasketTitle = title;
            }
        }
    }
}
