using MediatR;
using UserApi.Core.Models.DTOs;
using UserApi.Services;

namespace UserApi.Core.Queries
{
    public class GetCategoryLookUpHandler
        : IRequestHandler<GetCategoryLookUpQuery, ServiceResponse<CategoryLookUpDto>>
    {
        public Task<ServiceResponse<CategoryLookUpDto>> Handle(
            GetCategoryLookUpQuery request,
            CancellationToken cancellationToken)
        {
            // منطق واکشی داده‌ها از دیتابیس یا هر منبع دیگر
            var result = new CategoryLookUpDto
            {
                // مثال
            };

            return Task.FromResult(new ServiceResponse<CategoryLookUpDto>
            {
                Data = result,
                Success = true
            });
        }
    }
}
