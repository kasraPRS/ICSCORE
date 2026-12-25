using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Services.Icsco;

namespace UserApi.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/integrations/icsco/webhooks")]
public sealed class IcscoWebhookController(IcscoWebhookReceiver receiver) : ControllerBase
{
    private const int MaximumPayloadBytes = 256 * 1024;

    [HttpPost]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        if (Request.ContentLength is > MaximumPayloadBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge);

        using var body = new StreamReader(Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false,
            bufferSize: 4096, leaveOpen: true);
        var payload = await body.ReadToEndAsync(cancellationToken);
        if (Encoding.UTF8.GetByteCount(payload) > MaximumPayloadBytes)
            return StatusCode(StatusCodes.Status413PayloadTooLarge);

        var receipt = await receiver.ReceiveAsync(new IcscoWebhookRequest(
            Request.Headers["X-ICSCO-Event-Id"].ToString(),
            Request.Headers["X-ICSCO-Event-Type"].ToString(),
            Request.Headers["X-ICSCO-Timestamp"].ToString(),
            Request.Headers["X-ICSCO-Signature"].ToString(),
            payload,
            Request.Headers["X-Correlation-ID"].ToString()), cancellationToken);

        return receipt switch
        {
            IcscoWebhookReceipt.Accepted or IcscoWebhookReceipt.Duplicate => NoContent(),
            IcscoWebhookReceipt.Invalid => Unauthorized(),
            _ => NotFound()
        };
    }
}
