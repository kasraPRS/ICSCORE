using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs.Delivery.Admin;

namespace UserApi.Data.Repositories;

public class AdminDeliveryRepository : IAdminDeliveryRepository
{
    private readonly ApiDbContext _db;

    public AdminDeliveryRepository(ApiDbContext db) => _db = db;

    public async Task<IReadOnlyList<AdminDeliveryPolicyDto>> GetPoliciesAsync(CancellationToken ct = default)
    {
        if (!await _db.DeliveryPlanningPolicies.AnyAsync(ct))
        {
            await _db.DeliveryPlanningPolicies.AddAsync(DeliveryPlanningPolicy.CreateDefault(), ct);
            await _db.SaveChangesAsync(ct);
        }

        var policies = await _db.DeliveryPlanningPolicies
            .AsNoTracking()
            .OrderByDescending(x => x.IsActive)
            .ThenBy(x => x.DeliveryPlanningPolicyId)
            .ToListAsync(ct);

        return policies.Select(AdminDeliveryMapper.ToPolicyDto).ToList();
    }

    public Task<DeliveryPlanningPolicy?> GetPolicyByIdAsync(int id, CancellationToken ct = default) =>
        _db.DeliveryPlanningPolicies.FirstOrDefaultAsync(x => x.DeliveryPlanningPolicyId == id, ct);

    public async Task<DeliveryPlanningPolicy?> GetActivePolicyTrackedAsync(CancellationToken ct = default)
    {
        var policy = await _db.DeliveryPlanningPolicies
            .Where(x => x.IsActive)
            .OrderBy(x => x.DeliveryPlanningPolicyId)
            .FirstOrDefaultAsync(ct);

        if (policy is not null)
            return policy;

        var seeded = DeliveryPlanningPolicy.CreateDefault();
        await _db.DeliveryPlanningPolicies.AddAsync(seeded, ct);
        await _db.SaveChangesAsync(ct);
        return seeded;
    }

    public async Task DeactivateAllPoliciesAsync(CancellationToken ct = default)
    {
        var policies = await _db.DeliveryPlanningPolicies.Where(x => x.IsActive).ToListAsync(ct);
        foreach (var policy in policies)
            policy.Deactivate();
    }

    public async Task<IReadOnlyList<AdminTimeWindowDto>> GetTimeWindowsAsync(CancellationToken ct = default)
    {
        if (!await _db.DeliveryTimeWindows.AnyAsync(ct))
        {
            var windows = new[]
            {
                DeliveryTimeWindow.Create(new TimeOnly(8, 0), new TimeOnly(10, 0), "صبح زود", 20, 1, "Early Morning"),
                DeliveryTimeWindow.Create(new TimeOnly(10, 0), new TimeOnly(12, 0), "صبح", 20, 2, "Morning"),
                DeliveryTimeWindow.Create(new TimeOnly(14, 0), new TimeOnly(16, 0), "بعدازظهر", 20, 3, "Afternoon"),
                DeliveryTimeWindow.Create(new TimeOnly(16, 0), new TimeOnly(18, 0), "عصر", 20, 4, "Evening"),
            };
            await _db.DeliveryTimeWindows.AddRangeAsync(windows, ct);
            await _db.SaveChangesAsync(ct);
        }

        var items = await _db.DeliveryTimeWindows
            .AsNoTracking()
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);

        return items.Select(AdminDeliveryMapper.ToTimeWindowDto).ToList();
    }

    public Task<DeliveryTimeWindow?> GetTimeWindowByIdAsync(int id, CancellationToken ct = default) =>
        _db.DeliveryTimeWindows.FirstOrDefaultAsync(x => x.DeliveryTimeWindowId == id, ct);

    public async Task AddTimeWindowAsync(DeliveryTimeWindow window, CancellationToken ct = default)
    {
        await _db.DeliveryTimeWindows.AddAsync(window, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteTimeWindowAsync(DeliveryTimeWindow window, CancellationToken ct = default)
    {
        _db.DeliveryTimeWindows.Remove(window);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<AdminDaySlotDto>> GetSlotsAsync(
        AdminSlotFilterDto filter,
        CancellationToken ct = default)
    {
        var blackouts = await GetAllBlackoutsAsync(ct);
        var query = _db.DeliveryDaySlots.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Date)
            && DateOnly.TryParse(filter.Date, CultureInfo.InvariantCulture, out var exactDate))
        {
            query = query.Where(x => x.DeliveryDate == exactDate);
        }

        if (!string.IsNullOrWhiteSpace(filter.FromDate)
            && DateOnly.TryParse(filter.FromDate, CultureInfo.InvariantCulture, out var fromDate))
        {
            query = query.Where(x => x.DeliveryDate >= fromDate);
        }

        if (!string.IsNullOrWhiteSpace(filter.ToDate)
            && DateOnly.TryParse(filter.ToDate, CultureInfo.InvariantCulture, out var toDate))
        {
            query = query.Where(x => x.DeliveryDate <= toDate);
        }

        if (filter.TimeWindowId is not null)
            query = query.Where(x => x.DeliveryTimeWindowId == filter.TimeWindowId);

        if (filter.IsClosed is not null)
            query = query.Where(x => x.IsClosed == filter.IsClosed);

        var slots = await query
            .OrderBy(x => x.DeliveryDate)
            .ThenBy(x => x.StartTime)
            .Select(x => new
            {
                x.DeliveryDaySlotId,
                x.DeliveryDate,
                x.StartTime,
                x.EndTime,
                x.DeliveryTimeWindowId,
                TimeWindowName = x.DeliveryTimeWindow != null ? x.DeliveryTimeWindow.LabelFa : null,
                x.MaxCapacity,
                x.ReservedCount,
                x.IsClosed,
            })
            .ToListAsync(ct);

        return slots.Select(x => new AdminDaySlotDto
        {
            Id = x.DeliveryDaySlotId,
            Date = x.DeliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            StartTime = x.StartTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
            EndTime = x.EndTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
            TimeWindowId = x.DeliveryTimeWindowId,
            TimeWindowName = x.TimeWindowName,
            MaxCapacity = x.MaxCapacity,
            ReservedCount = x.ReservedCount,
            AvailableCapacity = Math.Max(0, x.MaxCapacity - x.ReservedCount),
            IsClosed = x.IsClosed,
            IsBlackout = blackouts.Any(b => b.Matches(x.DeliveryDate)),
        }).ToList();
    }

    public Task<DeliveryDaySlot?> GetSlotByIdAsync(int id, CancellationToken ct = default) =>
        _db.DeliveryDaySlots
            .Include(x => x.DeliveryTimeWindow)
            .FirstOrDefaultAsync(x => x.DeliveryDaySlotId == id, ct);

    public async Task<IReadOnlyList<AdminBlackoutDateDto>> GetBlackoutDatesAsync(CancellationToken ct = default)
    {
        var items = await _db.DeliveryBlackoutDates
            .AsNoTracking()
            .OrderBy(x => x.Date)
            .ToListAsync(ct);

        return items.Select(AdminDeliveryMapper.ToBlackoutDto).ToList();
    }

    public Task<DeliveryBlackoutDate?> GetBlackoutByIdAsync(int id, CancellationToken ct = default) =>
        _db.DeliveryBlackoutDates.FirstOrDefaultAsync(x => x.DeliveryBlackoutDateId == id, ct);

    public async Task AddBlackoutAsync(DeliveryBlackoutDate blackout, CancellationToken ct = default)
    {
        await _db.DeliveryBlackoutDates.AddAsync(blackout, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task DeleteBlackoutAsync(DeliveryBlackoutDate blackout, CancellationToken ct = default)
    {
        _db.DeliveryBlackoutDates.Remove(blackout);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<bool> IsBlackoutDateAsync(DateOnly date, CancellationToken ct = default)
    {
        var blackouts = await GetAllBlackoutsAsync(ct);
        return blackouts.Any(x => x.Matches(date));
    }

    public async Task<IReadOnlyList<DeliveryBlackoutDate>> GetAllBlackoutsAsync(CancellationToken ct = default) =>
        await _db.DeliveryBlackoutDates.AsNoTracking().ToListAsync(ct);

    public async Task<IReadOnlyList<AdminReservationDto>> GetReservationsAsync(
        AdminReservationFilterDto filter,
        CancellationToken ct = default)
    {
        var query = _db.DeliverySlotReservations.AsNoTracking().AsQueryable();

        if (filter.SlotId is not null)
            query = query.Where(x => x.DeliveryDaySlotId == filter.SlotId);

        if (filter.OrderId is not null)
            query = query.Where(x => x.CustomerOrderId == filter.OrderId);

        if (!string.IsNullOrWhiteSpace(filter.ReservationStatus)
            && Enum.TryParse<DeliverySlotReservationStatus>(
                filter.ReservationStatus,
                ignoreCase: true,
                out var status))
        {
            query = query.Where(x => x.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(filter.Date)
            && DateOnly.TryParse(filter.Date, CultureInfo.InvariantCulture, out var dateFilter))
        {
            query = query.Where(r =>
                _db.DeliveryDaySlots.Any(s =>
                    s.DeliveryDaySlotId == r.DeliveryDaySlotId && s.DeliveryDate == dateFilter));
        }

        return await (
            from r in query
            join slot in _db.DeliveryDaySlots.AsNoTracking()
                on r.DeliveryDaySlotId equals slot.DeliveryDaySlotId
            join tw in _db.DeliveryTimeWindows.AsNoTracking()
                on slot.DeliveryTimeWindowId equals tw.DeliveryTimeWindowId into twGroup
            from tw in twGroup.DefaultIfEmpty()
            join order in _db.CustomerOrders.AsNoTracking()
                on r.CustomerOrderId equals order.CustomerOrderId into orderGroup
            from order in orderGroup.DefaultIfEmpty()
            join user in _db.Users.AsNoTracking()
                on order.UserId equals user.Id into userGroup
            from user in userGroup.DefaultIfEmpty()
            orderby r.CreatedAt descending
            select new AdminReservationDto
            {
                ReservationId = r.DeliverySlotReservationId,
                Status = r.Status.ToString(),
                SlotId = slot.DeliveryDaySlotId,
                SlotDate = slot.DeliveryDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                SlotStartTime = slot.StartTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
                SlotEndTime = slot.EndTime.ToString("HH\\:mm", CultureInfo.InvariantCulture),
                TimeWindowId = slot.DeliveryTimeWindowId,
                TimeWindowName = tw != null ? tw.LabelFa : null,
                OrderId = r.CustomerOrderId,
                CustomerUserId = order != null ? order.UserId : null,
                CustomerEmail = user != null ? user.Email : null,
                ReceiverName = order != null ? order.ReceiverName : null,
                ReceiverLastName = order != null ? order.ReceiverLastName : null,
                ReceiverCellNumber = order != null ? order.ReceiverCellNumber : null,
                CreatedAt = r.CreatedAt,
                ConfirmedAt = r.ConfirmedAt,
                HoldExpiresAt = r.HoldExpiresAt,
            }).ToListAsync(ct);
    }

    public async Task AddAuditLogAsync(DeliveryAuditLog log, CancellationToken ct = default)
    {
        await _db.DeliveryAuditLogs.AddAsync(log, ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);

    public async Task CloseSlotsForBlackoutAsync(DeliveryBlackoutDate blackout, CancellationToken ct = default)
    {
        var slots = blackout.IsRecurringYearly
            ? await _db.DeliveryDaySlots
                .Where(s => s.DeliveryDate.Month == blackout.Date.Month && s.DeliveryDate.Day == blackout.Date.Day)
                .ToListAsync(ct)
            : await _db.DeliveryDaySlots
                .Where(s => s.DeliveryDate == blackout.Date)
                .ToListAsync(ct);

        foreach (var slot in slots.Where(s => !s.IsClosed))
            slot.Close();
    }
}
