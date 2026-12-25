// IContactCommandRepository.cs
using System.Threading.Tasks;

public interface IContactCommandRepository
{
    Task AddContactAsync(Contact contact);
    Task UpdateContactAsync(Contact contact);
    Task<bool> DeleteContactAsync(int contactId, string userId);
    Task<Contact?> GetContactByIdAsync(int contactId, string userId);
}
