using System.ComponentModel.DataAnnotations;

namespace UserApi.Core.Models.DTOs;

public sealed class UpsertCardRequestDto
{
    [Required]
    [StringLength(32, MinimumLength = 16)]
    [RegularExpression(
        @"^[0-9 -]+$",
        ErrorMessage = "Card number may contain only digits, spaces, and hyphens.")]
    public string CardNumber { get; init; } = "";

    [Required]
    [RegularExpression(
        @"^(0[1-9]|1[0-2])/\d{2}$",
        ErrorMessage = "Expiration date must use MM/YY format.")]
    public string ExpirationDate { get; init; } = "";
}

public sealed record CardResponseDto(
    int Id,
    string MaskedCardNumber,
    string ExpirationDate,
    int BankId,
    string BankName);
