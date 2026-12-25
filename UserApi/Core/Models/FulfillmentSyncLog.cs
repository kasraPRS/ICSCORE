namespace UserApi.Core.Models
{
    public class FulfillmentSyncLog
    {
        public long FulfillmentSyncLogId { get; set; }
        public string Operation { get; set; } = null!;
        public string? EntityName { get; set; }
        public string? EntityId { get; set; }
        public bool Success { get; set; }
        public string? Status { get; set; }
        public string? Message { get; set; }
        public string? RequestJson { get; set; }
        public string? ResponseJson { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
