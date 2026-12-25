namespace UserApi.Core.DTOs.Fulfillment.Requests;

public class GoodTypeInsertDto
{
    public string Name { get; set; } = "";
    public string ProductCode { get; set; } = "";
    public string Weight { get; set; } = "";
    public string Length { get; set; } = "";
    public string Width { get; set; } = "";
    public string Height { get; set; } = "";
    public string ProductUrl { get; set; } = "";
    public string GoodCategoryId { get; set; } = "";
}