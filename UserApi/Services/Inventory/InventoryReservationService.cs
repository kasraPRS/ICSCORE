using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Inventory;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Inventory;
using UserApi.Core.Models.Inventory;
using UserApi.Data;

namespace UserApi.Services.Inventory;

public sealed class InventoryReservationService : IInventoryReservationService
{
    private readonly ApiDbContext _db;
    private readonly InventoryReservationOptions _options;
    private readonly ILogger<InventoryReservationService> _logger;

    public InventoryReservationService(
        ApiDbContext db,
        IOptions<InventoryReservationOptions> options,
        ILogger<InventoryReservationService> logger)
    {
        _db = db;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<InventoryReservationResponseDto> CreateAsync(
        CreateInventoryReservationRequestDto request,
        string? userId,
        string? createdBy,
        CancellationToken ct = default)
    {
        if (!_options.Enabled)
            throw new BusinessException(InventoryReservationErrors.Disabled);

        var normalizedItems = await NormalizeItemsAsync(request, ct);
        var payloadHash = ComputePayloadHash(request, normalizedItems, userId);
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey)
            ? null
            : request.IdempotencyKey.Trim();

        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await _db.InventoryReservations
                .Include(x => x.Items)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.UserId == userId && x.IdempotencyKey == idempotencyKey, ct);

            if (existing is not null)
            {
                if (!string.Equals(existing.PayloadHash, payloadHash, StringComparison.Ordinal))
                    throw new BusinessException(InventoryReservationErrors.IdempotencyConflict);

                return Map(existing);
            }
        }

        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction ? await _db.Database.BeginTransactionAsync(ct) : null;

        var products = await _db.Products
            .Where(x => normalizedItems.Keys.Contains(x.ProductId))
            .ToDictionaryAsync(x => x.ProductId, ct);

        if (products.Count != normalizedItems.Count || products.Values.Any(x => !x.IsActive))
            throw new BusinessException(OrderErrors.ProductNotFound);

        var now = DateTime.UtcNow;
        var expirationMinutes = request.ExpirationMinutes.GetValueOrDefault(_options.DefaultExpirationMinutes);
        if (expirationMinutes <= 0)
            expirationMinutes = _options.DefaultExpirationMinutes;

        var reservation = new InventoryReservation
        {
            ReservationNumber = $"IR-{now:yyyyMMddHHmmss}-{Guid.NewGuid():N}"[..32],
            UserId = userId,
            BasketId = request.BasketId,
            CheckoutId = string.IsNullOrWhiteSpace(request.CheckoutId) ? null : request.CheckoutId.Trim(),
            OrderId = request.OrderId,
            Status = InventoryReservationStatus.Pending,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(expirationMinutes),
            IdempotencyKey = idempotencyKey,
            PayloadHash = payloadHash,
            CreatedBy = createdBy
        };

        _db.InventoryReservations.Add(reservation);
        await _db.SaveChangesAsync(ct);

        foreach (var (productId, quantity) in normalizedItems.OrderBy(x => x.Key))
        {
            var product = products[productId];
            await HoldProductAsync(productId, quantity, ct);

            reservation.Items.Add(new InventoryReservationItem
            {
                ProductId = product.ProductId,
                ProductSkuSnapshot = product.SKU,
                ProductNameSnapshot = product.NameFa,
                Quantity = quantity,
                Status = InventoryReservationStatus.Active,
                CreatedAt = now
            });
        }

        reservation.Status = InventoryReservationStatus.Active;
        reservation.UpdatedAt = DateTime.UtcNow;
        AddAudit(reservation, "ReservationCreated", InventoryReservationStatus.Pending, reservation.Status, null);

        await _db.SaveChangesAsync(ct);
        if (ownsTransaction && transaction is not null)
            await transaction.CommitAsync(ct);

        _logger.LogInformation(
            "ReservationCreated ReservationId={ReservationId} OrderId={OrderId} BasketId={BasketId} UserId={UserId} ExpiresAt={ExpiresAt}",
            reservation.InventoryReservationId,
            reservation.OrderId,
            reservation.BasketId,
            reservation.UserId,
            reservation.ExpiresAt);

        return Map(reservation);
    }

    public async Task<InventoryReservationResponseDto> CaptureForPaidOrderAsync(
        int orderId,
        string paymentTransactionId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(paymentTransactionId))
            throw new BusinessException(InventoryReservationErrors.PaymentNotVerified);

        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction ? await _db.Database.BeginTransactionAsync(ct) : null;

        var order = await _db.CustomerOrders
            .FirstOrDefaultAsync(x => x.CustomerOrderId == orderId, ct);

        if (order is null)
            throw new BusinessException(OrderErrors.NotFound);

        if (!string.Equals(order.PaymentStatus, "Paid", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(order.PaymentTransactionId, paymentTransactionId, StringComparison.Ordinal))
        {
            throw new BusinessException(InventoryReservationErrors.PaymentNotVerified);
        }

        var reservation = await LoadReservationForUpdateByOrderAsync(orderId, ct);
        if (reservation is null)
            throw new BusinessException(InventoryReservationErrors.NotFound);

        await _db.Entry(reservation).Collection(x => x.Items).LoadAsync(ct);

        if (reservation.Status == InventoryReservationStatus.Captured)
            return Map(reservation);

        if (reservation.Status is InventoryReservationStatus.Released or InventoryReservationStatus.Expired)
            throw new BusinessException(InventoryReservationErrors.InvalidState);

        if (reservation.Status != InventoryReservationStatus.Active)
            throw new BusinessException(InventoryReservationErrors.InvalidState);

        var now = DateTime.UtcNow;
        if (reservation.ExpiresAt <= now)
        {
            await ReleaseLoadedReservationAsync(reservation, "ExpiredBeforeCapture", InventoryReservationStatus.Expired, ct);
            await _db.SaveChangesAsync(ct);
            if (ownsTransaction && transaction is not null)
                await transaction.CommitAsync(ct);
            throw new BusinessException(InventoryReservationErrors.Expired);
        }

        foreach (var item in reservation.Items.OrderBy(x => x.ProductId))
            await CaptureProductAsync(item.ProductId, item.Quantity, ct);

        var previous = reservation.Status;
        reservation.Status = InventoryReservationStatus.Captured;
        reservation.CapturedAt = now;
        reservation.UpdatedAt = now;
        foreach (var item in reservation.Items)
            item.Status = InventoryReservationStatus.Captured;

        AddAudit(reservation, "ReservationCaptured", previous, reservation.Status, paymentTransactionId);

        await _db.SaveChangesAsync(ct);
        if (ownsTransaction && transaction is not null)
            await transaction.CommitAsync(ct);

        _logger.LogInformation(
            "ReservationCaptured ReservationId={ReservationId} OrderId={OrderId} PaymentTransactionId={PaymentTransactionId}",
            reservation.InventoryReservationId,
            orderId,
            paymentTransactionId);

        return Map(reservation);
    }

    public async Task<InventoryReservationResponseDto> ReleaseAsync(
        long reservationId,
        string reason,
        string? userId,
        bool requireOwnership,
        CancellationToken ct = default)
    {
        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var transaction = ownsTransaction ? await _db.Database.BeginTransactionAsync(ct) : null;

        var reservation = await LoadReservationForUpdateAsync(reservationId, ct);
        if (reservation is null)
            throw new BusinessException(InventoryReservationErrors.NotFound);

        if (requireOwnership && reservation.UserId != userId)
            throw new BusinessException(InventoryReservationErrors.OwnershipMismatch);

        await _db.Entry(reservation).Collection(x => x.Items).LoadAsync(ct);

        if (reservation.Status is InventoryReservationStatus.Released or InventoryReservationStatus.Expired)
            return Map(reservation);

        if (reservation.Status == InventoryReservationStatus.Captured)
            throw new BusinessException(InventoryReservationErrors.AlreadyCaptured);

        if (reservation.Status != InventoryReservationStatus.Active)
            throw new BusinessException(InventoryReservationErrors.InvalidState);

        await ReleaseLoadedReservationAsync(reservation, reason, InventoryReservationStatus.Released, ct);
        await _db.SaveChangesAsync(ct);
        if (ownsTransaction && transaction is not null)
            await transaction.CommitAsync(ct);

        _logger.LogInformation(
            "ReservationReleased ReservationId={ReservationId} OrderId={OrderId} Reason={Reason}",
            reservation.InventoryReservationId,
            reservation.OrderId,
            reason);

        return Map(reservation);
    }

    public async Task<int> ReleaseExpiredBatchAsync(int batchSize, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var ids = await _db.InventoryReservations
            .AsNoTracking()
            .Where(x => x.Status == InventoryReservationStatus.Active && x.ExpiresAt <= now)
            .OrderBy(x => x.ExpiresAt)
            .Select(x => x.InventoryReservationId)
            .Take(Math.Clamp(batchSize, 1, 1000))
            .ToListAsync(ct);

        var released = 0;
        foreach (var id in ids)
        {
            try
            {
                await ReleaseAsync(id, "Expired", null, requireOwnership: false, ct);
                released++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "ExpirationJobFailed ReservationId={ReservationId}", id);
            }
        }

        return released;
    }

    public async Task<InventoryReservationResponseDto?> GetAsync(
        long reservationId,
        string? userId,
        bool requireOwnership,
        CancellationToken ct = default)
    {
        var reservation = await _db.InventoryReservations
            .AsNoTracking()
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.InventoryReservationId == reservationId, ct);

        if (reservation is null)
            return null;

        if (requireOwnership && reservation.UserId != userId)
            throw new BusinessException(InventoryReservationErrors.OwnershipMismatch);

        return Map(reservation);
    }

    public async Task<InventoryReservationResponseDto?> GetByOrderAsync(
        int orderId,
        string? userId,
        bool requireOwnership,
        CancellationToken ct = default)
    {
        var reservation = await _db.InventoryReservations
            .AsNoTracking()
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.OrderId == orderId, ct);

        if (reservation is null)
            return null;

        if (requireOwnership && reservation.UserId != userId)
            throw new BusinessException(InventoryReservationErrors.OwnershipMismatch);

        return Map(reservation);
    }

    public async Task<PagedInventoryReservationResponseDto> QueryAsync(
        InventoryReservationQueryDto query,
        CancellationToken ct = default)
    {
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 200);

        var reservations = _db.InventoryReservations.AsNoTracking().Include(x => x.Items).AsQueryable();

        if (query.Status is not null)
            reservations = reservations.Where(x => x.Status == query.Status);
        if (query.ProductId is not null)
            reservations = reservations.Where(x => x.Items.Any(i => i.ProductId == query.ProductId));
        if (!string.IsNullOrWhiteSpace(query.Sku))
            reservations = reservations.Where(x => x.Items.Any(i => i.ProductSkuSnapshot == query.Sku));
        if (!string.IsNullOrWhiteSpace(query.UserId))
            reservations = reservations.Where(x => x.UserId == query.UserId);
        if (query.BasketId is not null)
            reservations = reservations.Where(x => x.BasketId == query.BasketId);
        if (!string.IsNullOrWhiteSpace(query.CheckoutId))
            reservations = reservations.Where(x => x.CheckoutId == query.CheckoutId);
        if (query.OrderId is not null)
            reservations = reservations.Where(x => x.OrderId == query.OrderId);
        if (query.CreatedFrom is not null)
            reservations = reservations.Where(x => x.CreatedAt >= query.CreatedFrom);
        if (query.CreatedTo is not null)
            reservations = reservations.Where(x => x.CreatedAt <= query.CreatedTo);
        if (query.ExpiresFrom is not null)
            reservations = reservations.Where(x => x.ExpiresAt >= query.ExpiresFrom);
        if (query.ExpiresTo is not null)
            reservations = reservations.Where(x => x.ExpiresAt <= query.ExpiresTo);
        if (!string.IsNullOrWhiteSpace(query.ReleaseReason))
            reservations = reservations.Where(x => x.ReleaseReason == query.ReleaseReason);

        reservations = query.SortBy?.ToLowerInvariant() switch
        {
            "expiresat" => query.Desc ? reservations.OrderByDescending(x => x.ExpiresAt) : reservations.OrderBy(x => x.ExpiresAt),
            "status" => query.Desc ? reservations.OrderByDescending(x => x.Status) : reservations.OrderBy(x => x.Status),
            _ => query.Desc ? reservations.OrderByDescending(x => x.CreatedAt) : reservations.OrderBy(x => x.CreatedAt)
        };

        var total = await reservations.CountAsync(ct);
        var items = await reservations
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return new PagedInventoryReservationResponseDto
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
            Items = items.Select(Map).ToList()
        };
    }

    private async Task<Dictionary<int, decimal>> NormalizeItemsAsync(
        CreateInventoryReservationRequestDto request,
        CancellationToken ct)
    {
        var sourceItems = request.Items;

        if ((sourceItems is null || sourceItems.Count == 0) && request.BasketId is > 0)
        {
            sourceItems = await _db.shoppingBasketItems
                .AsNoTracking()
                .Where(x => x.ShoppingBasketId == request.BasketId)
                .Select(x => new CreateInventoryReservationItemDto
                {
                    ProductId = x.ProductId,
                    Quantity = x.Quantity
                })
                .ToListAsync(ct);
        }

        if (sourceItems is null || sourceItems.Count == 0)
            throw new BusinessException(OrderErrors.NoItems);

        var result = new Dictionary<int, decimal>();
        foreach (var item in sourceItems)
        {
            if (item.ProductId <= 0)
                throw new BusinessException(OrderErrors.ProductNotFound);

            if (item.Quantity <= 0)
                throw new BusinessException(InventoryReservationErrors.InvalidQuantity);

            result[item.ProductId] = result.TryGetValue(item.ProductId, out var current)
                ? current + item.Quantity
                : item.Quantity;
        }

        return result;
    }

    private async Task HoldProductAsync(int productId, decimal quantity, CancellationToken ct)
    {
        var lots = await LockLotsAsync(productId, ct);
        var available = lots.Sum(x => x.QtyOnHand - x.ReservedQuantity);

        if (available < quantity)
        {
            _logger.LogWarning(
                "InsufficientStock ProductId={ProductId} Requested={Requested} Available={Available}",
                productId,
                quantity,
                available);
            throw new BusinessException(InventoryReservationErrors.InsufficientStock);
        }

        var remaining = quantity;
        foreach (var lot in lots)
        {
            if (remaining <= 0)
                break;

            var lotAvailable = lot.QtyOnHand - lot.ReservedQuantity;
            if (lotAvailable <= 0)
                continue;

            var allocated = Math.Min(lotAvailable, remaining);
            lot.ReservedQuantity += allocated;
            remaining -= allocated;
        }

        if (remaining > 0)
            throw new BusinessException(InventoryReservationErrors.ConcurrencyConflict);
    }

    private async Task CaptureProductAsync(int productId, decimal quantity, CancellationToken ct)
    {
        var lots = await LockLotsAsync(productId, ct);
        var remaining = quantity;

        foreach (var lot in lots.Where(x => x.ReservedQuantity > 0))
        {
            if (remaining <= 0)
                break;

            var captured = Math.Min(lot.ReservedQuantity, remaining);
            lot.ReservedQuantity -= captured;
            lot.QtyOnHand -= captured;
            remaining -= captured;
        }

        if (remaining > 0)
            throw new BusinessException(InventoryReservationErrors.ConcurrencyConflict);
    }

    private async Task ReleaseProductAsync(int productId, decimal quantity, CancellationToken ct)
    {
        var lots = await LockLotsAsync(productId, ct);
        var remaining = quantity;

        foreach (var lot in lots.Where(x => x.ReservedQuantity > 0))
        {
            if (remaining <= 0)
                break;

            var released = Math.Min(lot.ReservedQuantity, remaining);
            lot.ReservedQuantity -= released;
            remaining -= released;
        }

        if (remaining > 0)
            throw new BusinessException(InventoryReservationErrors.ConcurrencyConflict);
    }

    private Task<List<InventoryLot>> LockLotsAsync(int productId, CancellationToken ct) =>
        _db.InventoryLots
            .FromSqlInterpolated($"""
                SELECT *
                FROM "InventoryLots"
                WHERE "ProductId" = {productId}
                ORDER BY "ExpireDate" NULLS LAST, "ReceivedAt", "LotId"
                FOR UPDATE
                """)
            .ToListAsync(ct);

    private async Task ReleaseLoadedReservationAsync(
        InventoryReservation reservation,
        string reason,
        InventoryReservationStatus newStatus,
        CancellationToken ct)
    {
        var previous = reservation.Status;
        foreach (var item in reservation.Items.OrderBy(x => x.ProductId))
        {
            await ReleaseProductAsync(item.ProductId, item.Quantity, ct);
            item.Status = newStatus;
        }

        var now = DateTime.UtcNow;
        reservation.Status = newStatus;
        reservation.ReleasedAt = now;
        reservation.ReleaseReason = reason;
        reservation.UpdatedAt = now;

        AddAudit(reservation, newStatus == InventoryReservationStatus.Expired ? "ReservationExpired" : "ReservationReleased", previous, newStatus, reason);
    }

    private async Task<InventoryReservation?> LoadReservationForUpdateAsync(
        long reservationId,
        CancellationToken ct) =>
        await _db.InventoryReservations
            .FromSqlInterpolated($"""
            SELECT r.*, r.xmin AS xmin
            FROM "InventoryReservations" AS r
            WHERE r."InventoryReservationId" = {reservationId}
            FOR UPDATE
            """)
            .FirstOrDefaultAsync(ct);

    private async Task<InventoryReservation?> LoadReservationForUpdateByOrderAsync(
        int orderId,
        CancellationToken ct) =>
        await _db.InventoryReservations
            .FromSqlInterpolated($"""
            SELECT r.*, r.xmin AS xmin
            FROM "InventoryReservations" AS r
            WHERE r."OrderId" = {orderId}
            FOR UPDATE
            """)
            .FirstOrDefaultAsync(ct);

    private void AddAudit(
        InventoryReservation reservation,
        string action,
        InventoryReservationStatus? previous,
        InventoryReservationStatus current,
        string? details)
    {
        _db.InventoryReservationAuditLogs.Add(new InventoryReservationAuditLog
        {
            InventoryReservationId = reservation.InventoryReservationId == 0 ? null : reservation.InventoryReservationId,
            Action = action,
            PreviousStatus = previous?.ToString(),
            NewStatus = current.ToString(),
            UserId = reservation.UserId,
            OrderId = reservation.OrderId,
            BasketId = reservation.BasketId,
            Reason = reservation.ReleaseReason,
            Details = details
        });
    }

    private static string ComputePayloadHash(
        CreateInventoryReservationRequestDto request,
        Dictionary<int, decimal> normalizedItems,
        string? userId)
    {
        var canonical = new StringBuilder();
        canonical.Append(userId).Append('|')
            .Append(request.BasketId).Append('|')
            .Append(request.CheckoutId?.Trim()).Append('|')
            .Append(request.OrderId).Append('|');

        foreach (var item in normalizedItems.OrderBy(x => x.Key))
            canonical.Append(item.Key).Append(':').Append(item.Value.ToString("0.###")).Append(';');

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical.ToString()));
        return Convert.ToHexString(bytes);
    }

    private static InventoryReservationResponseDto Map(InventoryReservation reservation) =>
        new()
        {
            InventoryReservationId = reservation.InventoryReservationId,
            ReservationNumber = reservation.ReservationNumber,
            UserId = reservation.UserId,
            BasketId = reservation.BasketId,
            CheckoutId = reservation.CheckoutId,
            OrderId = reservation.OrderId,
            Status = reservation.Status,
            CreatedAt = reservation.CreatedAt,
            ExpiresAt = reservation.ExpiresAt,
            CapturedAt = reservation.CapturedAt,
            ReleasedAt = reservation.ReleasedAt,
            ReleaseReason = reservation.ReleaseReason,
            Items = reservation.Items
                .OrderBy(x => x.InventoryReservationItemId)
                .Select(x => new InventoryReservationItemResponseDto
                {
                    InventoryReservationItemId = x.InventoryReservationItemId,
                    ProductId = x.ProductId,
                    ProductSku = x.ProductSkuSnapshot,
                    ProductName = x.ProductNameSnapshot,
                    Quantity = x.Quantity,
                    Status = x.Status
                })
                .ToList()
        };
}
