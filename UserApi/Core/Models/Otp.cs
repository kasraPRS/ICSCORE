namespace UserApi.Core.Models
{
    public class Otp
    {
        public int Id { get; set; }
        public string PhoneNumber { get; set; }
        public string Code { get; set; }
        public string Salt { get; set; } = string.Empty;
        public DateTime ExpiryTime { get; set; }
        public int AttemptCount { get; set; }
        public bool IsUsed { get; set; }
        public string UserId { get; internal set; }
    }
}
