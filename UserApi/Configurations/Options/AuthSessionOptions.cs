using System.ComponentModel.DataAnnotations;

namespace UserApi.Configurations.Options;

public sealed class AuthSessionOptions
{
    public const string SectionName = "AuthSessions";

    [Range(1, 365)]
    public int RefreshTokenLifetimeDays { get; init; } = 30;

    [Range(1, 100)]
    public int MaxActiveSessionsPerUser { get; init; } = 10;
}
