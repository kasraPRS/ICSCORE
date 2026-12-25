using System.Text.Json;

namespace UserApi.Tests;

public sealed class CommittedConfigurationSecurityTests
{
    private static readonly string[] SensitivePaths =
    [
        "Redis.ConnectionString",
        "Redis.CoordinationConnectionString",
        "JwtConfig.Secret",
        "ConnectionStrings.DevConnection",
        "ConnectionStrings.HangfireConnection",
        "AdminSeed.AdminEmail",
        "AdminSeed.AdminPassword",
        "AdminSeed.OperatorEmail",
        "AdminSeed.OperatorPassword",
        "Fulfillment.Username",
        "Fulfillment.Password",
        "CardSecurity.FingerprintKey"
    ];

    [Fact]
    public void BaseAppSettings_ContainsNoCommittedSecretValues()
    {
        var repositoryRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../"));
        var appSettingsPaths = Directory.GetFiles(
            Path.Combine(repositoryRoot, "UserApi"),
            "appsettings*.json",
            SearchOption.TopDirectoryOnly);

        foreach (var appSettingsPath in appSettingsPaths)
        {
            using var document = JsonDocument.Parse(File.ReadAllText(appSettingsPath));
            foreach (var path in SensitivePaths)
            {
                if (!TryResolve(document.RootElement, path, out var value))
                {
                    continue;
                }

                Assert.True(
                    value.ValueKind is JsonValueKind.Null ||
                    value.ValueKind == JsonValueKind.String && string.IsNullOrWhiteSpace(value.GetString()),
                    $"Committed configuration key '{path}' in '{Path.GetFileName(appSettingsPath)}' must be empty and supplied by a secret provider.");
            }
        }
    }

    private static bool TryResolve(JsonElement root, string path, out JsonElement value)
    {
        var current = root;
        foreach (var segment in path.Split('.'))
        {
            if (!current.TryGetProperty(segment, out var next))
            {
                value = default;
                return false;
            }

            current = next;
        }

        value = current;
        return true;
    }
}
