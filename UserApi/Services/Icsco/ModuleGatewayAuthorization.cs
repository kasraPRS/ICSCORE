using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;

namespace UserApi.Services.Icsco;

public sealed record ModuleGatewayIdentity(long InstallationId, string ModuleId, string Version, string InstanceId);

public interface IModuleGatewayAuthorizer
{
    Task<ModuleGatewayIdentity> AuthenticateAndRequireAsync(long installationId, string credential, string instanceId,
        string capability, CancellationToken cancellationToken);
}

// Gateway authorization is deliberately independent of user/admin JWTs. It accepts only a short machine
// credential issued by the privileged broker for one verified installation and checks capability state locally.
public sealed class ModuleGatewayAuthorizer(ApiDbContext db) : IModuleGatewayAuthorizer
{
    public async Task<ModuleGatewayIdentity> AuthenticateAndRequireAsync(long installationId, string credential,
        string instanceId, string capability, CancellationToken cancellationToken)
    {
        if (installationId <= 0 || credential.Length is < 32 or > 256 || string.IsNullOrWhiteSpace(instanceId))
            throw new UnauthorizedAccessException("Module machine identity is malformed.");
        var authorization = await db.VerifiedModuleInstallationAuthorizations.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == installationId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Module installation is unknown.");
        if (authorization.Revoked || authorization.ExpiresAt <= DateTimeOffset.UtcNow ||
            string.IsNullOrWhiteSpace(authorization.ModuleCredentialHash) || authorization.RuntimeInstanceId != instanceId)
            throw new UnauthorizedAccessException("Module installation is not currently authorized.");
        byte[] expected;
        try { expected = Convert.FromHexString(authorization.ModuleCredentialHash); }
        catch (FormatException) { throw new UnauthorizedAccessException("Module machine credential is invalid."); }
        byte[] supplied = SHA256.HashData(Encoding.UTF8.GetBytes(credential));
        if (expected.Length != supplied.Length || !CryptographicOperations.FixedTimeEquals(expected, supplied))
            throw new UnauthorizedAccessException("Module machine credential is invalid.");
        string[] capabilities = JsonSerializer.Deserialize<string[]>(authorization.EffectiveCapabilitiesJson) ?? [];
        bool active = await db.InstalledModules.AsNoTracking().AnyAsync(x => x.ModuleKey == authorization.ModuleId &&
            x.Status == "active" && x.ActiveVersion == authorization.Version && x.ActiveInstallationAuthorizationId == authorization.Id, cancellationToken);
        if (!active || !capabilities.Contains(capability, StringComparer.Ordinal))
            throw new UnauthorizedAccessException("Module capability is not granted.");
        return new ModuleGatewayIdentity(authorization.Id, authorization.ModuleId, authorization.Version, instanceId);
    }
}
