using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace UserApi.Services.Cache;

public sealed class RedisKeyFactory : IRedisKeyFactory
{
    private readonly string _prefix;
    private readonly string _environment;

    public RedisKeyFactory(IHostEnvironment environment, IOptions<CacheOptions> options)
    {
        _prefix = Normalize(options.Value.KeyPrefix);
        _environment = Normalize(environment.EnvironmentName);
    }

    public string Qualify(string logicalKey) => $"{_prefix}:{_environment}:{NormalizeLogical(logicalKey)}";

    public string Create(string module, string entity, string scope, string id, int version = 1) =>
        Qualify($"{Normalize(module)}:{Normalize(entity)}:{Normalize(scope)}:{Normalize(id)}:v{Math.Max(1, version)}");

    public string HashScope(params object?[] values)
    {
        var material = string.Join('\u001f', values.Select(value => value?.ToString()?.Trim() ?? string.Empty));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)))[..24].ToLowerInvariant();
    }

    public string Fingerprint(string qualifiedKey) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(qualifiedKey)))[..12].ToLowerInvariant();

    private static string NormalizeLogical(string value) =>
        string.Join(':', value.Split(':', StringSplitOptions.RemoveEmptyEntries).Select(Normalize));

    private static string Normalize(string value)
    {
        var normalized = new string(value.Trim().ToLowerInvariant()
            .Select(character => char.IsLetterOrDigit(character) || character is '-' or '_' ? character : '-')
            .ToArray());
        return string.IsNullOrWhiteSpace(normalized) ? "none" : normalized;
    }
}
