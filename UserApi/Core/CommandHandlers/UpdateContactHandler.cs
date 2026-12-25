// UpdateContactHandler.cs
using MediatR;
using UserApi.Core.Interfaces;
using UserApi.Services;
using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using System.Security.Claims;

public class UpdateContactHandler : IRequestHandler<UpdateContactCommand, ServiceResponse<ContactDto>>
{
    private readonly IContactCommandRepository _contactCommandRepository;
    private readonly IMapper _mapper;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public UpdateContactHandler(
        IContactCommandRepository contactCommandRepository,
        IMapper mapper,
        IHttpContextAccessor httpContextAccessor)
    {
        _contactCommandRepository = contactCommandRepository;
        _mapper = mapper;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<ServiceResponse<ContactDto>> Handle(UpdateContactCommand request, CancellationToken cancellationToken)
    {
        var userId = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return new ServiceResponse<ContactDto> { Success = false, Message = "Invalid token" };

        var contact = await _contactCommandRepository.GetContactByIdAsync(request.ContactId, userId);
        if (contact == null)
        {
            return new ServiceResponse<ContactDto> { Success = false, Message = "Contact not found" };
        }

        contact.Name = request.Name;
        contact.Phone = request.Phone;

        await _contactCommandRepository.UpdateContactAsync(contact);
        var response = _mapper.Map<ContactDto>(contact);

        return new ServiceResponse<ContactDto> { Data = response, Success = true };
    }
}
