using System.Threading.Tasks;
using UserApi.Core.Models.DTOs;
using UserApi.Core.Queries;
using UserApi.Services;

namespace UserApi.Core.Interfaces
{
    public interface ICategoryService
    {
        Task<ServiceResponse<CategoryLookUpDto>> GetCreateLookups(bool onlyActivePriceLists = true, bool onlyPremiumBrands = false);
    }
}
