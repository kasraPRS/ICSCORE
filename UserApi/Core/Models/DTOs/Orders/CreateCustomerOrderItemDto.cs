namespace UserApi.Core.DTOs.Orders;

public class CreateCustomerOrderItemDto
{
    public int ProductId { get; set; }
    public decimal Count { get; set; }
    public decimal OrderItemValue { get; set; }
    public decimal? CodValue { get; set; }
}
