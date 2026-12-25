using Microsoft.EntityFrameworkCore;
using NetTopologySuite;
using NetTopologySuite.Geometries;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs.Fleet;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Data;

namespace UserApi.Services.Fleet;

internal sealed class DispatchEligibility(ApiDbContext db)
{
    internal static readonly GeometryFactory Factory = NtsGeometryServices.Instance.CreateGeometryFactory(4326);
    private const long DispatchLock = 631260001;

    internal static Task LockAsync(ApiDbContext db, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({DispatchLock})", ct);

    internal IQueryable<CustomerOrder> PaidOrders(IQueryable<CustomerOrder>? source = null) =>
        (source ?? db.CustomerOrders).AsNoTracking().Where(x => x.PaymentStatus == "Paid" &&
            (x.Status == CustomerOrderStatus.Submitted || x.Status == CustomerOrderStatus.SentToFulfillment ||
             x.Status == CustomerOrderStatus.Processing || x.Status == CustomerOrderStatus.Delivering));

    internal IQueryable<CustomerOrder> AvailableOrders(Guid id, IQueryable<CustomerOrder>? source = null) =>
        PaidOrders(source).Where(x => x.Latitude.HasValue && x.Longitude.HasValue &&
            !db.FleetMissionStops.Any(stop => stop.OrderId == x.CustomerOrderId &&
                (stop.CompletedAt.HasValue || stop.IsCurrent && stop.MissionId != id)));

    internal IQueryable<CustomerOrder> ScheduledOrders(Guid id, int? driverId, DateTimeOffset? start, DateTimeOffset? end) =>
        AvailableOrders(id, SpatialOrders(driverId, start, end))
            .Where(order => order.DeliverySchedule != null && order.DeliverySchedule.Items.Any());

    internal static bool ValidPoint(double lat, double lng) => lat is >= -90 and <= 90 && lng is >= -180 and <= 180;

    internal static IOrderedEnumerable<FleetCandidate> Route(IEnumerable<FleetCandidate> candidates) =>
        candidates.OrderBy(x => x.WindowStart).ThenBy(x => x.OrderId);

    internal IQueryable<CustomerOrder> SpatialOrders(int? driverId, DateTimeOffset? start, DateTimeOffset? end)
    {
        return db.CustomerOrders.FromSqlInterpolated($"""
            SELECT orders.* FROM "CustomerOrders" AS orders
            WHERE EXISTS (
                SELECT 1 FROM "DriverServiceAreas" AS assignment
                JOIN "ServiceAreas" AS area ON area."ServiceAreaId" = assignment."ServiceAreaId"
                WHERE assignment."DriverId" = {driverId}
                  AND area."IsActive" AND NOT area."IsDeleted"
                  AND (area."EffectiveFrom" IS NULL OR area."EffectiveFrom" <= {start})
                  AND (area."EffectiveTo" IS NULL OR area."EffectiveTo" >= {end})
                  AND ST_Covers(area."Geometry", ST_SetSRID(ST_MakePoint(
                      orders."Longitude"::double precision, orders."Latitude"::double precision), 4326))
            )
            """);
    }

    internal Task<List<ServiceArea>> AssignedAreasAsync(int? driverId, DateTimeOffset? start, DateTimeOffset? end, CancellationToken ct) =>
        db.DriverServiceAreas.AsNoTracking().Where(x => x.DriverId == driverId &&
            x.ServiceArea.IsActive && !x.ServiceArea.IsDeleted &&
            (x.ServiceArea.EffectiveFrom == null || x.ServiceArea.EffectiveFrom <= start!.Value.UtcDateTime) &&
            (x.ServiceArea.EffectiveTo == null || x.ServiceArea.EffectiveTo >= end!.Value.UtcDateTime))
            .Select(x => x.ServiceArea).OrderByDescending(x => x.Priority).ThenBy(x => x.ServiceAreaId)
            .ToListAsync(ct);

    internal static FleetCandidate? LocateOrder(CustomerOrder order, List<ServiceArea> areas, DateTimeOffset? start, DateTimeOffset? end, DateTimeOffset now)
    {
        var candidate = Locate(order.CustomerOrderId, order.Latitude, order.Longitude, order.ServiceAreaId, areas);
        if (candidate is null) return null;
        var zone = TimeZoneInfo.FindSystemTimeZoneById(areas.Single(x => x.ServiceAreaId == candidate.ServiceAreaId).TimeZoneId);
        DateTimeOffset Utc(DateOnly date, TimeOnly time) {
            var local = date.ToDateTime(time, DateTimeKind.Unspecified);
            return new DateTimeOffset(local, zone.GetUtcOffset(local)).ToUniversalTime();
        }
        var window = order.DeliverySchedule?.Items
            .Select(x => new { Start = Utc(x.DeliveryDate, x.StartTime), End = Utc(x.DeliveryDate, x.EndTime) })
            .Where(x => x.Start >= start && x.End <= end && x.End > now && x.End > x.Start)
            .OrderBy(x => x.Start).ThenBy(x => x.End).FirstOrDefault();
        return window is null ? null : candidate with { WindowStart = window.Start, WindowEnd = window.End };
    }

    private static FleetCandidate? Locate(int orderId, decimal? lat, decimal? lng, int? preferred, List<ServiceArea> areas)
    {
        if (!lat.HasValue || !lng.HasValue || !ValidPoint((double)lat.Value, (double)lng.Value)) return null;
        var point = Factory.CreatePoint(new Coordinate((double)lng.Value, (double)lat.Value));
        var area = areas.FirstOrDefault(x => x.ServiceAreaId == preferred && x.Geometry.Covers(point)) ??
            areas.FirstOrDefault(x => x.Geometry.Covers(point));
        return area is null ? null : new FleetCandidate(orderId, area.ServiceAreaId, area.Name, point.Y, point.X);
    }

    internal static FleetAreaSnapshot EncodeArea(ServiceArea area)
    {
        var polygons = Enumerable.Range(0, area.Geometry.NumGeometries).Select(i => (Polygon)area.Geometry.GetGeometryN(i));
        return new FleetAreaSnapshot(area.ServiceAreaId, area.Name, polygons.Select(p =>
            Enumerable.Range(-1, p.NumInteriorRings + 1)
                .Select(i => i < 0 ? p.ExteriorRing : p.GetInteriorRingN(i))
                .Select(ring => ring.Coordinates.Select(c => new[] { c.X, c.Y }).ToArray()).ToArray()).ToArray());
    }
}
