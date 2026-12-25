using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.ServiceAreas;
using UserApi.Core.Models.DTOs.ServiceAreas;
using UserApi.Core.Models.ServiceAreas;
using UserApi.Data;

namespace UserApi.Services.ServiceAreas;

public class ServiceAreaH3RebuildService : IServiceAreaH3RebuildService
{
    private readonly ApiDbContext _db;
    private readonly IH3IndexService _h3;
    private readonly ServiceAreaOptions _options;
    private readonly ILogger<ServiceAreaH3RebuildService> _logger;

    public ServiceAreaH3RebuildService(
        ApiDbContext db,
        IH3IndexService h3,
        IOptions<ServiceAreaOptions> options,
        ILogger<ServiceAreaH3RebuildService> logger)
    {
        _db = db;
        _h3 = h3;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<ServiceAreaH3StatusDto> RebuildAsync(
        int serviceAreaId,
        string? userId = null,
        string? userEmail = null,
        CancellationToken ct = default)
    {
        var area = await _db.ServiceAreas.FirstOrDefaultAsync(x => x.ServiceAreaId == serviceAreaId && !x.IsDeleted, ct);
        if (area is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        var ownsTransaction = _db.Database.CurrentTransaction is null;
        await using var tx = ownsTransaction ? await _db.Database.BeginTransactionAsync(ct) : null;

        var running = await _db.ServiceAreaH3RebuildLogs.AnyAsync(x =>
            x.ServiceAreaId == serviceAreaId &&
            x.GeometryVersion == area.GeometryVersion &&
            x.Resolution == _options.H3Resolution &&
            x.Status == "Running", ct);

        if (running)
            return await GetStatusAsync(serviceAreaId, ct);

        var log = new ServiceAreaH3RebuildLog
        {
            ServiceAreaId = serviceAreaId,
            GeometryVersion = area.GeometryVersion,
            Resolution = _options.H3Resolution,
            AttemptCount = 1,
            StartedAt = DateTime.UtcNow
        };

        _db.ServiceAreaH3RebuildLogs.Add(log);
        await _db.SaveChangesAsync(ct);

        try
        {
            var previousCellCount = await _db.ServiceAreaH3Cells.CountAsync(x => x.ServiceAreaId == serviceAreaId, ct);
            var cells = _options.H3Enabled
                ? _h3.GetCoveringCells(area.Geometry, _options.H3Resolution)
                : Array.Empty<string>();

            _db.ServiceAreaH3Cells.RemoveRange(_db.ServiceAreaH3Cells.Where(x => x.ServiceAreaId == serviceAreaId));
            foreach (var cell in cells)
            {
                _db.ServiceAreaH3Cells.Add(new ServiceAreaH3Cell
                {
                    ServiceAreaId = serviceAreaId,
                    H3Index = cell,
                    Resolution = _options.H3Resolution,
                    GeometryVersion = area.GeometryVersion,
                    CreatedAt = DateTime.UtcNow
                });
            }

            area.H3IndexedAt = DateTime.UtcNow;
            area.H3IndexedGeometryVersion = area.GeometryVersion;
            log.Status = "Succeeded";
            log.CompletedAt = DateTime.UtcNow;
            log.CellCount = cells.Count;

            _db.ServiceAreaAuditLogs.Add(new ServiceAreaAuditLog
            {
                ServiceAreaId = serviceAreaId,
                Action = "H3Rebuilt",
                UserId = userId,
                UserEmail = userEmail,
                PreviousGeometryVersion = area.GeometryVersion,
                NewGeometryVersion = area.GeometryVersion,
                Status = "Succeeded",
                Message = $"Cells={cells.Count}"
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null)
                await tx.CommitAsync(ct);

            _logger.LogInformation(
                "ServiceAreaH3RebuildSucceeded ServiceAreaId={ServiceAreaId} GeometryVersion={GeometryVersion} CellCount={CellCount}",
                serviceAreaId,
                area.GeometryVersion,
                cells.Count);

            var status = await GetStatusAsync(serviceAreaId, ct);
            status.PreviousCellCount = previousCellCount;
            status.NewCellCount = cells.Count;
            return status;
        }
        catch (Exception ex)
        {
            log.Status = "Failed";
            log.CompletedAt = DateTime.UtcNow;
            log.ErrorMessage = ex.Message;

            _db.ServiceAreaAuditLogs.Add(new ServiceAreaAuditLog
            {
                ServiceAreaId = serviceAreaId,
                Action = "H3RebuildFailed",
                UserId = userId,
                UserEmail = userEmail,
                PreviousGeometryVersion = area.GeometryVersion,
                NewGeometryVersion = area.GeometryVersion,
                Status = "Failed",
                Message = ex.Message
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null)
                await tx.CommitAsync(ct);
            _logger.LogError(ex, "ServiceAreaH3RebuildFailed ServiceAreaId={ServiceAreaId}", serviceAreaId);
            throw new BusinessException(ServiceAreaErrors.H3RebuildFailed, ex.Message);
        }
    }

    public async Task<int> RebuildAllAsync(CancellationToken ct = default)
    {
        var ids = await _db.ServiceAreas
            .Where(x => !x.IsDeleted)
            .OrderBy(x => x.ServiceAreaId)
            .Select(x => x.ServiceAreaId)
            .ToListAsync(ct);

        var count = 0;
        foreach (var batch in ids.Chunk(_options.RebuildBatchSize))
        {
            foreach (var id in batch)
            {
                ct.ThrowIfCancellationRequested();
                await RebuildAsync(id, ct: ct);
                count++;
            }
        }

        return count;
    }

    public async Task<ServiceAreaH3StatusDto> GetStatusAsync(int serviceAreaId, CancellationToken ct = default)
    {
        var area = await _db.ServiceAreas
            .AsNoTracking()
            .Where(x => x.ServiceAreaId == serviceAreaId && !x.IsDeleted)
            .Select(x => new { x.ServiceAreaId, x.GeometryVersion, x.H3IndexedGeometryVersion, x.H3IndexedAt })
            .FirstOrDefaultAsync(ct);

        if (area is null)
            throw new BusinessException(ServiceAreaErrors.NotFound);

        var cellCount = await _db.ServiceAreaH3Cells.CountAsync(x =>
            x.ServiceAreaId == serviceAreaId &&
            x.GeometryVersion == area.GeometryVersion &&
            x.Resolution == _options.H3Resolution, ct);

        return new ServiceAreaH3StatusDto
        {
            ServiceAreaId = area.ServiceAreaId,
            GeometryVersion = area.GeometryVersion,
            IndexedGeometryVersion = area.H3IndexedGeometryVersion,
            IndexedAt = area.H3IndexedAt,
            CellCount = cellCount
        };
    }
}
