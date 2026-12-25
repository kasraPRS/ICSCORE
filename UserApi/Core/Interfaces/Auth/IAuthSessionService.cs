using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;

namespace UserApi.Core.Interfaces.Auth;

public interface IAuthSessionService
{
    Task<AuthSessionTokenResponseDto> CreateAsync(
        ApplicationUser user,
        IEnumerable<string> roles,
        CancellationToken ct = default);

    Task<AuthSessionTokenResponseDto> RotateAsync(
        string refreshToken,
        CancellationToken ct = default);

    Task RevokeByTokenAsync(
        string refreshToken,
        string reason,
        CancellationToken ct = default);

    Task RevokeForUserAsync(
        Guid sessionId,
        string userId,
        string reason,
        CancellationToken ct = default);

    Task<int> RevokeAllForUserAsync(
        string userId,
        string reason,
        CancellationToken ct = default);

    Task<IReadOnlyList<AuthSessionSummaryDto>> ListForUserAsync(
        string userId,
        CancellationToken ct = default);
}
