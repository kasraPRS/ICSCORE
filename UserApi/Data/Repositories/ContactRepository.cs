using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UserApi.Core.Models;
using UserApi.Core.Repositories;

namespace UserApi.Data.Repositories
{
    public class ContactRepository : IContactRepository
    {
        private readonly ApiDbContext _context;

        public ContactRepository(ApiDbContext context)
        {
            _context = context;
        }

        public async Task<Contact> AddContactAsync(Contact contact)
        {
            _context.Contacts.Add(contact);
            await _context.SaveChangesAsync();
            return contact;
        }

    }
}
