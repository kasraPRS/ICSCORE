using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.Models.DTOs;

public sealed class CreateContactRequestDto
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; init; } = "";

    [Required]
    [RegularExpression(@"^09[0-9]{9}$")]
    public string Phone { get; init; } = "";

    [EmailAddress]
    [StringLength(254)]
    public string? Email { get; init; }

    [Required]
    [RegularExpression(@"^[0-9]{16}$")]
    public string DestinationCardNumber { get; init; } = "";
}

public sealed class UpdateContactRequestDto
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; init; } = "";

    [Required]
    [RegularExpression(@"^09[0-9]{9}$")]
    public string Phone { get; init; } = "";

    [EmailAddress]
    [StringLength(254)]
    public string? Email { get; init; }

    [Required]
    [RegularExpression(@"^[0-9]{16}$")]
    public string DestinationCardNumber { get; init; } = "";
}

public sealed record ContactResponseDto(
    int Id,
    string Name,
    string Phone,
    string? Email,
    string MaskedDestinationCardNumber);
