namespace UserApi.Core.Models
{
    public class Fee
    {
        public int Id { get; set; }
        public decimal FeeAmount { get; set; } // مقدار کارمزد
        public DateTime Date { get; set; } // تاریخ تراکنش
        public string? SourceCardLastFour { get; set; }
        public string? DestinationCardLastFour { get; set; }
        public required string TransactionId { get; set; } // شناسه تراکنش
    }
}
