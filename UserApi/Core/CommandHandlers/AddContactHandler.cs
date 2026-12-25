using AutoMapper;
using MediatR;
using UserApi.Core.Repositories;
using UserApi.Services;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;

public class AddContactHandler : IRequestHandler<AddContactCommand, ServiceResponse<ContactDto>>
{
    private readonly IContactRepository _contactRepository;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly UserApi.Core.Interfaces.ICardFingerprintService _fingerprints;

    // افزودن IHttpContextAccessor به constructor
    public AddContactHandler(
        IContactRepository contactRepository,
        IHttpContextAccessor httpContextAccessor,
        UserApi.Core.Interfaces.ICardFingerprintService fingerprints)
    {
        _contactRepository = contactRepository;
        _httpContextAccessor = httpContextAccessor;
        _fingerprints = fingerprints;
    }

    public async Task<ServiceResponse<ContactDto>> Handle(AddContactCommand request, CancellationToken cancellationToken)
    {
        // استخراج userId از توکن JWT
        var userId = _httpContextAccessor.HttpContext?.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (string.IsNullOrEmpty(userId))
        {
            return new ServiceResponse<ContactDto>
            {
                Success = false,
                Message = "User ID not found in token."
            };
        }

        var cardNumber = new string((request.DestinationCardNumber ?? "").Where(char.IsDigit).ToArray());
        if (cardNumber.Length != 16)
        {
            return new ServiceResponse<ContactDto>
            {
                Success = false,
                Message = "Destination card number is invalid."
            };
        }

        var contact = new Contact
        {
            Name = request.Name.Trim(),
            Phone = request.Phone.Trim(),
            Mail = request.Mail.Trim(),
            DestinationCardBin = cardNumber[..6],
            DestinationCardLastFour = cardNumber[^4..],
            DestinationCardFingerprint = _fingerprints.Compute(cardNumber),
            DestinationCardFingerprintVersion = 1,
            UserId = userId
        };

        // افزودن contact به repository
        await _contactRepository.AddContactAsync(contact);

        var contactDto = new ContactDto
        {
            Id = contact.Id,
            Name = contact.Name,
            Phone = contact.Phone,
            Mail = contact.Mail,
            DestinationCardNumber = $"{contact.DestinationCardBin}******{contact.DestinationCardLastFour}"
        };

        // بازگشت موفقیت همراه با ContactDto
        return new ServiceResponse<ContactDto>
        {
            Success = true,
            Data = contactDto
        };
    }
}
