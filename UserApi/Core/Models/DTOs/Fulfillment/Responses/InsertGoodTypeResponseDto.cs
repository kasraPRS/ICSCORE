namespace UserApi.Core.DTOs.Fulfillment.Responses;

public class InsertGoodTypeResponseDto : BaseFulfillmentResponseDto
{
    public GoodTypeDto? GoodType { get; set; }
}