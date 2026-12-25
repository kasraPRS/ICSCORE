namespace UserApi.Core.Models;

public class OtpVerifyResult
{
    public bool IsValid { get; init; }
    public string? ErrorCode { get; init; }
}
