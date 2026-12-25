using System.Collections.Generic;
using System.Threading.Tasks;

namespace UserApi.Core.Repositories
{
    public interface IContactRepository
    {
        Task<Contact> AddContactAsync(Contact contact);
    }
}
