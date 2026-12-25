using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using StackExchange.Redis;

namespace UserApi.Services.Cache;

public static class RedisConfigurationFactory
{
    public static ConfigurationOptions Create(string connectionString, CacheOptions options)
    {
        var configuration = ConfigurationOptions.Parse(connectionString);
        if (string.IsNullOrWhiteSpace(options.TlsCaCertificatePath))
            return configuration;

        var caCertificate = X509Certificate2.CreateFromPem(
            File.ReadAllText(options.TlsCaCertificatePath));
        configuration.SslClientAuthenticationOptions = host =>
        {
            var chainPolicy = new X509ChainPolicy
            {
                TrustMode = X509ChainTrustMode.CustomRootTrust,
                RevocationMode = X509RevocationMode.NoCheck
            };
            chainPolicy.CustomTrustStore.Add(caCertificate);
            return new SslClientAuthenticationOptions
            {
                TargetHost = configuration.SslHost ?? host,
                CertificateChainPolicy = chainPolicy
            };
        };
        return configuration;
    }
}
