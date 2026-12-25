using UserApi.Helper;
using System.Text.Json.Serialization;
public class FulfillmentResponse
{
    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Status { get; set; }
}