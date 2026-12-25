namespace UserApi.Core.Models.DTOs;

public class ApiErrorResponse
{
    public string Code { get; set; } = "HTTP_ERROR";
    public string Message { get; set; } = "";
}
