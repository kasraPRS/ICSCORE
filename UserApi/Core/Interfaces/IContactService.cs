using UserApi.Core.Models.DTOs;

public interface IContactService
{
    Task<ContactResponseDto> AddContactAsync(
        string userId,
        CreateContactRequestDto request,
        CancellationToken ct = default);

    Task<ContactResponseDto> UpdateContactAsync(
        string userId,
        int contactId,
        UpdateContactRequestDto request,
        CancellationToken ct = default);

    Task DeleteContactAsync(
        string userId,
        int contactId,
        CancellationToken ct = default);

    Task<IReadOnlyList<ContactResponseDto>> GetContactsAsync(
        string userId,
        CancellationToken ct = default);
}
