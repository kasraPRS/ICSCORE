using MediatR;

public class GenerateOtpHandler : IRequestHandler<GenerateOtpCommand, string>
{
    private readonly IUserService _userService;

    public GenerateOtpHandler(IUserService userService)
    {
        _userService = userService;
    }

    public async Task<string> Handle(GenerateOtpCommand request, CancellationToken cancellationToken)
    {
        var user = await _userService.EnsureUserByPhoneAsync(request.PhoneNumber);
        return await _userService.GenerateOtpAsync(request.PhoneNumber, user.Id);
    }
}
