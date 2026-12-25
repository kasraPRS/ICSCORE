namespace UserApi.Core.DTOs.Orders;

using System.ComponentModel.DataAnnotations;

public class PayCustomerOrderRequestDto
{
    [Range(typeof(decimal), "0.01", "9999999999999999.99")]
    public decimal? ExpectedAmount { get; set; }

    [StringLength(10)]
    [RegularExpression("^[A-Z]{3,10}$")]
    public string? ExpectedCurrency { get; set; }

    [StringLength(160, MinimumLength = 8)]
    public string? IdempotencyKey { get; set; }

    [StringLength(160)]
    public string? CorrelationId { get; set; }
}
