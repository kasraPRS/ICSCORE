using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;
using UserApi.Configurations.Options;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models.DTOs.ServiceAreas;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Data;

namespace UserApi.Services.ServiceAreas;

public class ServiceAreaLookupService : IServiceAreaLookupService
{
    private static readonly GeometryFactory GeometryFactory =
        NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory(4326);

    private readonly ApiDbContext _db;
    private readonly IH3IndexService _h3;
    private readonly ServiceAreaOptions _options;
    private readonly ILogger<ServiceAreaLookupService> _logger;

    public ServiceAreaLookupService(
        ApiDbContext db,
        IH3IndexService h3,
        IOptions<ServiceAreaOptions> options,
        ILogger<ServiceAreaLookupService> logger)
    {
        _db = db;
        _h3 = h3;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ServiceAreaLookupResponseDto> LookupAsync(ServiceAreaLookupRequestDto request, CancellationToken ct = default)
    {
        if (request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
            throw new BusinessException(ServiceAreaErrors.InvalidCoordinates);

        var evaluatedAt = request.EvaluationTime ?? DateTime.UtcNow;
        var point = GeometryFactory.CreatePoint(new Coordinate((double)request.Longitude, (double)request.Latitude));
        point.SRID = 4326;

        var candidateAreaIds = new List<int>();
        var h3Cell = _options.H3Enabled
            ? _h3.GetCell(request.Latitude, request.Longitude, _options.H3Resolution)
            : null;

        if (!string.IsNullOrWhiteSpace(h3Cell))
        {
            candidateAreaIds = await _db.ServiceAreaH3Cells
                .AsNoTracking()
                .Where(x => x.H3Index == h3Cell && x.Resolution == _options.H3Resolution)
                .Select(x => x.ServiceAreaId)
                .Distinct()
                .ToListAsync(ct);
        }

        var activeAreaQuery = _db.ServiceAreas
            .Include(x => x.OperatingHours)
            .Include(x => x.ExceptionDates)
            .Where(x => !x.IsDeleted && x.IsActive);

        var usedFallback = candidateAreaIds.Count == 0 && _options.H3FallbackToExactPolygon;
        var spatialMatches = candidateAreaIds.Count > 0
            ? await activeAreaQuery
                .Where(x => candidateAreaIds.Contains(x.ServiceAreaId))
                .Where(x => x.Geometry.Covers(point))
                .ToListAsync(ct)
            : new List<ServiceArea>();

        var activeMatches = OrderActiveMatches(spatialMatches, evaluatedAt);

        if (activeMatches.Count == 0 && _options.H3FallbackToExactPolygon)
        {
            usedFallback = true;
            spatialMatches = await activeAreaQuery
                .Where(x => x.Geometry.Covers(point))
                .ToListAsync(ct);
            activeMatches = OrderActiveMatches(spatialMatches, evaluatedAt);
        }

        if (usedFallback)
        {
            _logger.LogWarning(
                "ServiceAreaLookupH3Fallback H3CandidateAvailable={H3CandidateAvailable} CandidateCount={CandidateCount}",
                !string.IsNullOrWhiteSpace(h3Cell),
                candidateAreaIds.Count);
        }

        var selected = activeMatches.FirstOrDefault();
        if (selected is null)
        {
            var code = spatialMatches.Count == 0
                ? ServiceAreaErrors.OutsideServiceArea.Code
                : ServiceAreaErrors.Closed.Code;

            return new ServiceAreaLookupResponseDto
            {
                IsServiceable = false,
                MeetsMinimumOrder = false,
                IsCurrentlyActive = false,
                FailureCode = code,
                Message = spatialMatches.Count == 0 ? "Location is outside service areas." : "Service area is closed or inactive.",
                EvaluatedAt = evaluatedAt,
                CandidateCount = spatialMatches.Count,
                H3Index = h3Cell,
                H3CandidateCount = candidateAreaIds.Count,
                ResolutionReason = spatialMatches.Count == 0
                    ? "No active polygon covered the point after exact PostGIS Covers validation."
                    : "Matching polygons were not active at the requested local time.",
                AppliedTieBreakers = TieBreakers(),
                Candidates = spatialMatches.Select(x => ToCandidate(x, evaluatedAt)).ToList()
            };
        }

        var meetsMinimum = !request.BasketAmount.HasValue || request.BasketAmount.Value >= selected.MinimumOrderAmount;
        return new ServiceAreaLookupResponseDto
        {
            IsServiceable = meetsMinimum,
            ServiceAreaId = selected.ServiceAreaId,
            ServiceAreaName = selected.Name,
            SelectedPriority = selected.Priority,
            DeliveryFee = selected.DeliveryFee,
            MinimumOrderAmount = selected.MinimumOrderAmount,
            MeetsMinimumOrder = meetsMinimum,
            IsCurrentlyActive = true,
            FailureCode = meetsMinimum ? null : ServiceAreaErrors.MinimumOrderNotMet.Code,
            Message = meetsMinimum ? "Location is serviceable." : "Minimum order amount is not met.",
            EvaluatedAt = evaluatedAt,
            GeometryVersion = selected.GeometryVersion,
            CandidateCount = activeMatches.Count,
            H3Index = h3Cell,
            H3CandidateCount = candidateAreaIds.Count,
            ResolutionReason = "Selected by highest priority, then smallest area, newest geometry version, newest update timestamp, and stable service area id.",
            AppliedTieBreakers = TieBreakers(),
            Candidates = activeMatches.Select(x => ToCandidate(x, evaluatedAt)).ToList()
        };
    }

    private static List<ServiceArea> OrderActiveMatches(IEnumerable<ServiceArea> spatialMatches, DateTime evaluatedAt) =>
        spatialMatches
            .Where(x => IsActiveAt(x, evaluatedAt))
            .OrderByDescending(x => x.Priority)
            .ThenBy(x => x.Geometry.Area)
            .ThenByDescending(x => x.GeometryVersion)
            .ThenByDescending(x => x.UpdatedAt ?? x.CreatedAt)
            .ThenBy(x => x.ServiceAreaId)
            .ToList();

    public async Task<ServiceAreaLookupResponseDto> EnsureServiceableAsync(
        decimal? latitude,
        decimal? longitude,
        decimal orderAmount,
        DateTime? evaluationTime = null,
        CancellationToken ct = default)
    {
        if (!latitude.HasValue || !longitude.HasValue)
            throw new BusinessException(ServiceAreaErrors.InvalidCoordinates, "Order must include delivery coordinates.");

        var result = await LookupAsync(new ServiceAreaLookupRequestDto
        {
            Latitude = latitude.Value,
            Longitude = longitude.Value,
            BasketAmount = orderAmount,
            EvaluationTime = evaluationTime
        }, ct);

        if (!result.IsServiceable)
        {
            var error = result.FailureCode == ServiceAreaErrors.MinimumOrderNotMet.Code
                ? ServiceAreaErrors.MinimumOrderNotMet
                : ServiceAreaErrors.LocationNotServiceable;

            throw new BusinessException(error, result.Message);
        }

        return result;
    }

    private static bool IsActiveAt(ServiceArea area, DateTime utcTime)
    {
        if (!area.IsActive)
            return false;

        if (area.EffectiveFrom.HasValue && utcTime < DateTime.SpecifyKind(area.EffectiveFrom.Value, DateTimeKind.Utc))
            return false;

        if (area.EffectiveTo.HasValue && utcTime > DateTime.SpecifyKind(area.EffectiveTo.Value, DateTimeKind.Utc))
            return false;

        TimeZoneInfo timeZone;
        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(area.TimeZoneId);
        }
        catch
        {
            timeZone = TimeZoneInfo.Utc;
        }

        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utcTime, DateTimeKind.Utc), timeZone);
        var localDay = local.DayOfWeek;
        var localTime = TimeOnly.FromDateTime(local);
        var localDate = DateOnly.FromDateTime(local);

        var exception = area.ExceptionDates.SingleOrDefault(x => x.Date == localDate);
        if (exception is not null)
        {
            if (exception.IsClosed)
                return false;

            if (!exception.StartTime.HasValue || !exception.EndTime.HasValue)
                return true;

            return WindowMatches(
                localDay,
                exception.StartTime.Value,
                exception.EndTime.Value,
                localDay,
                localTime);
        }

        if (area.OperatingHours.Count == 0)
            return true;

        return area.OperatingHours
            .Where(x => !x.IsClosed)
            .Any(x => WindowMatches(x.DayOfWeek, x.StartTime, x.EndTime, localDay, localTime));
    }

    private static bool WindowMatches(
        DayOfWeek windowDay,
        TimeOnly start,
        TimeOnly end,
        DayOfWeek localDay,
        TimeOnly localTime)
    {
        if (start <= end)
            return windowDay == localDay && localTime >= start && localTime <= end;

        var nextDay = (DayOfWeek)(((int)windowDay + 1) % 7);
        return (windowDay == localDay && localTime >= start) ||
               (nextDay == localDay && localTime <= end);
    }

    private static List<string> TieBreakers() => new()
    {
        "PriorityDescending",
        "AreaAscending",
        "GeometryVersionDescending",
        "UpdatedAtDescending",
        "ServiceAreaIdAscending"
    };

    private static ServiceAreaLookupCandidateDto ToCandidate(ServiceArea area, DateTime evaluatedAt) => new()
    {
        ServiceAreaId = area.ServiceAreaId,
        Name = area.Name,
        Priority = area.Priority,
        DeliveryFee = area.DeliveryFee,
        MinimumOrderAmount = area.MinimumOrderAmount,
        GeometryVersion = area.GeometryVersion,
        IsWithinOperatingHours = IsActiveAt(area, evaluatedAt)
    };
}
