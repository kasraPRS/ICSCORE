namespace UserApi.Configurations.Options;

public class FulfillmentOptions
{
    public string BaseUrl { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";

    public string DefaultGoodCategoryId { get; set; } = "18";

    public bool UseMock { get; set; } = false;
}