using Microsoft.EntityFrameworkCore;
using UserApi.Data;

namespace UserApi.Services.Icsco;

public sealed class IcscoModuleRecoveryJob(ApiDbContext db, IVerifiedModuleRuntimeBroker broker,
    ILogger<IcscoModuleRecoveryJob> logger)
{
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        var incomplete = await db.ModuleInstallationRequests.Where(x => x.State == "RuntimePrepared" || x.State == "RuntimeStarted" || x.State == "HealthVerified")
            .ToArrayAsync(cancellationToken);
        foreach (var request in incomplete)
        {
            var authorization = await db.VerifiedModuleInstallationAuthorizations.SingleOrDefaultAsync(x => x.InstallationRequestId == request.Id, cancellationToken);
            if (authorization is not null) { try { await broker.RemoveAsync(authorization.Id, cancellationToken); } catch (Exception ex) { logger.LogWarning(ex, "Could not remove incomplete module runtime {RequestId}", request.RequestId); } }
            request.State = "Failed"; request.FailureCode = "recovery.incomplete_activation"; request.FailureDetail = "Activation was interrupted and was not promoted."; request.UpdatedAt = DateTimeOffset.UtcNow;
        }
        if (incomplete.Length > 0) await db.SaveChangesAsync(cancellationToken);

        // An authorization is runnable only while it is the active authorization
        // of its module. Retire historical versions left by an interrupted upgrade.
        var superseded = await db.VerifiedModuleInstallationAuthorizations
            .Where(x => !x.Revoked && !db.InstalledModules.Any(module => module.ActiveInstallationAuthorizationId == x.Id))
            .ToArrayAsync(cancellationToken);
        foreach (var authorization in superseded)
        {
            authorization.Revoked = true;
            try { await broker.StopAsync(authorization.Id, cancellationToken); await broker.RemoveAsync(authorization.Id, cancellationToken); }
            catch (Exception ex) { logger.LogWarning(ex, "Could not retire superseded module runtime {InstallationId}", authorization.Id); }
        }
        if (superseded.Length > 0) await db.SaveChangesAsync(cancellationToken);
    }
}
