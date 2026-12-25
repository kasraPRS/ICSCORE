using Microsoft.EntityFrameworkCore;
using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Domain.Delivery.Enums;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;

namespace UserApi.Data.Repositories;

public class DeliveryScheduleRepository : IDeliveryScheduleRepository
{
    private readonly ApiDbContext _db;

    public DeliveryScheduleRepository(ApiDbContext db)
    {
        _db = db;
    }

    public async Task<DeliveryPlanningPolicy> GetActivePolicyAsync(CancellationToken ct = default)
    {
        var policy = await _db.DeliveryPlanningPolicies
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.DeliveryPlanningPolicyId)
            .FirstOrDefaultAsync(ct);

        return policy ?? DeliveryPlanningPolicy.CreateDefault();
    }

    public async Task<IReadOnlyList<DeliveryTimeWindow>> GetActiveTimeWindowsAsync(CancellationToken ct = default)
    {
        return await _db.DeliveryTimeWindows
            .AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);
    }

    public async Task EnsureSlotsForRangeAsync(DateOnly from, DateOnly to, CancellationToken ct = default)
    {
        var windows = await _db.DeliveryTimeWindows
            .Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);

        if (windows.Count == 0)
        {
            return;
        }

        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (await IsBlackoutDateAsync(date, ct))
                continue;

            foreach (var window in windows)
            {
                var exists = await _db.DeliveryDaySlots.AnyAsync(
                    x => x.DeliveryDate == date
                         && x.StartTime == window.StartTime
                         && x.EndTime == window.EndTime,
                    ct);

                if (!exists)
                {
                    await _db.DeliveryDaySlots.AddAsync(
                        DeliveryDaySlot.CreateFromWindow(date, window),
                        ct);
                }
            }
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<DeliveryDaySlot>> GetDaySlotsAsync(DateOnly date, CancellationToken ct = default)
    {
        if (await IsBlackoutDateAsync(date, ct))
            return Array.Empty<DeliveryDaySlot>();

        return await _db.DeliveryDaySlots
            .AsNoTracking()
            .Where(x => x.DeliveryDate == date && !x.IsClosed)
            .OrderBy(x => x.StartTime)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<(DateOnly Date, int AvailableCount)>> GetDatesWithAvailabilityAsync(
        DateOnly from,
        DateOnly to,
        CancellationToken ct = default)
    {
        var blackouts = await _db.DeliveryBlackoutDates.AsNoTracking().ToListAsync(ct);

        var rows = await _db.DeliveryDaySlots
            .AsNoTracking()
            .Where(x => x.DeliveryDate >= from
                        && x.DeliveryDate <= to
                        && !x.IsClosed
                        && x.ReservedCount < x.MaxCapacity)
            .GroupBy(x => x.DeliveryDate)
            .Select(g => new { Date = g.Key, AvailableCount = g.Count() })
            .OrderBy(x => x.Date)
            .ToListAsync(ct);

        return rows
            .Where(x => !blackouts.Any(b => b.Matches(x.Date)))
            .Select(x => (x.Date, x.AvailableCount))
            .ToList();
    }

    public async Task<DeliveryDaySlot?> FindDaySlotAsync(
        DateOnly date,
        TimeOnly startTime,
        CancellationToken ct = default)
    {
        return await _db.DeliveryDaySlots
            .FirstOrDefaultAsync(x => x.DeliveryDate == date && x.StartTime == startTime, ct);
    }

    public async Task<DeliveryDaySlot> GetOrCreateSlotForTimeAsync(
        DateOnly date,
        TimeOnly time,
        CancellationToken ct = default)
    {
        if (await IsBlackoutDateAsync(date, ct))
            throw new BusinessException(DeliveryErrors.BlackoutDate);

        var windows = await _db.DeliveryTimeWindows
            .Where(x => x.IsActive)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);

        var matchedWindow = windows.FirstOrDefault(x => time >= x.StartTime && time < x.EndTime);

        if (matchedWindow is not null)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                INSERT INTO "DeliveryDaySlots" (
                    "DeliveryDate",
                    "StartTime",
                    "EndTime",
                    "DeliveryTimeWindowId",
                    "MaxCapacity",
                    "ReservedCount",
                    "IsClosed",
                    "CreatedAt")
                VALUES (
                    {date},
                    {matchedWindow.StartTime},
                    {matchedWindow.EndTime},
                    {matchedWindow.DeliveryTimeWindowId},
                    {matchedWindow.DefaultMaxCapacity},
                    0,
                    FALSE,
                    CURRENT_TIMESTAMP)
                ON CONFLICT ("DeliveryDate", "StartTime", "EndTime")
                DO NOTHING;
                """,
                ct);

            return await _db.DeliveryDaySlots.SingleAsync(
                x => x.DeliveryDate == date
                     && x.StartTime == matchedWindow.StartTime
                     && x.EndTime == matchedWindow.EndTime,
                ct);
        }

        var customExisting = await FindDaySlotAsync(date, time, ct);
        if (customExisting is not null)
        {
            return customExisting;
        }

        var endTime = time.AddHours(2);
        if (endTime <= time)
        {
            endTime = new TimeOnly(23, 59);
        }

        var defaultCapacity = windows.FirstOrDefault()?.DefaultMaxCapacity ?? 10;
        await _db.Database.ExecuteSqlInterpolatedAsync(
            $"""
            INSERT INTO "DeliveryDaySlots" (
                "DeliveryDate",
                "StartTime",
                "EndTime",
                "DeliveryTimeWindowId",
                "MaxCapacity",
                "ReservedCount",
                "IsClosed",
                "CreatedAt")
            VALUES (
                {date},
                {time},
                {endTime},
                NULL,
                {defaultCapacity},
                0,
                FALSE,
                CURRENT_TIMESTAMP)
            ON CONFLICT ("DeliveryDate", "StartTime", "EndTime")
            DO NOTHING;
            """,
            ct);

        return await _db.DeliveryDaySlots.SingleAsync(
            x => x.DeliveryDate == date
                 && x.StartTime == time
                 && x.EndTime == endTime,
            ct);
    }

    public async Task<IReadOnlyList<DeliveryDaySlot>> LockDaySlotsAsync(
        IReadOnlyCollection<int> deliveryDaySlotIds,
        CancellationToken ct = default)
    {
        var orderedIds = deliveryDaySlotIds
            .Distinct()
            .OrderBy(x => x)
            .ToArray();

        if (orderedIds.Length == 0)
            return Array.Empty<DeliveryDaySlot>();

        var locked = await _db.DeliveryDaySlots
            .FromSqlInterpolated($"""
                SELECT *
                FROM "DeliveryDaySlots"
                WHERE "DeliveryDaySlotId" = ANY ({orderedIds})
                ORDER BY "DeliveryDaySlotId"
                FOR UPDATE
                """)
            .ToListAsync(ct);

        foreach (var slot in locked)
            await _db.Entry(slot).ReloadAsync(ct);

        return locked;
    }

    public async Task CleanupInvalidDeliverySlotsAsync(CancellationToken ct = default)
    {
        var invalidCutoff = new DateOnly(2000, 1, 1);

        var invalidSlots = await _db.DeliveryDaySlots
            .Where(x => x.DeliveryDate < invalidCutoff)
            .ToListAsync(ct);

        if (invalidSlots.Count == 0)
        {
            return;
        }

        _db.DeliveryDaySlots.RemoveRange(invalidSlots);
        await _db.SaveChangesAsync(ct);
    }

    public async Task ReleaseExpiredReservationsAsync(CancellationToken ct = default)
    {
        await _db.Database.ExecuteSqlRawAsync(
            """
            WITH expired AS (
                SELECT
                    r."DeliverySlotReservationId",
                    r."DeliveryDaySlotId"
                FROM "DeliverySlotReservations" AS r
                WHERE r."Status" = 1
                  AND r."HoldExpiresAt" IS NOT NULL
                  AND r."HoldExpiresAt" <= CURRENT_TIMESTAMP
                ORDER BY r."DeliverySlotReservationId"
                FOR UPDATE SKIP LOCKED
            ),
            released AS (
                UPDATE "DeliverySlotReservations" AS r
                SET "Status" = 4,
                    "ReleasedAt" = CURRENT_TIMESTAMP
                FROM expired AS e
                WHERE r."DeliverySlotReservationId" = e."DeliverySlotReservationId"
                  AND r."Status" = 1
                RETURNING r."DeliveryDaySlotId"
            ),
            released_counts AS (
                SELECT "DeliveryDaySlotId", COUNT(*)::integer AS "ReleasedCount"
                FROM released
                GROUP BY "DeliveryDaySlotId"
            )
            UPDATE "DeliveryDaySlots" AS s
            SET "ReservedCount" = s."ReservedCount" - c."ReleasedCount"
            FROM released_counts AS c
            WHERE s."DeliveryDaySlotId" = c."DeliveryDaySlotId";
            """,
            ct);
    }

    public async Task AddScheduleAsync(OrderDeliverySchedule schedule, CancellationToken ct = default)
    {
        await _db.OrderDeliverySchedules.AddAsync(schedule, ct);
        await _db.SaveChangesAsync(ct);
    }

    public async Task<OrderDeliverySchedule?> GetScheduleByOrderIdAsync(
        int customerOrderId,
        CancellationToken ct = default)
    {
        return await _db.OrderDeliverySchedules
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.CustomerOrderId == customerOrderId, ct);
    }

    public Task SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);

    public async Task<bool> IsBlackoutDateAsync(DateOnly date, CancellationToken ct = default)
    {
        var blackouts = await _db.DeliveryBlackoutDates.AsNoTracking().ToListAsync(ct);
        return blackouts.Any(x => x.Matches(date));
    }
}
