using System.Net;

namespace UserApi.Services.Icsco;

public sealed class IcscoProviderException(HttpStatusCode statusCode, string responseBody, string? correlationId)
    : HttpRequestException($"ICSCO returned HTTP {(int)statusCode} ({statusCode}).", null, statusCode)
{
    public string ResponseBody { get; } = responseBody;
    public string? CorrelationId { get; } = correlationId;
}
