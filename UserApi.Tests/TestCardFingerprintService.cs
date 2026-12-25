using System.Security.Cryptography;
using System.Text;
using UserApi.Core.Interfaces;

namespace UserApi.Tests;

internal sealed class TestCardFingerprintService : ICardFingerprintService
{
    public string Compute(string normalizedCardNumber) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(normalizedCardNumber)))
            .ToLowerInvariant();
}
