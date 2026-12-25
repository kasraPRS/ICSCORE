using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using System.Runtime.InteropServices;
using UserApi.Configurations.Options;
using UserApi.Data;
using UserApi.Services.Icsco;

namespace UserApi.Controllers;

[ApiController]
[Authorize(Roles = "Admin")]
[Route("api/integrations/icsco/modules")]
// ICSCO never calls an installation endpoint. Reconciliation is initiated locally by ICSCORE's scheduler.
public sealed class IcscoModulesController : ControllerBase
{
    [HttpGet("status")]
    public async Task<ActionResult> GetStatus([FromServices] IOptions<IcscoModuleOptions> options,
        [FromServices] ApiDbContext db, [FromServices] IVerifiedModuleRuntimeBroker broker, CancellationToken cancellationToken)
    {
        var runtime = new
        {
            supported = OperatingSystem.IsLinux(),
            brokerSocketReady = OperatingSystem.IsLinux() && System.IO.File.Exists(options.Value.RuntimeBrokerSocketPath),
            artifactRootReady = Directory.Exists(options.Value.ArtifactRoot),
            platform = RuntimeInformation.OSDescription
        };
        try
        {
            var activeInstallations = await db.InstalledModules.Where(x => x.Status == "active" && x.ActiveInstallationAuthorizationId != null)
                .Select(x => new { x.Id, AuthorizationId = x.ActiveInstallationAuthorizationId!.Value }).ToArrayAsync(cancellationToken);
            foreach (var active in activeInstallations)
            {
                try { await broker.HealthCheckAsync(active.AuthorizationId, cancellationToken); }
                catch { continue; }
                var module = await db.InstalledModules.SingleAsync(x => x.Id == active.Id, cancellationToken);
                module.LastHealthReportedAt = DateTimeOffset.UtcNow;
            }
            if (db.ChangeTracker.HasChanges()) await db.SaveChangesAsync(cancellationToken);
            var modules = await db.InstalledModules.AsNoTracking().OrderBy(value => value.ModuleKey).Select(value => new
            { value.ModuleKey, value.ActiveVersion, value.Status, value.InstalledAt, value.LastHealthReportedAt }).ToArrayAsync(cancellationToken);
            var requests = await db.ModuleInstallationRequests.AsNoTracking().OrderByDescending(value => value.UpdatedAt).Take(25).Select(value => new
            { value.ModuleId, value.Version, value.State, value.FailureCode, value.FailureDetail, value.UpdatedAt }).ToArrayAsync(cancellationToken);
            return Ok(new { installationMode = "desired-state-reconciler", remoteInstallation = false, enabled = options.Value.Enabled,
                storageReady = true, runtime, modules, requests });
        }
        catch (PostgresException error) when (error.SqlState == PostgresErrorCodes.UndefinedTable)
        {
            return Ok(new { installationMode = "desired-state-reconciler", remoteInstallation = false, enabled = options.Value.Enabled,
                storageReady = false, runtime, modules = Array.Empty<object>(), requests = Array.Empty<object>() });
        }
    }

    [HttpPost("reconcile")]
    public async Task<IActionResult> ReconcileAsync([FromServices] IcscoDesiredStateReconcileJob job,
        [FromServices] IOptions<IcscoModuleOptions> options, CancellationToken cancellationToken)
    {
        if (!options.Value.Enabled)
            return Conflict(new { code = "icsco_modules.disabled", detail = "ICSCO module consumption is disabled locally." });
        await job.ExecuteAsync(cancellationToken);
        return Accepted(new { status = "reconciled" });
    }
}
