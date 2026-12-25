using UserApi.Core.Models.DTOs;
using UserApi.Services;

namespace UserApi.Core.Interfaces
{
    public interface IUserAddressService
    {
        Task<ServiceResponse<UserAddressDto>> AddAddressAsync(string userId, UserAddressDto dto);
        Task<ServiceResponse<IEnumerable<UserAddressDto>>> GetUserAddressesAsync(string userId);
        Task<ServiceResponse<UserAddressDto>> UpdateAddressAsync(string userId, int addressId, UserAddressDto dto);
        Task<ServiceResponse<bool>> DeleteAddressAsync(string userId, int addressId);
        Task<ServiceResponse<UserAddressDto>> SetDefaultAddressAsync(string userId, int addressId);
    }
}
