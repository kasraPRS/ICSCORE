using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs;

namespace UserApi.Controllers;

[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[ApiController]
[Route("api/cards")]
public sealed class CardDetailController(ICardDetailService cardDetailService) : ControllerBase
{
    [HttpPost]
    [HttpPost("/api/CardDetail/add")]
    [ProducesResponseType<CardResponseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> AddCard(
        [FromBody] UpsertCardRequestDto request,
        CancellationToken ct)
    {
        var card = await cardDetailService.AddCardAsync(GetUserId(), request, ct);
        return StatusCode(StatusCodes.Status201Created, card);
    }

    [HttpGet]
    [HttpGet("/api/CardDetail/user-cards")]
    [ProducesResponseType<IReadOnlyList<CardResponseDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUserCards(CancellationToken ct) =>
        Ok(await cardDetailService.GetUserCardsAsync(GetUserId(), ct));

    [HttpDelete("{id:int:min(1)}")]
    [HttpDelete("/api/CardDetail/delete/{id:int:min(1)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCard(int id, CancellationToken ct)
    {
        await cardDetailService.DeleteCardAsync(GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPut("{id:int:min(1)}")]
    [HttpPut("/api/CardDetail/edit/{id:int:min(1)}")]
    [ProducesResponseType<CardResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpdateCard(
        int id,
        [FromBody] UpsertCardRequestDto request,
        CancellationToken ct) =>
        Ok(await cardDetailService.UpdateCardAsync(GetUserId(), id, request, ct));

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new BusinessException(AuthErrors.InvalidToken);
}
