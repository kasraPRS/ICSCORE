using Microsoft.EntityFrameworkCore;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;

namespace UserApi.Tests;

[Collection(nameof(PostgresCollection))]
public sealed class ContactOwnershipTests
{
    private readonly PostgresFixture _fixture;

    public ContactOwnershipTests(PostgresFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task GetContactsAsync_ReturnsOnlyOwnersContactsAndMasksCardNumber()
    {
        await using var db = _fixture.CreateDbContext();
        var ownerId = $"contact-owner-{Guid.NewGuid():N}";
        var otherId = $"contact-other-{Guid.NewGuid():N}";
        await SeedUsersAsync(db, ownerId, otherId);
        db.Contacts.AddRange(
            CreateContact(ownerId, "Owner", "6037991234567890"),
            CreateContact(otherId, "Other", "6037999999997890"));
        await db.SaveChangesAsync();
        var service = new ContactService(db, new TestCardFingerprintService());

        var result = await service.GetContactsAsync(ownerId);

        var contact = Assert.Single(result);
        Assert.Equal("Owner", contact.Name);
        Assert.Equal("603799******7890", contact.MaskedDestinationCardNumber);
    }

    [Fact]
    public async Task UpdateContactAsync_OtherUsersContact_ReturnsNonDisclosingNotFound()
    {
        await using var db = _fixture.CreateDbContext();
        var ownerId = $"contact-update-owner-{Guid.NewGuid():N}";
        var attackerId = $"contact-update-attacker-{Guid.NewGuid():N}";
        await SeedUsersAsync(db, ownerId, attackerId);
        var contact = CreateContact(ownerId, "Original", "6037991234567890");
        db.Contacts.Add(contact);
        await db.SaveChangesAsync();
        var service = new ContactService(db, new TestCardFingerprintService());

        var exception = await Assert.ThrowsAsync<BusinessException>(() =>
            service.UpdateContactAsync(attackerId, contact.Id, new UpdateContactRequestDto
            {
                Name = "Changed",
                Phone = "09120000000",
                Email = "changed@example.com",
                DestinationCardNumber = "6037990000000000"
            }));

        Assert.Equal(ContactErrors.NotFound.Code, exception.Code);
        Assert.Equal(
            "Original",
            await db.Contacts
                .AsNoTracking()
                .Where(candidate => candidate.Id == contact.Id)
                .Select(candidate => candidate.Name)
                .SingleAsync());
    }

    [Fact]
    public async Task DeleteContactAsync_OtherUsersContact_DoesNotDelete()
    {
        await using var db = _fixture.CreateDbContext();
        var ownerId = $"contact-delete-owner-{Guid.NewGuid():N}";
        var attackerId = $"contact-delete-attacker-{Guid.NewGuid():N}";
        await SeedUsersAsync(db, ownerId, attackerId);
        var contact = CreateContact(ownerId, "Protected", "6037991234567890");
        db.Contacts.Add(contact);
        await db.SaveChangesAsync();
        var service = new ContactService(db, new TestCardFingerprintService());

        var exception = await Assert.ThrowsAsync<BusinessException>(() =>
            service.DeleteContactAsync(attackerId, contact.Id));

        Assert.Equal(ContactErrors.NotFound.Code, exception.Code);
        Assert.True(await db.Contacts.AnyAsync(candidate => candidate.Id == contact.Id));
    }

    private static Contact CreateContact(string userId, string name, string cardNumber) =>
        new()
        {
            UserId = userId,
            Name = name,
            Phone = "09120000000",
            Mail = $"{name.ToLowerInvariant()}@example.com",
            DestinationCardBin = cardNumber[..6],
            DestinationCardLastFour = cardNumber[^4..],
            DestinationCardFingerprint = new TestCardFingerprintService().Compute(cardNumber)
        };

    private static async Task SeedUsersAsync(
        UserApi.Data.ApiDbContext db,
        params string[] userIds)
    {
        foreach (var id in userIds)
        {
            db.Users.Add(new ApplicationUser
            {
                Id = id,
                UserName = $"{id}@example.com",
                Email = $"{id}@example.com",
                PhoneNumber = "09120000000"
            });
        }

        await db.SaveChangesAsync();
    }
}
