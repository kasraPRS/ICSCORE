using System.Text.Json.Serialization;
using UserApi.Helper;

namespace UserApi.Core.DTOs.Fulfillment.Responses;

public class GoodTypeDto
{
    public string? Name { get; set; }

    public string? ProductCode { get; set; }

    public string? ProductWarehouseCode { get; set; }

    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Weight { get; set; }

    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Length { get; set; }

    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Width { get; set; }

    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Height { get; set; }

    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? HasSerial { get; set; }

    [JsonConverter(typeof(FlexibleStringJsonConverter))]
    public string? Stock { get; set; }

    public string? GoodCategoryName { get; set; }
}