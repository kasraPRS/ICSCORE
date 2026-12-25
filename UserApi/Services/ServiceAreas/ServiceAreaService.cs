using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using H3;
using H3.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models.DTOs.ServiceAreas;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Data;
using UserApi.Services.Cache;

namespace UserApi.Services.ServiceAreas;

public class ServiceAreaService : IServiceAreaService
{
    private static readonly Regex HexColor = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);

    private readonly ApiDbContext _db;
    private readonly IServiceAreaGeometryService _geometry;
    private readonly IServiceAreaH3RebuildService _h3Rebuild;
    private readonly ILogger<ServiceAreaService> _logger;
    private readonly CacheInvalidationService? _cacheInvalidation;

    public ServiceAreaService(
        ApiDbContext db,
        IServiceAreaGeometryService geometry,
        IServiceAreaH3RebuildService h3Rebuild,
        ILogger<ServiceAreaService> logger,
        CacheInvalidationService? cacheInvalidation = null)
    {
        _db = db;
        _geometry = geometry;
        _h3Rebuild = h3Rebuild;
        _logger = logger;
        _cacheInvalidation = cacheInvalidation;
    }

    public async Task<IReadOnlyList<ServiceAreaListItemDto>> ListAsync(
        bool includeInactive,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        return await _db.ServiceAreas
            .AsNoTracking()
            .Where(x => !x.IsDeleted && (includeInactive || x.IsActive))
            .OrderByDescending(x => x.Priority)
            .ThenBy(x => x.ServiceAreaId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => ToListItem(x))
            .ToListAsync(ct);
    }

    public async Task<ServiceAreaDetailDto> GetAsync(int id, bool includeGeometry, CancellationToken ct = default)
    {
        var area = await _db.ServiceAreas
            .AsNoTracking()
            .Include(x => x.OperatingHours)
            .FirstOrDefaultAsync(x => x.ServiceAreaId == id && !x.IsDeleted, ct);

        if (area is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        return ToDetail(area, includeGeometry);
    }

    public async Task<ServiceAreaDetailDto> CreateAsync(
        CreateServiceAreaRequestDto request,
        string? userId,
        string? userEmail,
        string? ip,
        string? correlationId,
        CancellationToken ct = default)
    {
        ValidateCommon(request.Name, request.Code, request.Priority, request.DeliveryFee, request.MinimumOrderAmount, request.DisplayColor, request.BorderColor, request.TimeZoneId, request.EffectiveFrom, request.EffectiveTo);
        ValidateOperatingHours(request.OperatingHours);
        var geometry = _geometry.ParseAndValidateGeoJson(request.GeoJson);

        if (await _db.ServiceAreas.AnyAsync(x => x.Code == request.Code.Trim() && !x.IsDeleted, ct))
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Service area code must be unique.");

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var area = new ServiceArea
        {
            Name = request.Name.Trim(),
            Code = request.Code.Trim(),
            Description = request.Description?.Trim(),
            Geometry = geometry,
            IsActive = request.IsActive,
            Priority = request.Priority,
            DeliveryFee = request.DeliveryFee,
            MinimumOrderAmount = request.MinimumOrderAmount,
            Currency = string.IsNullOrWhiteSpace(request.Currency) ? "IRR" : request.Currency.Trim(),
            DisplayColor = request.DisplayColor.Trim(),
            BorderColor = request.BorderColor?.Trim(),
            TimeZoneId = request.TimeZoneId.Trim(),
            EffectiveFrom = request.EffectiveFrom,
            EffectiveTo = request.EffectiveTo,
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = userId,
            GeometryVersion = 1,
            OperatingHours = MapHours(request.OperatingHours)
        };

        _db.ServiceAreas.Add(area);
        await _db.SaveChangesAsync(ct);

        _db.ServiceAreaGeometryHistories.Add(new ServiceAreaGeometryHistory
        {
            ServiceAreaId = area.ServiceAreaId,
            GeometryVersion = area.GeometryVersion,
            GeoJson = _geometry.ToGeoJson(area.Geometry),
            CreatedByUserId = userId,
            CreatedAt = DateTime.UtcNow,
            Reason = "Created"
        });
        AddAudit(area.ServiceAreaId, "Created", userId, userEmail, ip, correlationId, null, JsonSerializer.Serialize(ToAuditShape(area)), null, area.GeometryVersion);
        await _db.SaveChangesAsync(ct);
        await _h3Rebuild.RebuildAsync(area.ServiceAreaId, userId, userEmail, ct);
        await tx.CommitAsync(ct);
        await InvalidateLookupAsync(ct);

        return await GetAsync(area.ServiceAreaId, includeGeometry: true, ct);
    }

    public async Task<ServiceAreaDetailDto> UpdateAsync(
        int id,
        UpdateServiceAreaRequestDto request,
        string? userId,
        string? userEmail,
        string? ip,
        string? correlationId,
        CancellationToken ct = default)
    {
        ValidateCommon(request.Name, "existing", request.Priority, request.DeliveryFee, request.MinimumOrderAmount, request.DisplayColor, request.BorderColor, request.TimeZoneId, request.EffectiveFrom, request.EffectiveTo);
        ValidateOperatingHours(request.OperatingHours);
        var area = await _db.ServiceAreas.Include(x => x.OperatingHours).FirstOrDefaultAsync(x => x.ServiceAreaId == id && !x.IsDeleted, ct);
        if (area is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        if (area.Version != request.Version)
            throw new BusinessException(ServiceAreaErrors.ConcurrencyConflict);

        var before = JsonSerializer.Serialize(ToAuditShape(area));
        area.Name = request.Name.Trim();
        area.Description = request.Description?.Trim();
        area.IsActive = request.IsActive;
        area.Priority = request.Priority;
        area.DeliveryFee = request.DeliveryFee;
        area.MinimumOrderAmount = request.MinimumOrderAmount;
        area.Currency = string.IsNullOrWhiteSpace(request.Currency) ? "IRR" : request.Currency.Trim();
        area.DisplayColor = request.DisplayColor.Trim();
        area.BorderColor = request.BorderColor?.Trim();
        area.TimeZoneId = request.TimeZoneId.Trim();
        area.EffectiveFrom = request.EffectiveFrom;
        area.EffectiveTo = request.EffectiveTo;
        area.UpdatedAt = DateTime.UtcNow;
        area.UpdatedByUserId = userId;

        _db.ServiceAreaOperatingHours.RemoveRange(area.OperatingHours);
        area.OperatingHours = MapHours(request.OperatingHours);
        AddAudit(id, "Updated", userId, userEmail, ip, correlationId, before, JsonSerializer.Serialize(ToAuditShape(area)), area.GeometryVersion, area.GeometryVersion);

        await _db.SaveChangesAsync(ct);
        await InvalidateLookupAsync(ct);
        return await GetAsync(id, includeGeometry: true, ct);
    }

    public async Task<ServiceAreaDetailDto> UpdateGeometryAsync(
        int id,
        UpdateServiceAreaGeometryRequestDto request,
        string? userId,
        string? userEmail,
        string? ip,
        string? correlationId,
        CancellationToken ct = default)
    {
        var area = await _db.ServiceAreas.FirstOrDefaultAsync(x => x.ServiceAreaId == id && !x.IsDeleted, ct);
        if (area is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        if (area.Version != request.Version)
            throw new BusinessException(ServiceAreaErrors.ConcurrencyConflict);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        var geometry = _geometry.ParseAndValidateGeoJson(request.GeoJson);
        var before = _geometry.ToGeoJson(area.Geometry);
        var previousVersion = area.GeometryVersion;
        area.Geometry = geometry;
        area.GeometryVersion++;
        area.H3IndexedAt = null;
        area.H3IndexedGeometryVersion = null;
        area.UpdatedAt = DateTime.UtcNow;
        area.UpdatedByUserId = userId;

        _db.ServiceAreaGeometryHistories.Add(new ServiceAreaGeometryHistory
        {
            ServiceAreaId = area.ServiceAreaId,
            GeometryVersion = area.GeometryVersion,
            GeoJson = _geometry.ToGeoJson(geometry),
            CreatedAt = DateTime.UtcNow,
            CreatedByUserId = userId,
            Reason = request.Reason
        });
        var after = _geometry.ToGeoJson(geometry);
        AddAudit(
            id,
            "GeometryUpdated",
            userId,
            userEmail,
            ip,
            correlationId,
            JsonSerializer.Serialize(new { GeometryVersion = previousVersion, GeometryHash = HashGeoJson(before) }),
            JsonSerializer.Serialize(new { GeometryVersion = area.GeometryVersion, GeometryHash = HashGeoJson(after) }),
            previousVersion,
            area.GeometryVersion);

        await _db.SaveChangesAsync(ct);
        await _h3Rebuild.RebuildAsync(id, userId, userEmail, ct);
        await tx.CommitAsync(ct);
        await InvalidateLookupAsync(ct);
        return await GetAsync(id, includeGeometry: true, ct);
    }

    public async Task SetActiveAsync(
        int id,
        bool isActive,
        string? userId,
        string? userEmail,
        string? ip,
        string? correlationId,
        CancellationToken ct = default)
    {
        var area = await _db.ServiceAreas.FirstOrDefaultAsync(x => x.ServiceAreaId == id && !x.IsDeleted, ct);
        if (area is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        var before = JsonSerializer.Serialize(new { area.IsActive });
        area.IsActive = isActive;
        area.UpdatedAt = DateTime.UtcNow;
        area.UpdatedByUserId = userId;
        AddAudit(id, isActive ? "Activated" : "Deactivated", userId, userEmail, ip, correlationId, before, JsonSerializer.Serialize(new { area.IsActive }), area.GeometryVersion, area.GeometryVersion);
        await _db.SaveChangesAsync(ct);
        await InvalidateLookupAsync(ct);
    }

    public async Task DeleteAsync(int id, string? userId, string? userEmail, string? ip, string? correlationId, CancellationToken ct = default)
    {
        var area = await _db.ServiceAreas.FirstOrDefaultAsync(x => x.ServiceAreaId == id && !x.IsDeleted, ct);
        if (area is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        area.IsDeleted = true;
        area.IsActive = false;
        area.UpdatedAt = DateTime.UtcNow;
        area.UpdatedByUserId = userId;
        _db.ServiceAreaH3Cells.RemoveRange(_db.ServiceAreaH3Cells.Where(x => x.ServiceAreaId == id));
        AddAudit(id, "Deleted", userId, userEmail, ip, correlationId, null, JsonSerializer.Serialize(ToAuditShape(area)), area.GeometryVersion, area.GeometryVersion);
        await _db.SaveChangesAsync(ct);
        await InvalidateLookupAsync(ct);
    }

    public async Task<string> GetGeoJsonAsync(int id, CancellationToken ct = default)
    {
        var geometry = await _db.ServiceAreas
            .AsNoTracking()
            .Where(x => x.ServiceAreaId == id && !x.IsDeleted)
            .Select(x => x.Geometry)
            .FirstOrDefaultAsync(ct);

        if (geometry is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        return _geometry.ToGeoJson(geometry);
    }

    private Task InvalidateLookupAsync(CancellationToken ct) =>
        _cacheInvalidation?.InvalidateServiceAreasAsync(ct) ?? Task.CompletedTask;

    public async Task<string> GetH3GeoJsonAsync(int id, CancellationToken ct = default)
    {
        var area = await _db.ServiceAreas
            .AsNoTracking()
            .Where(x => x.ServiceAreaId == id && !x.IsDeleted)
            .Select(x => new
            {
                x.ServiceAreaId,
                x.Name,
                x.DisplayColor,
                x.BorderColor,
                x.Geometry
            })
            .FirstOrDefaultAsync(ct);

        if (area is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        var cells = await _db.ServiceAreaH3Cells
            .AsNoTracking()
            .Where(x => x.ServiceAreaId == id)
            .OrderBy(x => x.H3Index)
            .Select(x => new { x.H3Index, x.Resolution })
            .ToListAsync(ct);

        var features = new List<object>
        {
            new
            {
                type = "Feature",
                properties = new
                {
                    layer = "service-area",
                    serviceAreaId = area.ServiceAreaId,
                    name = area.Name,
                    displayColor = area.DisplayColor,
                    borderColor = area.BorderColor
                },
                geometry = JsonSerializer.Deserialize<JsonElement>(_geometry.ToGeoJson(area.Geometry))
            }
        };

        var skipped = 0;
        foreach (var cell in cells)
        {
            if (!TryBuildH3CellFeature(area.ServiceAreaId, cell.H3Index, cell.Resolution, out var feature))
            {
                skipped++;
                _logger.LogWarning(
                    "ServiceAreaH3GeoJsonSkippedInvalidCell ServiceAreaId={ServiceAreaId} H3Index={H3Index}",
                    area.ServiceAreaId,
                    cell.H3Index);
                continue;
            }

            features.Add(feature);
        }

        return JsonSerializer.Serialize(new
        {
            type = "FeatureCollection",
            metadata = new
            {
                serviceAreaId = area.ServiceAreaId,
                h3CellCount = cells.Count,
                returnedH3CellCount = cells.Count - skipped,
                skippedH3CellCount = skipped,
                srid = 4326
            },
            features
        });
    }

    public async Task<IReadOnlyList<ServiceAreaGeometryHistoryDto>> GetHistoryAsync(
        int id,
        bool includeGeometry = false,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        if (!await _db.ServiceAreas.AnyAsync(x => x.ServiceAreaId == id && !x.IsDeleted, ct))
            throw new BusinessException(ServiceAreaErrors.NotFound);

        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        return await _db.ServiceAreaGeometryHistories
            .AsNoTracking()
            .Where(x => x.ServiceAreaId == id)
            .OrderByDescending(x => x.GeometryVersion)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ServiceAreaGeometryHistoryDto
            {
                ServiceAreaGeometryHistoryId = x.ServiceAreaGeometryHistoryId,
                GeometryVersion = x.GeometryVersion,
                GeoJson = includeGeometry ? x.GeoJson : null,
                CreatedAt = x.CreatedAt,
                CreatedByUserId = x.CreatedByUserId,
                Reason = x.Reason
            })
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ServiceAreaAuditLogDto>> GetAuditAsync(int id, ServiceAreaAuditQueryDto query, CancellationToken ct = default)
    {
        if (!await _db.ServiceAreas.AnyAsync(x => x.ServiceAreaId == id && !x.IsDeleted, ct))
            throw new BusinessException(ServiceAreaErrors.NotFound);

        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var logs = _db.ServiceAreaAuditLogs
            .AsNoTracking()
            .Where(x => x.ServiceAreaId == id);

        if (!string.IsNullOrWhiteSpace(query.Action))
            logs = logs.Where(x => x.Action == query.Action.Trim());

        if (!string.IsNullOrWhiteSpace(query.Actor))
        {
            var actor = query.Actor.Trim();
            logs = logs.Where(x => x.UserId == actor || x.UserEmail == actor);
        }

        if (query.FromUtc.HasValue)
            logs = logs.Where(x => x.CreatedAt >= query.FromUtc.Value);

        if (query.ToUtc.HasValue)
            logs = logs.Where(x => x.CreatedAt <= query.ToUtc.Value);

        return await logs
            .OrderByDescending(x => x.CreatedAt)
            .ThenByDescending(x => x.ServiceAreaAuditLogId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new ServiceAreaAuditLogDto
            {
                ServiceAreaAuditLogId = x.ServiceAreaAuditLogId,
                ServiceAreaId = x.ServiceAreaId,
                Action = x.Action,
                UserId = x.UserId,
                UserEmail = x.UserEmail,
                CreatedAt = x.CreatedAt,
                IpAddress = x.IpAddress,
                CorrelationId = x.CorrelationId,
                BeforeJson = x.BeforeJson,
                AfterJson = x.AfterJson,
                PreviousGeometryVersion = x.PreviousGeometryVersion,
                NewGeometryVersion = x.NewGeometryVersion,
                Status = x.Status,
                Message = x.Message
            })
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ServiceAreaOverlapDto>> GetOverlapsAsync(
        int id,
        bool includeGeometry = false,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var baseArea = await _db.ServiceAreas
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ServiceAreaId == id && !x.IsDeleted, ct);

        if (baseArea is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        var candidates = await _db.ServiceAreas
            .AsNoTracking()
            .Where(x => x.ServiceAreaId != id && !x.IsDeleted)
            .Where(x => x.Geometry.Intersects(baseArea.Geometry))
            .OrderByDescending(x => x.Priority)
            .ThenBy(x => x.ServiceAreaId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var result = new List<ServiceAreaOverlapDto>();
        foreach (var candidate in candidates)
        {
            ct.ThrowIfCancellationRequested();

            var intersection = baseArea.Geometry.Intersection(candidate.Geometry);
            if (intersection.IsEmpty || intersection.Area <= 0)
                continue;

            var winningId = PickWinner(baseArea, candidate);
            result.Add(new ServiceAreaOverlapDto
            {
                BaseServiceAreaId = baseArea.ServiceAreaId,
                OverlappingServiceAreaId = candidate.ServiceAreaId,
                OverlappingServiceAreaName = candidate.Name,
                BasePriority = baseArea.Priority,
                OverlappingPriority = candidate.Priority,
                BaseIsActive = baseArea.IsActive,
                OverlappingIsActive = candidate.IsActive,
                IntersectionArea = intersection.Area,
                OverlapPercentageOfBase = baseArea.Geometry.Area <= 0 ? 0 : Math.Round(intersection.Area / baseArea.Geometry.Area * 100, 6),
                OverlapPercentageOfOther = candidate.Geometry.Area <= 0 ? 0 : Math.Round(intersection.Area / candidate.Geometry.Area * 100, 6),
                WinningServiceAreaId = winningId,
                ResolutionReason = BuildResolutionReason(baseArea, candidate, winningId),
                IntersectionGeoJson = includeGeometry ? ToPolygonalGeoJson(intersection, _geometry) : null
            });
        }

        return result;
    }

    public ValidateServiceAreaGeometryResponseDto ValidateGeometry(ValidateServiceAreaGeometryRequestDto request)
    {
        var geometry = _geometry.ParseAndValidateGeoJson(request.GeoJson);
        return new ValidateServiceAreaGeometryResponseDto
        {
            IsValid = true,
            GeometryType = geometry.GeometryType,
            Srid = geometry.SRID,
            VertexCount = _geometry.CountPoints(geometry),
            Area = geometry.Area
        };
    }

    private void AddAudit(int? id, string action, string? userId, string? userEmail, string? ip, string? correlationId, string? before, string? after, int? previousVersion, int? newVersion)
    {
        _db.ServiceAreaAuditLogs.Add(new ServiceAreaAuditLog
        {
            ServiceAreaId = id,
            Action = action,
            UserId = userId,
            UserEmail = userEmail,
            IpAddress = ip,
            CorrelationId = correlationId,
            BeforeJson = before,
            AfterJson = after,
            PreviousGeometryVersion = previousVersion,
            NewGeometryVersion = newVersion,
            CreatedAt = DateTime.UtcNow
        });
    }

    private static void ValidateCommon(
        string name,
        string code,
        int priority,
        decimal deliveryFee,
        decimal minimumOrderAmount,
        string displayColor,
        string? borderColor,
        string timeZoneId,
        DateTime? effectiveFrom,
        DateTime? effectiveTo)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Name is required.");

        if (string.IsNullOrWhiteSpace(code))
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Code is required.");

        if (priority < 0)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Priority must be non-negative.");

        if (deliveryFee < 0 || minimumOrderAmount < 0)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Amounts must be non-negative.");

        if (!HexColor.IsMatch(displayColor))
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "DisplayColor must be a #RRGGBB hex color.");

        if (!string.IsNullOrWhiteSpace(borderColor) && !HexColor.IsMatch(borderColor))
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "BorderColor must be a #RRGGBB hex color.");

        if (effectiveFrom.HasValue && effectiveTo.HasValue && effectiveFrom.Value >= effectiveTo.Value)
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "EffectiveFrom must be before EffectiveTo.");

        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException ex)
        {
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, ex.Message);
        }
        catch (InvalidTimeZoneException ex)
        {
            throw new BusinessException(ServiceAreaErrors.InvalidPolygon, ex.Message);
        }
    }

    private static void ValidateOperatingHours(IEnumerable<ServiceAreaOperatingHourDto> hours)
    {
        foreach (var group in hours.GroupBy(x => x.DayOfWeek))
        {
            var openWindows = group
                .Where(x => !x.IsClosed)
                .OrderBy(x => x.StartTime)
                .ThenBy(x => x.EndTime)
                .ToList();

            if (group.Any(x => x.IsClosed) && openWindows.Count > 0)
                throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Closed days cannot include active operating windows.");

            for (var i = 0; i < openWindows.Count; i++)
            {
                var window = openWindows[i];
                if (window.StartTime == window.EndTime)
                    throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Operating hour start and end times cannot be equal.");

                if (i > 0 && window.StartTime < openWindows[i - 1].EndTime)
                    throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Operating hours cannot overlap within the same day.");
            }
        }
    }

    private static List<ServiceAreaOperatingHour> MapHours(IEnumerable<ServiceAreaOperatingHourDto> hours)
    {
        return hours.Select(x => new ServiceAreaOperatingHour
        {
            DayOfWeek = x.DayOfWeek,
            StartTime = x.StartTime,
            EndTime = x.EndTime,
            IsClosed = x.IsClosed,
            SortOrder = x.SortOrder
        }).ToList();
    }

    private static ServiceAreaListItemDto ToListItem(ServiceArea x) => new()
    {
        ServiceAreaId = x.ServiceAreaId,
        Name = x.Name,
        Code = x.Code,
        IsActive = x.IsActive,
        Priority = x.Priority,
        DeliveryFee = x.DeliveryFee,
        MinimumOrderAmount = x.MinimumOrderAmount,
        DisplayColor = x.DisplayColor,
        GeometryVersion = x.GeometryVersion,
        CreatedAt = x.CreatedAt,
        UpdatedAt = x.UpdatedAt
    };

    private ServiceAreaDetailDto ToDetail(ServiceArea x, bool includeGeometry)
    {
        var item = new ServiceAreaDetailDto
        {
            ServiceAreaId = x.ServiceAreaId,
            Name = x.Name,
            Code = x.Code,
            IsActive = x.IsActive,
            Priority = x.Priority,
            DeliveryFee = x.DeliveryFee,
            MinimumOrderAmount = x.MinimumOrderAmount,
            DisplayColor = x.DisplayColor,
            GeometryVersion = x.GeometryVersion,
            CreatedAt = x.CreatedAt,
            UpdatedAt = x.UpdatedAt,
            Description = x.Description,
            Currency = x.Currency,
            BorderColor = x.BorderColor,
            TimeZoneId = x.TimeZoneId,
            EffectiveFrom = x.EffectiveFrom,
            EffectiveTo = x.EffectiveTo,
            Version = x.Version,
            GeoJson = includeGeometry ? _geometry.ToGeoJson(x.Geometry) : null,
            OperatingHours = x.OperatingHours
                .OrderBy(h => h.DayOfWeek)
                .ThenBy(h => h.SortOrder)
                .Select(h => new ServiceAreaOperatingHourDto
                {
                    DayOfWeek = h.DayOfWeek,
                    StartTime = h.StartTime,
                    EndTime = h.EndTime,
                    IsClosed = h.IsClosed,
                    SortOrder = h.SortOrder
                })
                .ToList()
        };

        return item;
    }

    private static object ToAuditShape(ServiceArea area) => new
    {
        area.ServiceAreaId,
        area.Name,
        area.Code,
        area.IsActive,
        area.Priority,
        area.DeliveryFee,
        area.MinimumOrderAmount,
        area.GeometryVersion
    };

    private static string HashGeoJson(string geoJson) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(geoJson)));

    private static int PickWinner(ServiceArea baseArea, ServiceArea candidate)
    {
        if (baseArea.Priority != candidate.Priority)
            return baseArea.Priority > candidate.Priority ? baseArea.ServiceAreaId : candidate.ServiceAreaId;

        if (Math.Abs(baseArea.Geometry.Area - candidate.Geometry.Area) > double.Epsilon)
            return baseArea.Geometry.Area < candidate.Geometry.Area ? baseArea.ServiceAreaId : candidate.ServiceAreaId;

        if (baseArea.GeometryVersion != candidate.GeometryVersion)
            return baseArea.GeometryVersion > candidate.GeometryVersion ? baseArea.ServiceAreaId : candidate.ServiceAreaId;

        var baseUpdated = baseArea.UpdatedAt ?? baseArea.CreatedAt;
        var otherUpdated = candidate.UpdatedAt ?? candidate.CreatedAt;
        if (baseUpdated != otherUpdated)
            return baseUpdated > otherUpdated ? baseArea.ServiceAreaId : candidate.ServiceAreaId;

        return baseArea.ServiceAreaId < candidate.ServiceAreaId ? baseArea.ServiceAreaId : candidate.ServiceAreaId;
    }

    private static string BuildResolutionReason(ServiceArea baseArea, ServiceArea candidate, int winningId)
    {
        var winner = winningId == baseArea.ServiceAreaId ? "base" : "overlapping";
        if (baseArea.Priority != candidate.Priority)
            return $"{winner} area wins by higher priority.";

        if (Math.Abs(baseArea.Geometry.Area - candidate.Geometry.Area) > double.Epsilon)
            return $"{winner} area wins by smaller area.";

        if (baseArea.GeometryVersion != candidate.GeometryVersion)
            return $"{winner} area wins by newer geometry version.";

        var baseUpdated = baseArea.UpdatedAt ?? baseArea.CreatedAt;
        var otherUpdated = candidate.UpdatedAt ?? candidate.CreatedAt;
        if (baseUpdated != otherUpdated)
            return $"{winner} area wins by newer update timestamp.";

        return $"{winner} area wins by stable service area id tie-break.";
    }

    private static string ToPolygonalGeoJson(Geometry geometry, IServiceAreaGeometryService geometryService)
    {
        if (geometry is Polygon or MultiPolygon)
            return geometryService.ToGeoJson(geometry);

        if (geometry is GeometryCollection collection)
        {
            var polygons = Enumerable.Range(0, collection.NumGeometries)
                .Select(collection.GetGeometryN)
                .OfType<Polygon>()
                .ToArray();

            if (polygons.Length > 0)
            {
                var factory = polygons[0].Factory;
                var multi = factory.CreateMultiPolygon(polygons);
                multi.SRID = geometry.SRID;
                return geometryService.ToGeoJson(multi);
            }
        }

        throw new BusinessException(ServiceAreaErrors.InvalidPolygon, "Intersection did not produce polygonal geometry.");
    }

    private static bool TryBuildH3CellFeature(int serviceAreaId, string h3IndexDecimal, int resolution, out object feature)
    {
        feature = null!;

        if (!ulong.TryParse(h3IndexDecimal, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var h3Value))
            return false;

        var h3Index = (H3Index)h3Value;
        if (!h3Index.IsValidCell)
            return false;

        var boundary = h3Index.GetCellBoundary(NetTopologySuite.NtsGeometryServices.Instance.CreateGeometryFactory(4326));
        var ring = boundary.ExteriorRing.Coordinates
            .Select(c => new[] { c.X, c.Y })
            .ToList();

        if (ring.Count == 0)
            return false;

        var first = ring[0];
        var last = ring[^1];
        if (first[0] != last[0] || first[1] != last[1])
            ring.Add(new[] { first[0], first[1] });

        feature = new
        {
            type = "Feature",
            properties = new
            {
                layer = "h3-cell",
                serviceAreaId,
                h3IndexDecimal,
                h3IndexHex = h3Value.ToString("x", System.Globalization.CultureInfo.InvariantCulture),
                resolution
            },
            geometry = new
            {
                type = "Polygon",
                coordinates = new[] { ring }
            }
        };

        return true;
    }
}
