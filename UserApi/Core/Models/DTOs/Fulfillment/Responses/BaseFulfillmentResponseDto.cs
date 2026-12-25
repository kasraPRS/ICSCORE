using System.Text.Json.Serialization;
using UserApi.Helper;

namespace UserApi.Core.DTOs.Fulfillment.Responses;

public class BaseFulfillmentResponseDto
{
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Status { get; set; }

    public string? Message { get; set; }

    public string? PersianMessage { get; set; }

    [JsonIgnore]
    public bool IsSuccess => Status == "0";
}