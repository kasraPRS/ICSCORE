using System.Security.Cryptography;
using System.Text;

namespace UserApi.Helper;

public static class OtpHasher
{
    private const int SaltByteLength = 32;

    public static string CreateSalt()
    {
        var salt = RandomNumberGenerator.GetBytes(SaltByteLength);
        return Convert.ToBase64String(salt);
    }

    public static string Hash(string userId, string otp, string salt)
    {
        var payload = $"{userId}:{otp}:{salt}";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(payload));
        return Convert.ToBase64String(hash);
    }

    public static bool Verify(string userId, string otp, string salt, string expectedHash)
    {
        try
        {
            var actualHash = Hash(userId, otp, salt);
            var actualBytes = Convert.FromBase64String(actualHash);
            var expectedBytes = Convert.FromBase64String(expectedHash);
            return actualBytes.Length == expectedBytes.Length &&
                   CryptographicOperations.FixedTimeEquals(actualBytes, expectedBytes);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
