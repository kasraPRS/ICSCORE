using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Models.DTOs;

namespace UserApi.Controllers;

[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
[ApiController]
public sealed class ContactController(IContactService contactService) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType<ContactResponseDto>(StatusCodes.Status201Created)]
    public async Task<IActionResult> AddContact(
        [FromBody] CreateContactRequestDto request,
        CancellationToken ct)
    {
        var contact = await contactService.AddContactAsync(GetUserId(), request, ct);
        return StatusCode(StatusCodes.Status201Created, contact);
    }

    [HttpPut("{id:int:min(1)}")]
    [ProducesResponseType<ContactResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateContact(
        int id,
        [FromBody] UpdateContactRequestDto request,
        CancellationToken ct) =>
        Ok(await contactService.UpdateContactAsync(GetUserId(), id, request, ct));

    [HttpDelete("{id:int:min(1)}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteContact(int id, CancellationToken ct)
    {
        await contactService.DeleteContactAsync(GetUserId(), id, ct);
        return NoContent();
    }

    [HttpGet]
    [ProducesResponseType<IReadOnlyList<ContactResponseDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetContacts(CancellationToken ct) =>
        Ok(await contactService.GetContactsAsync(GetUserId(), ct));

    private string GetUserId() =>
        User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new BusinessException(AuthErrors.InvalidToken);
}
