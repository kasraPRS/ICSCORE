
using MediatR;
using UserApi.Core.Interfaces;
using UserApi.Services;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Claims;

public class DeleteContactHandler : IRequestHandler<DeleteContactCommand, ServiceResponse<bool>>
{
    private readonly IContactCommandRepository _contactCommandRepository;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public DeleteContactHandler(
        IContactCommandRepository contactCommandRepository,
        IHttpContextAccessor httpContextAccessor)
    {
        _contactCommandRepository = contactCommandRepository;
        _httpContextAccessor = httpContextAccessor;
    }

    public async Task<ServiceResponse<bool>> Handle(DeleteContactCommand request, CancellationToken cancellationToken)
    {
        var userId = _httpContextAccessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
            return new ServiceResponse<bool> { Success = false, Message = "Invalid token" };

        if (!await _contactCommandRepository.DeleteContactAsync(request.ContactId, userId))
        {
            return new ServiceResponse<bool> { Success = false, Message = "Contact not found" };
        }

        return new ServiceResponse<bool> { Data = true, Success = true };
    }
}
