using System.Text.Json.Serialization;
using UserApi.Helper;

namespace UserApi.Core.DTOs.Fulfillment.Responses;

public class TokenResponseDto
{
    public string? Token { get; set; }

    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? ExpirationMinutes { get; set; }
}