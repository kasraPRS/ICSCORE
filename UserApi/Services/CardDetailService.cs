using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Data;

namespace UserApi.Services;

public sealed partial class CardDetailService(
    ApiDbContext db,
    ICardFingerprintService fingerprints) : ICardDetailService
{
    public async Task<CardResponseDto> AddCardAsync(
        string userId,
        UpsertCardRequestDto request,
        CancellationToken ct = default)
    {
        var normalizedCardNumber = NormalizeAndValidateCardNumber(request.CardNumber);
        var expirationDate = NormalizeAndValidateExpirationDate(request.ExpirationDate);
        var bank = await FindBankAsync(normalizedCardNumber, ct);

        var card = new CardDetail
        {
            Bin = normalizedCardNumber[..6],
            LastFour = normalizedCardNumber[^4..],
            Fingerprint = fingerprints.Compute(normalizedCardNumber),
            FingerprintVersion = 1,
            ExpirationDate = expirationDate,
            BankId = bank.Id,
            UserId = userId
        };

        db.CardDetails.Add(card);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new BusinessException(CardErrors.AlreadyExists);
        }

        return new CardResponseDto(
            card.Id,
            MaskCardNumber(card.Bin, card.LastFour),
            card.ExpirationDate,
            bank.Id,
            bank.Name);
    }

    public async Task<IReadOnlyList<CardResponseDto>> GetUserCardsAsync(
        string userId,
        CancellationToken ct = default)
    {
        var cards = await db.CardDetails
            .AsNoTracking()
            .Where(card => card.UserId == userId)
            .OrderBy(card => card.Id)
            .Select(card => new
            {
                card.Id,
                card.Bin,
                card.LastFour,
                card.ExpirationDate,
                card.BankId,
                card.Bank.Name
            })
            .ToListAsync(ct);

        return cards
            .Select(card => new CardResponseDto(
                card.Id,
                MaskCardNumber(card.Bin, card.LastFour),
                card.ExpirationDate,
                card.BankId,
                card.Name))
            .ToList();
    }

    public async Task DeleteCardAsync(
        string userId,
        int cardId,
        CancellationToken ct = default)
    {
        var deleted = await db.CardDetails
            .Where(card => card.Id == cardId && card.UserId == userId)
            .ExecuteDeleteAsync(ct);

        if (deleted == 0)
            throw new BusinessException(CardErrors.NotFound);
    }

    public async Task<CardResponseDto> UpdateCardAsync(
        string userId,
        int cardId,
        UpsertCardRequestDto request,
        CancellationToken ct = default)
    {
        var normalizedCardNumber = NormalizeAndValidateCardNumber(request.CardNumber);
        var expirationDate = NormalizeAndValidateExpirationDate(request.ExpirationDate);
        var bank = await FindBankAsync(normalizedCardNumber, ct);

        var card = await db.CardDetails
            .FirstOrDefaultAsync(
                candidate => candidate.Id == cardId && candidate.UserId == userId,
                ct);

        if (card is null)
            throw new BusinessException(CardErrors.NotFound);

        card.Bin = normalizedCardNumber[..6];
        card.LastFour = normalizedCardNumber[^4..];
        card.Fingerprint = fingerprints.Compute(normalizedCardNumber);
        card.FingerprintVersion = 1;
        card.ExpirationDate = expirationDate;
        card.BankId = bank.Id;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            throw new BusinessException(CardErrors.AlreadyExists);
        }

        return new CardResponseDto(
            card.Id,
            MaskCardNumber(card.Bin, card.LastFour),
            card.ExpirationDate,
            bank.Id,
            bank.Name);
    }

    private async Task<BankReference> FindBankAsync(string normalizedCardNumber, CancellationToken ct)
    {
        var prefix = normalizedCardNumber[..6];
        var bank = await db.CardPrefixes
            .AsNoTracking()
            .Where(candidate => candidate.Prefix == prefix)
            .Select(candidate => new BankReference(candidate.BankId, candidate.Bank.Name))
            .SingleOrDefaultAsync(ct);

        return bank ?? throw new BusinessException(CardErrors.BankPrefixNotFound);
    }

    private static string NormalizeAndValidateCardNumber(string? cardNumber)
    {
        var normalized = string.IsNullOrWhiteSpace(cardNumber)
            ? ""
            : new string(cardNumber.Where(char.IsDigit).ToArray());

        if (normalized.Length != 16)
            throw new BusinessException(CardErrors.InvalidNumber);

        return normalized;
    }

    private static string NormalizeAndValidateExpirationDate(string? expirationDate)
    {
        var normalized = expirationDate?.Trim() ?? "";
        if (!ExpirationDatePattern().IsMatch(normalized))
            throw new BusinessException(CardErrors.InvalidExpirationDate);

        return normalized;
    }

    private static bool IsUniqueViolation(DbUpdateException exception) =>
        exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation,
            ConstraintName: "UX_CardDetails_UserId_Fingerprint"
        };

    private static string MaskCardNumber(string bin, string lastFour) =>
        $"{bin}******{lastFour}";

    [GeneratedRegex(@"^(0[1-9]|1[0-2])/\d{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex ExpirationDatePattern();

    private sealed record BankReference(int Id, string Name);
}
