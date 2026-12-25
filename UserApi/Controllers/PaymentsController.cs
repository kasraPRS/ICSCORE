using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Payments;
using UserApi.Core.Models.DTOs.Payments;

namespace UserApi.Controllers;

[ApiController]
[Route("api/v1/payments")]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
public sealed class PaymentsController(IWalletPaymentService payments) : ControllerBase
{
    [HttpGet("{paymentTransactionId:guid}")]
    [ProducesResponseType<PaymentTransactionResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentTransactionResponseDto>> Get(
        Guid paymentTransactionId,
        CancellationToken ct) =>
        Ok(await payments.GetForUserAsync(paymentTransactionId, GetUserId(), ct));

    [HttpPost("{paymentTransactionId:guid}/verify")]
    [ProducesResponseType<PaymentTransactionResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<PaymentTransactionResponseDto>> Verify(
        Guid paymentTransactionId,
        CancellationToken ct) =>
        Ok(await payments.VerifyForUserAsync(paymentTransactionId, GetUserId(), ct));

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new BusinessException(AuthErrors.InvalidToken);
}
