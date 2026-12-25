using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces;

namespace UserApi.Services;

public sealed class CardFingerprintService : ICardFingerprintService
{
    private readonly byte[] _key;

    public CardFingerprintService(
        IOptions<CardSecurityOptions> options,
        IWebHostEnvironment environment)
    {
        var configuredKey = options.Value.FingerprintKey;
        if (string.IsNullOrWhiteSpace(configuredKey))
        {
            if (!environment.IsDevelopment() && !environment.IsEnvironment("Testing"))
            {
                throw new InvalidOperationException(
                    "CardSecurity:FingerprintKey must be supplied by a secret provider and contain at least 32 characters.");
            }

            configuredKey = Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(
                    $"{environment.ApplicationName}:{Environment.MachineName}:development-card-fingerprint")));
        }

        if (configuredKey.Length < 32)
        {
            throw new InvalidOperationException(
                "CardSecurity:FingerprintKey must contain at least 32 characters.");
        }

        _key = SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey));
    }

    public string Compute(string normalizedCardNumber)
    {
        var payload = Encoding.ASCII.GetBytes(normalizedCardNumber);
        try
        {
            return Convert.ToHexString(HMACSHA256.HashData(_key, payload)).ToLowerInvariant();
        }
        finally
        {
            CryptographicOperations.ZeroMemory(payload);
        }
    }
}
