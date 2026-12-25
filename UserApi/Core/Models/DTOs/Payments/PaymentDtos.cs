using System.ComponentModel.DataAnnotations;
using UserApi.Core.Models.Payments;

namespace UserApi.Core.Models.DTOs.Payments;

public sealed record PaymentTransactionResponseDto(
    Guid PaymentTransactionId,
    Guid PaymentIntentId,
    Guid PaymentAttemptId,
    int OrderId,
    string Method,
    PaymentTransactionStatus Status,
    decimal Amount,
    decimal RefundedAmount,
    string Currency,
    string ProviderReference,
    DateTime CreatedAtUtc,
    DateTime? VerifiedAtUtc);

public sealed class CompleteWalletRefundRequestDto
{
    [Required]
    [StringLength(160, MinimumLength = 8)]
    public string IdempotencyKey { get; init; } = "";

    [StringLength(160)]
    public string? ExternalReference { get; init; }
}

public sealed record WalletSummaryResponseDto(
    string WalletId,
    decimal Balance,
    string Currency);

public sealed record WalletLedgerEntryResponseDto(
    long Id,
    WalletLedgerDirection Direction,
    decimal Amount,
    decimal BalanceAfter,
    string Currency,
    string EntryType,
    string ReferenceType,
    string ReferenceId,
    DateTime CreatedAtUtc);

public sealed record WalletLedgerPageResponseDto(
    IReadOnlyList<WalletLedgerEntryResponseDto> Items,
    int Page,
    int PageSize,
    long TotalItems,
    int TotalPages,
    bool HasNextPage,
    bool HasPreviousPage);
