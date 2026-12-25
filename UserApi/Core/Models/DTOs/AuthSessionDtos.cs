using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.Models.DTOs;

public sealed class RefreshSessionRequestDto
{
    [Required]
    [StringLength(512, MinimumLength = 40)]
    public string RefreshToken { get; init; } = "";
}

public sealed class RevokeSessionRequestDto
{
    [Required]
    [StringLength(512, MinimumLength = 40)]
    public string RefreshToken { get; init; } = "";
}

public sealed record AuthSessionTokenResponseDto(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    DateTime RefreshTokenExpiresAtUtc,
    Guid SessionId);

public sealed record AuthSessionSummaryDto(
    Guid SessionId,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? LastUsedAtUtc,
    DateTime? RevokedAtUtc,
    string? UserAgent,
    string? IpAddress,
    bool IsActive);

public sealed record RevokeAllSessionsResponseDto(int RevokedSessions);
