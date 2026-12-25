using System.Net;
using System.Net.Sockets;
using System.Net.Http.Json;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var settings = builder.Configuration.GetSection("ModuleRuntimeBroker").Get<BrokerSettings>() ?? new BrokerSettings();
if (!OperatingSystem.IsLinux()) throw new PlatformNotSupportedException("The module broker is supported only on Linux.");
if (!Path.IsPathFullyQualified(settings.SocketPath) || settings.SocketPath.Contains("..", StringComparison.Ordinal))
    throw new InvalidOperationException("ModuleRuntimeBroker:SocketPath must be an absolute safe path.");
Directory.CreateDirectory(Path.GetDirectoryName(settings.SocketPath)!);
if (File.Exists(settings.SocketPath)) File.Delete(settings.SocketPath);
builder.WebHost.ConfigureKestrel(options => options.Listen(new UnixDomainSocketEndPoint(settings.SocketPath)));
var app = builder.Build();

// The broker intentionally exposes no generic execution endpoint.  Lifecycle requests carry only an installation id;
// authorization loading and Docker Engine integration are added only after the installation-authorization store is
// available to this privileged service under a restricted database identity.
app.MapPost("/v1/installations/{installationId:long}/{operation}", async (long installationId, string operation, CancellationToken cancellationToken) =>
{
    if (installationId <= 0 || operation is not ("prepare" or "start" or "health" or "stop" or "remove"))
        return Results.NotFound();
    if (string.IsNullOrWhiteSpace(settings.AuthorizationConnectionString))
        return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Broker authorization store is not configured.");
    await using var connection = new NpgsqlConnection(settings.AuthorizationConnectionString);
    await connection.OpenAsync(cancellationToken);
    await using var command = new NpgsqlCommand("""
        SELECT "ModuleId", "Version", "ArtifactDigest", "RuntimeProfile", "DatabaseScope", "NetworkPolicy", "ExpiresAt", "Revoked"
        FROM "VerifiedModuleInstallationAuthorizations" WHERE "Id" = @id
        """, connection);
    command.Parameters.AddWithValue("id", installationId);
    await using var reader = await command.ExecuteReaderAsync(cancellationToken);
    if (!await reader.ReadAsync(cancellationToken)) return Results.NotFound();
    bool retiredAuthorization = reader.GetBoolean(7) || reader.GetFieldValue<DateTimeOffset>(6) <= DateTimeOffset.UtcNow;
    // Retired authorizations can never prepare, start or serve health, but the
    // broker must still be able to stop/remove their exact labelled container.
    if (retiredAuthorization && operation is not ("stop" or "remove"))
        return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Installation authorization is revoked or expired.");
    string moduleId = reader.GetString(0);
    string moduleVersion = reader.GetString(1);
    string digest = reader.GetString(2);
    string profile = reader.GetString(3);
    string databaseScope = reader.GetString(4);
    string networkPolicy = reader.GetString(5);
    if (!settings.RuntimeProfiles.TryGetValue(profile, out BrokerRuntimeProfile? local) ||
        databaseScope != "none" || networkPolicy != "gateway-only-no-egress")
        return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Installation authorization violates local broker policy.");
    bool developmentImage = string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase) &&
        settings.AllowDevelopmentRuntimeImage && string.Equals(local.ImageDigest, "icscore-module-runtime-host:local", StringComparison.Ordinal);
    if ((!local.ImageDigest.Contains("@sha256:", StringComparison.Ordinal) && !developmentImage) || local.NetworkName != "icscore-module-gateway" ||
        local.MemoryBytes is < 16_777_216 or > 2_147_483_648 || local.NanoCpus is < 100_000_000 or > 2_000_000_000 || local.PidsLimit is < 16 or > 512)
        return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Local runtime profile is unsafe or incomplete.");
    if (operation is "prepare") return Results.Ok();
    await reader.DisposeAsync();
    if (operation is "start")
    {
        using HttpClient docker = CreateDockerClient(settings.DockerSocketPath);
        if (!Uri.TryCreate(settings.ModuleGatewayEndpoint, UriKind.Absolute, out Uri? gateway) ||
            gateway.Scheme is not ("http" or "https"))
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Module Gateway endpoint is not configured.");
        if (string.IsNullOrWhiteSpace(settings.ArtifactVolumeName) || settings.ArtifactVolumeName.Contains('/', StringComparison.Ordinal))
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Verified artifact volume is not configured.");
        bool stateful = settings.StatefulModuleIds.Contains(moduleId, StringComparer.Ordinal);
        string? stateVolume = null;
        if (stateful)
        {
            if (string.IsNullOrWhiteSpace(settings.ModuleStateVolumePrefix) || settings.ModuleStateVolumePrefix.Contains('/', StringComparison.Ordinal) ||
                !moduleId.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.'))
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Module state volume policy is not configured.");
            stateVolume = settings.ModuleStateVolumePrefix + moduleId;
            using HttpResponseMessage stateVolumeExists = await docker.GetAsync($"v1.43/volumes/{Uri.EscapeDataString(stateVolume)}", cancellationToken);
            if (!stateVolumeExists.IsSuccessStatusCode)
                return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Module state volume is unavailable.");
        }
        string directory = Path.Combine(settings.ArtifactRoot, "sha256", digest[7..]);
        if (!Directory.Exists(directory)) return Results.Problem(statusCode: 409, title: "Verified immutable artifact is unavailable.");
        if (!await IsInternalNetworkAsync(docker, local.NetworkName, cancellationToken))
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Module network is not an enforced internal network.");
        string name = $"icscore-module-{installationId}";
        var create = new { Image = local.ImageDigest, User = "65532:65532", Env = new[] {
            $"MODULE_ID={moduleId}", $"MODULE_VERSION={moduleVersion}", $"MODULE_INSTANCE_ID={name}", $"MODULE_ARTIFACT_DIGEST={digest[7..]}",
            $"MODULE_GATEWAY_ENDPOINT={settings.ModuleGatewayEndpoint}" }, Labels = new Dictionary<string, string> {
            ["io.icscore.module.id"] = moduleId, ["io.icscore.module.version"] = moduleVersion,
            ["io.icscore.installation.id"] = installationId.ToString(System.Globalization.CultureInfo.InvariantCulture)
        }, HostConfig = new {
            ReadonlyRootfs = true, Privileged = false, NetworkMode = local.NetworkName,
            CapDrop = new[] { "ALL" }, PidsLimit = local.PidsLimit, Memory = local.MemoryBytes, NanoCpus = local.NanoCpus,
            SecurityOpt = new[] { "no-new-privileges:true" }, Mounts = stateVolume is null
                ? new[] { new { Type = "volume", Source = settings.ArtifactVolumeName, Target = "/opt/module/artifacts", ReadOnly = true } }
                : new[] {
                    new { Type = "volume", Source = settings.ArtifactVolumeName, Target = "/opt/module/artifacts", ReadOnly = true },
                    new { Type = "volume", Source = stateVolume, Target = "/var/lib/icscore/module-state", ReadOnly = false } },
            Tmpfs = new Dictionary<string, string> { ["/tmp"] = "rw,noexec,nosuid,nodev,size=64m", ["/run/icscore-module"] = "rw,noexec,nosuid,nodev,size=1m" }
        }};
        using HttpResponseMessage created = await docker.PostAsJsonAsync($"v1.43/containers/create?name={name}", create, cancellationToken);
        if (created.StatusCode == HttpStatusCode.Conflict) return Results.Problem(statusCode: 409, title: "A prior runtime container exists; recovery must remove it before activation.");
        if (!created.IsSuccessStatusCode)
        {
            string detail = await created.Content.ReadAsStringAsync(cancellationToken);
            app.Logger.LogWarning("Module runtime container creation failed for installation {InstallationId}: {Detail}", installationId, detail);
            return Results.Problem(statusCode: 502, title: "Container creation failed.");
        }
        await using (var update = new NpgsqlCommand("""
            UPDATE "VerifiedModuleInstallationAuthorizations"
            SET "RuntimeInstanceId" = @instanceId
            WHERE "Id" = @id AND "Revoked" = false AND "ExpiresAt" > CURRENT_TIMESTAMP
            """, connection))
        {
            update.Parameters.AddWithValue("instanceId", name);
            update.Parameters.AddWithValue("id", installationId);
            if (await update.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                await docker.DeleteAsync($"v1.43/containers/{name}?force=true&v=true", cancellationToken);
                return Results.Problem(statusCode: 409, title: "Installation authorization changed during runtime preparation.");
            }
        }
        using HttpResponseMessage started = await docker.PostAsync($"v1.43/containers/{name}/start", null, cancellationToken);
        if (!started.IsSuccessStatusCode && started.StatusCode != HttpStatusCode.NoContent)
        {
            app.Logger.LogWarning("Module runtime start failed for installation {InstallationId}: {Detail}", installationId,
                await started.Content.ReadAsStringAsync(cancellationToken));
            await docker.DeleteAsync($"v1.43/containers/{name}?force=true&v=true", cancellationToken);
            return Results.Problem(statusCode: 502, title: "Container start failed.");
        }
        return Results.Ok(new { instanceId = name, moduleId, version = moduleVersion, runtimeContractVersion = "1", protocolVersion = "1" });
    }
    using HttpClient lifecycleDocker = CreateDockerClient(settings.DockerSocketPath);
    string container = $"icscore-module-{installationId}";
    if (operation is "stop")
    {
        using HttpResponseMessage stopped = await lifecycleDocker.PostAsync($"v1.43/containers/{container}/stop?t=20", null, cancellationToken);
        return stopped.IsSuccessStatusCode || stopped.StatusCode == HttpStatusCode.NotModified ? Results.Ok() : Results.Problem(statusCode: 502, title: "Container stop failed.");
    }
    if (operation is "remove")
    {
        using HttpResponseMessage removed = await lifecycleDocker.DeleteAsync($"v1.43/containers/{container}?force=true&v=true", cancellationToken);
        return removed.IsSuccessStatusCode || removed.StatusCode == HttpStatusCode.NotFound ? Results.Ok() : Results.Problem(statusCode: 502, title: "Container removal failed.");
    }
    using HttpResponseMessage inspected = await lifecycleDocker.GetAsync($"v1.43/containers/{container}/json", cancellationToken);
    if (!inspected.IsSuccessStatusCode) return Results.Problem(statusCode: 502, title: "Container health inspection failed.");
    using System.Text.Json.JsonDocument inspection = System.Text.Json.JsonDocument.Parse(await inspected.Content.ReadAsStreamAsync(cancellationToken));
    var root = inspection.RootElement;
    if (!root.GetProperty("State").GetProperty("Running").GetBoolean() || !root.GetProperty("Config").GetProperty("Labels")
        .TryGetProperty("io.icscore.installation.id", out var label) || label.GetString() != installationId.ToString(System.Globalization.CultureInfo.InvariantCulture) ||
        !root.GetProperty("Config").GetProperty("Labels").TryGetProperty("io.icscore.module.id", out var moduleLabel) ||
        moduleLabel.GetString() != moduleId || !root.GetProperty("Config").GetProperty("Labels")
        .TryGetProperty("io.icscore.module.version", out var versionLabel) || versionLabel.GetString() != moduleVersion)
        return Results.Problem(statusCode: 409, title: "Container identity does not match verified installation.");
    // Docker reports a container as running before the module process has bound its
    // local port. Give the verified, newly-started runtime a short bounded startup
    // window instead of treating that normal transition as an installation failure.
    using HttpClient runtime = new() { Timeout = TimeSpan.FromSeconds(3) };
    HttpResponseMessage? health = null;
    for (int attempt = 0; attempt < 10; attempt++)
    {
        health?.Dispose();
        try
        {
            health = await runtime.GetAsync($"http://{container}:8080/health", cancellationToken);
            if (health.IsSuccessStatusCode) break;
        }
        catch (HttpRequestException) when (attempt < 9)
        {
            // The next bounded retry verifies the same immutable container identity.
        }
        await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken);
    }
    if (health is null || !health.IsSuccessStatusCode)
    {
        health?.Dispose();
        return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Module runtime health endpoint is unavailable.");
    }
    using (health)
    {
        using System.Text.Json.JsonDocument healthDocument = System.Text.Json.JsonDocument.Parse(await health.Content.ReadAsStreamAsync(cancellationToken));
        if (!healthDocument.RootElement.TryGetProperty("moduleId", out var healthModule) || healthModule.GetString() != moduleId ||
            !healthDocument.RootElement.TryGetProperty("version", out var healthVersion) || healthVersion.GetString() != moduleVersion)
            return Results.Problem(statusCode: 409, title: "Module runtime health identity does not match verified installation.");
        return Results.Ok(new { instanceId = container, moduleId, version = moduleVersion, runtimeContractVersion = "1", protocolVersion = "1" });
    }
});
app.Lifetime.ApplicationStarted.Register(() =>
{
    if (OperatingSystem.IsLinux())
        // The socket volume is mounted only into this broker and the unprivileged
        // ICSCORE API container. Module containers never receive this mount.
        File.SetUnixFileMode(settings.SocketPath,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite);
});
await app.RunAsync();

static HttpClient CreateDockerClient(string socketPath)
{
    if (!Path.IsPathFullyQualified(socketPath) || socketPath.Contains("..", StringComparison.Ordinal)) throw new InvalidOperationException("Unsafe Docker socket path.");
    var handler = new SocketsHttpHandler { ConnectCallback = async (_, token) => { var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified); await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), token); return new NetworkStream(socket, true); } };
    return new HttpClient(handler) { BaseAddress = new Uri("http://localhost/") };
}

static async Task<bool> IsInternalNetworkAsync(HttpClient docker, string networkName, CancellationToken cancellationToken)
{
    using HttpResponseMessage response = await docker.GetAsync($"v1.43/networks/{Uri.EscapeDataString(networkName)}", cancellationToken);
    if (!response.IsSuccessStatusCode) return false;
    using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStreamAsync(cancellationToken));
    return document.RootElement.TryGetProperty("Internal", out System.Text.Json.JsonElement internalNetwork) && internalNetwork.ValueKind == System.Text.Json.JsonValueKind.True;
}

sealed class BrokerSettings
{
    public string SocketPath { get; set; } = "/run/icscore-module-broker/broker.sock";
    public string AuthorizationConnectionString { get; set; } = "";
    public string DockerSocketPath { get; set; } = "/var/run/docker.sock";
    public string ArtifactRoot { get; set; } = "/var/lib/icscore/modules/artifacts";
    public string ArtifactVolumeName { get; set; } = "";
    public string ModuleStateVolumePrefix { get; set; } = "";
    public string[] StatefulModuleIds { get; set; } = [];
    public string ModuleGatewayEndpoint { get; set; } = "";
    public bool AllowDevelopmentRuntimeImage { get; set; }
    public Dictionary<string, BrokerRuntimeProfile> RuntimeProfiles { get; set; } = new(StringComparer.Ordinal);
}
sealed class BrokerRuntimeProfile { public string ImageDigest { get; set; } = ""; public string NetworkName { get; set; } = "icscore-module-gateway"; public long MemoryBytes { get; set; } = 268435456; public long NanoCpus { get; set; } = 500000000; public long PidsLimit { get; set; } = 128; }
