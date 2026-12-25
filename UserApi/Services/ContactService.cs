using Microsoft.EntityFrameworkCore;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs;
using UserApi.Data;

public sealed class ContactService(
    ApiDbContext db,
    ICardFingerprintService fingerprints) : IContactService
{
    public async Task<ContactResponseDto> AddContactAsync(
        string userId,
        CreateContactRequestDto request,
        CancellationToken ct = default)
    {
        var contact = new Contact
        {
            UserId = userId,
            Name = request.Name.Trim(),
            Phone = request.Phone.Trim(),
            Mail = request.Email?.Trim() ?? "",
            DestinationCardBin = request.DestinationCardNumber.Trim()[..6],
            DestinationCardLastFour = request.DestinationCardNumber.Trim()[^4..],
            DestinationCardFingerprint = fingerprints.Compute(request.DestinationCardNumber.Trim()),
            DestinationCardFingerprintVersion = 1
        };

        db.Contacts.Add(contact);
        await db.SaveChangesAsync(ct);
        return Map(contact);
    }

    public async Task<ContactResponseDto> UpdateContactAsync(
        string userId,
        int contactId,
        UpdateContactRequestDto request,
        CancellationToken ct = default)
    {
        var contact = await db.Contacts.FirstOrDefaultAsync(
            candidate => candidate.Id == contactId && candidate.UserId == userId,
            ct);

        if (contact is null)
            throw new BusinessException(ContactErrors.NotFound);

        contact.Name = request.Name.Trim();
        contact.Phone = request.Phone.Trim();
        contact.Mail = request.Email?.Trim() ?? "";
        var destinationCardNumber = request.DestinationCardNumber.Trim();
        contact.DestinationCardBin = destinationCardNumber[..6];
        contact.DestinationCardLastFour = destinationCardNumber[^4..];
        contact.DestinationCardFingerprint = fingerprints.Compute(destinationCardNumber);
        contact.DestinationCardFingerprintVersion = 1;
        await db.SaveChangesAsync(ct);

        return Map(contact);
    }

    public async Task DeleteContactAsync(
        string userId,
        int contactId,
        CancellationToken ct = default)
    {
        var deleted = await db.Contacts
            .Where(contact => contact.Id == contactId && contact.UserId == userId)
            .ExecuteDeleteAsync(ct);

        if (deleted == 0)
            throw new BusinessException(ContactErrors.NotFound);
    }

    public async Task<IReadOnlyList<ContactResponseDto>> GetContactsAsync(
        string userId,
        CancellationToken ct = default)
    {
        var contacts = await db.Contacts
            .AsNoTracking()
            .Where(contact => contact.UserId == userId)
            .OrderBy(contact => contact.Name)
            .ThenBy(contact => contact.Id)
            .Select(contact => new
            {
                contact.Id,
                contact.Name,
                contact.Phone,
                contact.Mail,
                contact.DestinationCardBin,
                contact.DestinationCardLastFour
            })
            .ToListAsync(ct);

        return contacts
            .Select(contact => new ContactResponseDto(
                contact.Id,
                contact.Name,
                contact.Phone,
                string.IsNullOrWhiteSpace(contact.Mail) ? null : contact.Mail,
                MaskCardNumber(contact.DestinationCardBin, contact.DestinationCardLastFour)))
            .ToList();
    }

    private static ContactResponseDto Map(Contact contact) =>
        new(
            contact.Id,
            contact.Name,
            contact.Phone,
            string.IsNullOrWhiteSpace(contact.Mail) ? null : contact.Mail,
            MaskCardNumber(contact.DestinationCardBin, contact.DestinationCardLastFour));

    private static string MaskCardNumber(string bin, string lastFour) =>
        bin.Length == 6 && lastFour.Length == 4
            ? $"{bin}******{lastFour}"
            : "****";
}
