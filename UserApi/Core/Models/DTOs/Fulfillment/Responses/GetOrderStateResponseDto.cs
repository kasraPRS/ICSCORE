namespace UserApi.Core.DTOs.Fulfillment.Responses;

public class GetOrderStateResponseDto : BaseFulfillmentResponseDto
{
    public OrderStateDto? State { get; set; }
}