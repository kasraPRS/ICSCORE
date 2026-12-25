using MediatR;
using UserApi.Core.Models.DTOs;
using UserApi.Services;

namespace UserApi.Core.Queries
{
    public class GetCategoryLookUpQuery : IRequest<ServiceResponse<CategoryLookUpDto>>
    {
        public bool OnlyActivePriceLists { get; set; } = true;
        public bool OnlyPremiumBrands { get; set; } = false;
    }
}