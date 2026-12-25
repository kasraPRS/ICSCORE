using MediatR;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs;
using UserApi.Core.Queries;

namespace UserApi.Services
{
    public class CategoryService : ICategoryService
    {
        private readonly IMediator _mediator;

        public CategoryService(IMediator mediator)
        {
            _mediator = mediator;
        }
        public Task<ServiceResponse<CategoryLookUpDto>> GetCreateLookups(bool onlyActivePriceLists = true, bool onlyPremiumBrands = false)
    => _mediator.Send(new GetCategoryLookUpQuery
    {
        OnlyActivePriceLists = onlyActivePriceLists,
        OnlyPremiumBrands = onlyPremiumBrands
    });
    }
}
