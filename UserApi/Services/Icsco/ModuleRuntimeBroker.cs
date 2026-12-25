using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Net.Sockets;
using System.Net;
using System.Net.Http.Json;
using UserApi.Configurations.Options;
using UserApi.Data;

namespace UserApi.Services.Icsco;

public interface IModuleCapabilityAuthorizer
{
    Task RequireAsync(string moduleId, string capability, CancellationToken cancellationToken);
}

// The only lifecycle input is a persisted installation ID.  The privileged broker loads and validates the
// authorization itself; callers cannot provide images, commands, mounts, ports, capabilities or environment.
public interface IVerifiedModuleRuntimeBroker
{
    Task PrepareAsync(long installationId, CancellationToken cancellationToken);
    Task<ModuleRuntimeInstance> StartAsync(long installationId, CancellationToken cancellationToken);
    Task<ModuleRuntimeInstance> HealthCheckAsync(long installationId, CancellationToken cancellationToken);
    Task StopAsync(long installationId, CancellationToken cancellationToken);
    Task RemoveAsync(long installationId, CancellationToken cancellationToken);
}

// This is deliberately fail-closed. The current deployment has no container/process isolation substrate, so it must
// not start independently delivered binaries with the ICSCORE identity, DB connection, environment, or network.
public sealed class ModuleRuntimeBroker(ApiDbContext db) : IModuleCapabilityAuthorizer
{
    public async Task RequireAsync(string moduleId, string capability, CancellationToken cancellationToken)
    {
        string? capabilities = await db.InstalledModules.AsNoTracking().Where(x => x.ModuleKey == moduleId && x.Status == "active")
            .Select(x => x.EffectiveCapabilitiesJson).SingleOrDefaultAsync(cancellationToken);
        if (capabilities is null || !System.Text.Json.JsonSerializer.Deserialize<string[]>(capabilities)!.Contains(capability, StringComparer.Ordinal))
            throw new UnauthorizedAccessException("The module does not hold the requested capability.");
    }

    // Retained as an explicit fail-closed guard for legacy callers.  Activation only occurs through the
    // Unix-socket broker and a verified installation ID.
    public static Task ActivateExternalRuntimeAsync(CancellationToken cancellationToken) =>
        Task.FromException(new PlatformNotSupportedException("Legacy direct runtime activation is forbidden; use the verified module runtime broker."));

}

// This client has no Docker/container-runtime access.  It communicates only over a local Unix-domain socket;
// deployment grants that socket to the ICSCORE service account and never to a module container.
public sealed class UnixVerifiedModuleRuntimeBroker(IOptions<IcscoModuleOptions> options) : IVerifiedModuleRuntimeBroker
{
    private readonly IcscoModuleOptions _options = options.Value;

    public Task PrepareAsync(long installationId, CancellationToken cancellationToken) => SendAsync<object>("prepare", installationId, cancellationToken);
    public Task StopAsync(long installationId, CancellationToken cancellationToken) => SendAsync<object>("stop", installationId, cancellationToken);
    public Task RemoveAsync(long installationId, CancellationToken cancellationToken) => SendAsync<object>("remove", installationId, cancellationToken);
    public Task<ModuleRuntimeInstance> StartAsync(long installationId, CancellationToken cancellationToken) => SendAsync<ModuleRuntimeInstance>("start", installationId, cancellationToken);
    public Task<ModuleRuntimeInstance> HealthCheckAsync(long installationId, CancellationToken cancellationToken) => SendAsync<ModuleRuntimeInstance>("health", installationId, cancellationToken);

    private async Task<T> SendAsync<T>(string operation, long installationId, CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("The isolated module runtime requires the Linux broker substrate.");
        if (!Path.IsPathFullyQualified(_options.RuntimeBrokerSocketPath) || _options.RuntimeBrokerSocketPath.Contains("..", StringComparison.Ordinal))
            throw new InvalidOperationException("The module runtime broker socket path is unsafe.");
        using SocketsHttpHandler handler = new()
        {
            ConnectCallback = async (_, token) =>
            {
                Socket socket = new(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                await socket.ConnectAsync(new UnixDomainSocketEndPoint(_options.RuntimeBrokerSocketPath), token);
                return new NetworkStream(socket, ownsSocket: true);
            }
        };
        using HttpClient client = new(handler) { BaseAddress = new Uri("http://localhost/") };
        using HttpResponseMessage response = await client.PostAsJsonAsync($"v1/installations/{installationId}/{operation}", new VerifiedModuleRuntimeRequest(installationId), cancellationToken);
        response.EnsureSuccessStatusCode();
        if (typeof(T) == typeof(object)) return default!;
        return await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("The module runtime broker returned no runtime identity.");
    }
}
