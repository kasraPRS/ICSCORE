namespace UserApi.Core.Models
{
    public class AuthResult
    {
        public string Token { get; set; } = "";
        public string Email { get; set; } = "";
        public string PhoneNumber { get; set; } = "";
        public bool Result { get; set; }
        public string WalletId { get; set; } = "";
        public decimal WalletBalance { get; set; }
        public List<string>? Errors { get; set; }
        public bool Success { get; set; }
        public string? Message { get; set; }
        public string? ErrorCode { get; set; }
        public string? RefreshToken { get; set; }
        public DateTime? AccessTokenExpiresAtUtc { get; set; }
        public DateTime? RefreshTokenExpiresAtUtc { get; set; }
        public Guid? SessionId { get; set; }
    }
}
