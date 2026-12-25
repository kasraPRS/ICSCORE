using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Auth;
using UserApi.Core.Models;
using UserApi.Core.Models.Auth;
using UserApi.Core.Models.DTOs;
using UserApi.Data;
using UserApi.Helpers;
using UserApi.Services.Observability;

namespace UserApi.Services.Auth;

public sealed class AuthSessionService(
    ApiDbContext db,
    IJwtHelper jwtHelper,
    JwtConfig jwtConfig,
    IHttpContextAccessor httpContextAccessor,
    IOptions<AuthSessionOptions> options,
    OperationalTelemetry? telemetry = null) : IAuthSessionService
{
    private readonly AuthSessionOptions _options = options.Value;

    public async Task<AuthSessionTokenResponseDto> CreateAsync(
        ApplicationUser user,
        IEnumerable<string> roles,
        CancellationToken ct = default)
    {
        using var activity = telemetry?.StartActivity("auth.session.create");
        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        await LockUserAsync(user.Id, ct);

        var activeSessions = await db.AuthSessions
            .Where(session =>
                session.UserId == user.Id &&
                session.RevokedAtUtc == null &&
                session.RotatedAtUtc == null &&
                session.ExpiresAtUtc > now)
            .OrderByDescending(session => session.CreatedAtUtc)
            .ToListAsync(ct);

        foreach (var staleSession in activeSessions.Skip(_options.MaxActiveSessionsPerUser - 1))
        {
            staleSession.RevokedAtUtc = now;
            staleSession.RevocationReason = "ActiveSessionLimitExceeded";
        }

        var rawRefreshToken = GenerateRefreshToken();
        var session = NewSession(
            user.Id,
            Guid.NewGuid(),
            tokenVersion: 1,
            rawRefreshToken,
            now);
        db.AuthSessions.Add(session);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        telemetry?.RecordAuthSessionCreated();

        return CreateTokenResponse(user, roles, session, rawRefreshToken, now);
    }

    public async Task<AuthSessionTokenResponseDto> RotateAsync(
        string refreshToken,
        CancellationToken ct = default)
    {
        using var activity = telemetry?.StartActivity("auth.session.rotate");
        var tokenHash = HashRefreshToken(refreshToken);
        var now = DateTime.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var current = await db.AuthSessions
            .FromSqlInterpolated($"""
                SELECT s.*, s.xmin AS xmin
                FROM "AuthSessions" AS s
                WHERE s."RefreshTokenHash" = {tokenHash}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);

        if (current is null)
            throw new BusinessException(AuthErrors.RefreshTokenInvalid);

        if (current.RevokedAtUtc is not null || current.RotatedAtUtc is not null)
        {
            await db.AuthSessions
                .Where(session =>
                    session.FamilyId == current.FamilyId &&
                    session.RevokedAtUtc == null)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(session => session.RevokedAtUtc, now)
                        .SetProperty(session => session.RevocationReason, "RefreshTokenReuseDetected"),
                    ct);
            await transaction.CommitAsync(ct);
            telemetry?.RecordAuthReuseDetected();
            throw new BusinessException(AuthErrors.RefreshTokenReuseDetected);
        }

        if (current.ExpiresAtUtc <= now)
        {
            current.RevokedAtUtc = now;
            current.RevocationReason = "Expired";
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            throw new BusinessException(AuthErrors.RefreshTokenExpired);
        }

        var user = await db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == current.UserId, ct)
            ?? throw new BusinessException(AuthErrors.UserNotFound);
        var roles = await LoadRolesAsync(user.Id, ct);

        var rawReplacement = GenerateRefreshToken();
        var replacement = NewSession(
            user.Id,
            current.FamilyId,
            current.TokenVersion + 1,
            rawReplacement,
            now);
        current.LastUsedAtUtc = now;
        current.RotatedAtUtc = now;
        current.ReplacedBySessionId = replacement.AuthSessionId;
        db.AuthSessions.Add(replacement);

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        telemetry?.RecordAuthRotation();
        return CreateTokenResponse(user, roles, replacement, rawReplacement, now);
    }

    public async Task RevokeByTokenAsync(
        string refreshToken,
        string reason,
        CancellationToken ct = default)
    {
        var tokenHash = HashRefreshToken(refreshToken);
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var session = await db.AuthSessions
            .FromSqlInterpolated($"""
                SELECT s.*, s.xmin AS xmin
                FROM "AuthSessions" AS s
                WHERE s."RefreshTokenHash" = {tokenHash}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);

        if (session is not null && session.RevokedAtUtc is null)
        {
            session.RevokedAtUtc = DateTime.UtcNow;
            session.RevocationReason = NormalizeReason(reason);
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
    }

    public async Task RevokeForUserAsync(
        Guid sessionId,
        string userId,
        string reason,
        CancellationToken ct = default)
    {
        var session = await db.AuthSessions
            .SingleOrDefaultAsync(
                candidate =>
                    candidate.AuthSessionId == sessionId &&
                    candidate.UserId == userId,
                ct);
        if (session is null)
            throw new BusinessException(AuthErrors.SessionNotFound);

        if (session.RevokedAtUtc is null)
        {
            session.RevokedAtUtc = DateTime.UtcNow;
            session.RevocationReason = NormalizeReason(reason);
            await db.SaveChangesAsync(ct);
        }
    }

    public Task<int> RevokeAllForUserAsync(
        string userId,
        string reason,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var normalizedReason = NormalizeReason(reason);
        return db.AuthSessions
            .Where(session =>
                session.UserId == userId &&
                session.RevokedAtUtc == null)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(session => session.RevokedAtUtc, now)
                    .SetProperty(session => session.RevocationReason, normalizedReason),
                ct);
    }

    public async Task<IReadOnlyList<AuthSessionSummaryDto>> ListForUserAsync(
        string userId,
        CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return await db.AuthSessions
            .AsNoTracking()
            .Where(session => session.UserId == userId)
            .OrderByDescending(session => session.CreatedAtUtc)
            .Select(session => new AuthSessionSummaryDto(
                session.AuthSessionId,
                session.CreatedAtUtc,
                session.ExpiresAtUtc,
                session.LastUsedAtUtc,
                session.RevokedAtUtc,
                session.UserAgent,
                session.IpAddress,
                session.RevokedAtUtc == null &&
                session.RotatedAtUtc == null &&
                session.ExpiresAtUtc > now))
            .ToListAsync(ct);
    }

    private AuthSession NewSession(
        string userId,
        Guid familyId,
        int tokenVersion,
        string rawRefreshToken,
        DateTime now)
    {
        var httpContext = httpContextAccessor.HttpContext;
        return new AuthSession
        {
            FamilyId = familyId,
            UserId = userId,
            RefreshTokenHash = HashRefreshToken(rawRefreshToken),
            TokenVersion = tokenVersion,
            UserAgent = Trim(httpContext?.Request.Headers.UserAgent.ToString(), 500),
            IpAddress = Trim(httpContext?.Connection.RemoteIpAddress?.ToString(), 80),
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddDays(_options.RefreshTokenLifetimeDays)
        };
    }

    private AuthSessionTokenResponseDto CreateTokenResponse(
        ApplicationUser user,
        IEnumerable<string> roles,
        AuthSession session,
        string rawRefreshToken,
        DateTime issuedAtUtc) =>
        new(
            jwtHelper.GenerateJwtToken(user, roles),
            rawRefreshToken,
            issuedAtUtc.AddDays(jwtConfig.ExpiryInDays),
            session.ExpiresAtUtc,
            session.AuthSessionId);

    private async Task<IReadOnlyList<string>> LoadRolesAsync(
        string userId,
        CancellationToken ct) =>
        await (
            from userRole in db.UserRoles
            join role in db.Roles on userRole.RoleId equals role.Id
            where userRole.UserId == userId && role.Name != null
            select role.Name!)
            .ToListAsync(ct);

    private async Task LockUserAsync(string userId, CancellationToken ct)
    {
        var locked = await db.Database
            .SqlQueryRaw<int>(
                """
                SELECT 1 AS "Value"
                FROM "AspNetUsers"
                WHERE "Id" = {0}
                FOR UPDATE
                """,
                userId)
            .SingleOrDefaultAsync(ct);
        if (locked != 1)
            throw new BusinessException(AuthErrors.UserNotFound);
    }

    private static string GenerateRefreshToken() =>
        WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(64));

    private static string HashRefreshToken(string refreshToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken) || refreshToken.Length > 512)
            throw new BusinessException(AuthErrors.RefreshTokenInvalid);

        return Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken.Trim())))
            .ToLowerInvariant();
    }

    private static string NormalizeReason(string reason) =>
        Trim(reason, 200) ?? "Revoked";

    private static string? Trim(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
