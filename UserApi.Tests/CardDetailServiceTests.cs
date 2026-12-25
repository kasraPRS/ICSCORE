using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Data;
using UserApi.Services;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class CardDetailServiceTests
{
    private readonly PostgresFixture _fixture;

    public CardDetailServiceTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task AddCardAsync_ValidCard_NormalizesAndReturnsSafeContract()
    {
        await using var db = _fixture.CreateDbContext();
        await SeedCardReferenceDataAsync(db, "card-user-add", "771001", "Bank Add");
        var service = new CardDetailService(db, new TestCardFingerprintService());

        var result = await service.AddCardAsync("card-user-add", new UpsertCardRequestDto
        {
            CardNumber = "7710-0112-3456-7890",
            ExpirationDate = "12/30"
        });

        Assert.Equal("771001******7890", result.MaskedCardNumber);
        Assert.Equal("Bank Add", result.BankName);
        Assert.True(result.Id > 0);

        var saved = await db.CardDetails.AsNoTracking().SingleAsync(x => x.UserId == "card-user-add");
        Assert.Equal("771001", saved.Bin);
        Assert.Equal("7890", saved.LastFour);
        Assert.DoesNotContain("7710011234567890", saved.Fingerprint);

        var json = JsonSerializer.Serialize(
            result,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.DoesNotContain("\"cardNumber\":", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("cvv", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AddCardAsync_DuplicateNormalizedCard_IsRejectedByUniqueConstraint()
    {
        await using var db = _fixture.CreateDbContext();
        await SeedCardReferenceDataAsync(db, "card-user-duplicate", "771002", "Bank Duplicate");
        var bankId = await db.Banks
            .Where(x => x.Name == "Bank Duplicate")
            .Select(x => x.Id)
            .SingleAsync();
        db.CardDetails.Add(new CardDetail
        {
            UserId = "card-user-duplicate",
            Bin = "771002",
            LastFour = "7890",
            Fingerprint = new TestCardFingerprintService().Compute("7710021234567890"),
            ExpirationDate = "12/30",
            BankId = bankId
        });
        await db.SaveChangesAsync();
        var service = new CardDetailService(db, new TestCardFingerprintService());

        var exception = await Assert.ThrowsAsync<BusinessException>(() =>
            service.AddCardAsync("card-user-duplicate", new UpsertCardRequestDto
            {
                CardNumber = "771002 123456 7890",
                ExpirationDate = "12/30"
            }));

        Assert.Equal(CardErrors.AlreadyExists.Code, exception.Code);
        Assert.Equal(1, await db.CardDetails.CountAsync(x => x.UserId == "card-user-duplicate"));
    }

    [Fact]
    public async Task GetUserCardsAsync_UsesSafeProjectionAndIncludesStableId()
    {
        await using var db = _fixture.CreateDbContext();
        await SeedCardReferenceDataAsync(db, "card-user-list", "771003", "Bank List");
        var bankId = await db.Banks
            .Where(x => x.Name == "Bank List")
            .Select(x => x.Id)
            .SingleAsync();
        db.CardDetails.Add(new CardDetail
        {
            UserId = "card-user-list",
            Bin = "771003",
            LastFour = "7890",
            Fingerprint = new TestCardFingerprintService().Compute("7710031234567890"),
            ExpirationDate = "12/30",
            BankId = bankId
        });
        await db.SaveChangesAsync();
        var service = new CardDetailService(db, new TestCardFingerprintService());

        var result = await service.GetUserCardsAsync("card-user-list");

        var card = Assert.Single(result);
        Assert.Equal("771003******7890", card.MaskedCardNumber);
        Assert.Equal("Bank List", card.BankName);
        Assert.True(card.Id > 0);
    }

    [Fact]
    public async Task UpdateCardAsync_OtherUsersCard_UsesNonDisclosingNotFound()
    {
        await using var db = _fixture.CreateDbContext();
        await SeedCardReferenceDataAsync(db, "card-owner", "771004", "Bank Ownership", "other-card-user");
        var bankId = await db.Banks
            .Where(x => x.Name == "Bank Ownership")
            .Select(x => x.Id)
            .SingleAsync();
        db.CardDetails.Add(new CardDetail
        {
            UserId = "card-owner",
            Bin = "771004",
            LastFour = "7890",
            Fingerprint = new TestCardFingerprintService().Compute("7710041234567890"),
            ExpirationDate = "12/30",
            BankId = bankId
        });
        await db.SaveChangesAsync();
        var cardId = await db.CardDetails
            .Where(x => x.UserId == "card-owner")
            .Select(x => x.Id)
            .SingleAsync();
        var service = new CardDetailService(db, new TestCardFingerprintService());

        var exception = await Assert.ThrowsAsync<BusinessException>(() =>
            service.UpdateCardAsync("other-card-user", cardId, new UpsertCardRequestDto
            {
                CardNumber = "7710040000000000",
                ExpirationDate = "01/31"
            }));

        Assert.Equal(CardErrors.NotFound.Code, exception.Code);
    }

    [Fact]
    public async Task DeleteCardAsync_OtherUsersCard_UsesNonDisclosingNotFound()
    {
        await using var db = _fixture.CreateDbContext();
        await SeedCardReferenceDataAsync(db, "delete-card-owner", "771006", "Bank Delete", "delete-card-attacker");
        var bankId = await db.Banks
            .Where(x => x.Name == "Bank Delete")
            .Select(x => x.Id)
            .SingleAsync();
        db.CardDetails.Add(new CardDetail
        {
            UserId = "delete-card-owner",
            Bin = "771006",
            LastFour = "7890",
            Fingerprint = new TestCardFingerprintService().Compute("7710061234567890"),
            ExpirationDate = "12/30",
            BankId = bankId
        });
        await db.SaveChangesAsync();
        var cardId = await db.CardDetails
            .Where(x => x.UserId == "delete-card-owner")
            .Select(x => x.Id)
            .SingleAsync();
        var service = new CardDetailService(db, new TestCardFingerprintService());

        var exception = await Assert.ThrowsAsync<BusinessException>(() =>
            service.DeleteCardAsync("delete-card-attacker", cardId));

        Assert.Equal(CardErrors.NotFound.Code, exception.Code);
        Assert.True(await db.CardDetails.AnyAsync(x => x.Id == cardId));
    }

    [Fact]
    public async Task CardSchema_DoesNotContainCvvOrShadowContactForeignKey()
    {
        await using var db = _fixture.CreateDbContext();

        var forbiddenColumns = await db.Database.SqlQueryRaw<string>(
                """
                SELECT "column_name" AS "Value"
                FROM information_schema.columns
                WHERE table_schema = 'public'
                  AND table_name = 'CardDetails'
                  AND "column_name" IN ('CVV2', 'ContactId', 'CardNumber')
                """)
            .ToListAsync();

        Assert.Empty(forbiddenColumns);

        var forbiddenContactColumns = await db.Database.SqlQueryRaw<string>(
                """
                SELECT "column_name" AS "Value"
                FROM information_schema.columns
                WHERE table_schema = 'public'
                  AND table_name = 'Contacts'
                  AND "column_name" = 'DestinationCardNumber'
                """)
            .ToListAsync();

        Assert.Empty(forbiddenContactColumns);
    }

    [Fact]
    public void EfModel_DoesNotContainShadowForeignKeys()
    {
        using var db = _fixture.CreateDbContext();

        var shadowForeignKeys = db.Model
            .GetEntityTypes()
            .SelectMany(entity => entity.GetForeignKeys())
            .SelectMany(foreignKey => foreignKey.Properties)
            .Where(property => property.IsShadowProperty())
            .Select(property => $"{property.DeclaringType.DisplayName()}.{property.Name}")
            .Distinct(StringComparer.Ordinal)
            .OrderBy(value => value)
            .ToList();

        Assert.Empty(shadowForeignKeys);
    }

    private static async Task SeedCardReferenceDataAsync(
        ApiDbContext db,
        string userId,
        string prefix,
        string bankName,
        string? secondUserId = null)
    {
        var userIds = new[] { userId, secondUserId }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        await db.CardDetails.Where(x => userIds.Contains(x.UserId)).ExecuteDeleteAsync();
        await db.Users.Where(x => userIds.Contains(x.Id)).ExecuteDeleteAsync();
        await db.CardPrefixes.Where(x => x.Prefix == prefix).ExecuteDeleteAsync();
        await db.Banks.Where(x => x.Name == bankName).ExecuteDeleteAsync();

        foreach (var id in userIds)
        {
            db.Users.Add(new ApplicationUser
            {
                Id = id!,
                UserName = $"{id}@example.com",
                Email = $"{id}@example.com",
                PhoneNumber = "09120000000"
            });
        }

        var bank = new Bank { Name = bankName, SwiftCode = bankName.Replace(" ", "") };
        db.Banks.Add(bank);
        await db.SaveChangesAsync();

        db.CardPrefixes.Add(new CardPrefix
        {
            Prefix = prefix,
            BankId = bank.Id,
            BankName = bankName
        });
        await db.SaveChangesAsync();
    }
}
