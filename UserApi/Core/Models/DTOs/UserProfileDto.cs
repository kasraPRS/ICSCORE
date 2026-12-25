namespace UserApi.Core.Models.DTOs;

public class UserProfileDto
{
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public string? Email { get; set; }
    public string? ReferralCode { get; set; }
}
