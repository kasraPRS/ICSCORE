using System.Net;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;

namespace UserApi.Services.Icsco;

public interface ITrustedArtifactRegistryClient
{
    Task<Stream> DownloadAsync(string artifactUri, CancellationToken cancellationToken);
}

public sealed class TrustedArtifactRegistryClient(IHttpClientFactory clients, IOptions<IcscoModuleOptions> options,
    IHostEnvironment environment) : ITrustedArtifactRegistryClient
{
    public async Task<Stream> DownloadAsync(string artifactUri, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(artifactUri, UriKind.Absolute, out Uri? uri) ||
            !options.Value.AllowedArtifactRegistryHosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("Artifact transport origin is not locally trusted.");
        bool developmentLocal = environment.IsDevelopment() && options.Value.AllowDevelopmentArtifactRegistry &&
            uri.Scheme == Uri.UriSchemeHttp && (uri.IsLoopback || string.Equals(uri.Host, "host.docker.internal", StringComparison.OrdinalIgnoreCase));
        if ((uri.Scheme != Uri.UriSchemeHttps && !developmentLocal) || (!developmentLocal && (IPAddress.TryParse(uri.Host, out _) || IsUnsafeHost(uri.Host))))
            throw new InvalidDataException("Artifact transport origin is not locally trusted.");
        IPAddress[] addresses = await Dns.GetHostAddressesAsync(uri.DnsSafeHost, cancellationToken);
        if (addresses.Length == 0 || (!developmentLocal && addresses.Any(IsUnsafeAddress)))
            throw new InvalidDataException("Artifact registry resolves to an unsafe network destination.");
        HttpClient client = clients.CreateClient("icsco-module-artifacts");
        using HttpResponseMessage response = await client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException("Trusted artifact registry did not return success.");
        long? length = response.Content.Headers.ContentLength;
        if (length is > 0 && length > options.Value.MaximumArchiveBytes) throw new InvalidDataException("Artifact exceeds the local size limit.");
        var output = new MemoryStream(); await using Stream input = await response.Content.ReadAsStreamAsync(cancellationToken);
        byte[] buffer = new byte[81920]; int read;
        while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (output.Length > options.Value.MaximumArchiveBytes - read) throw new InvalidDataException("Artifact exceeds the local size limit.");
            await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
        }
        output.Position = 0; return output;
    }

    private static bool IsUnsafeHost(string host) => IPAddress.TryParse(host, out IPAddress? ip) && IsUnsafeAddress(ip);

    private static bool IsUnsafeAddress(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast) return true;
        if (ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6)
            return ip.GetAddressBytes()[0] is 0xfc or 0xfd; // IPv6 unique-local address space.
        byte[] bytes = ip.GetAddressBytes();
        return bytes[0] is 0 or 10 or 127 || bytes[0] == 169 && bytes[1] == 254 ||
               bytes[0] == 172 && bytes[1] is >= 16 and <= 31 || bytes[0] == 192 && bytes[1] == 168;
    }
}
