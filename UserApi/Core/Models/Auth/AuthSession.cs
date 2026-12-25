namespace UserApi.Core.Models.Auth;

public sealed class AuthSession
{
    public Guid AuthSessionId { get; set; } = Guid.NewGuid();
    public Guid FamilyId { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = "";
    public string RefreshTokenHash { get; set; } = "";
    public int TokenVersion { get; set; } = 1;
    public Guid? ReplacedBySessionId { get; set; }
    public string? UserAgent { get; set; }
    public string? IpAddress { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? LastUsedAtUtc { get; set; }
    public DateTime? RotatedAtUtc { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }
    public uint Version { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
