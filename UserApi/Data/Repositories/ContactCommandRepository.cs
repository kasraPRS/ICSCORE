// ContactCommandRepository.cs
using UserApi.Core.Interfaces;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UserApi.Data;

public class ContactCommandRepository : IContactCommandRepository
{
    private readonly ApiDbContext _context;

    public ContactCommandRepository(ApiDbContext context)
    {
        _context = context;
    }

    public async Task AddContactAsync(Contact contact)
    {
        await _context.Contacts.AddAsync(contact);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateContactAsync(Contact contact)
    {
        _context.Contacts.Update(contact);
        await _context.SaveChangesAsync();
    }

    public async Task<bool> DeleteContactAsync(int contactId, string userId)
    {
        var deleted = await _context.Contacts
            .Where(contact => contact.Id == contactId && contact.UserId == userId)
            .ExecuteDeleteAsync();
        return deleted == 1;
    }

    public async Task<Contact?> GetContactByIdAsync(int contactId, string userId)
    {
        return await _context.Contacts
            .FirstOrDefaultAsync(contact => contact.Id == contactId && contact.UserId == userId);
    }
}
