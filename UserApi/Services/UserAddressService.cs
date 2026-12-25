using Microsoft.EntityFrameworkCore;
using UserApi.Core.Interfaces;
using UserApi.Core.Models;
using UserApi.Core.Models.DTOs;
using UserApi.Data;

namespace UserApi.Services
{
    public class UserAddressService : IUserAddressService
    {
        private readonly ApiDbContext _context;

        public UserAddressService(ApiDbContext context)
        {
            _context = context;
        }

        public async Task<ServiceResponse<UserAddressDto>> AddAddressAsync(string userId, UserAddressDto dto)
        {
            var validation = ValidateAddress(dto);
            if (validation != null)
                return validation;

            if (dto.IsDefault)
                await ClearDefaultAddressesAsync(userId);

            var address = MapToEntity(dto, userId);
            await _context.UserAddresses.AddAsync(address);
            await _context.SaveChangesAsync();

            return new ServiceResponse<UserAddressDto>
            {
                Success = true,
                Message = "Address added successfully.",
                Data = MapToDto(address)
            };
        }

        public async Task<ServiceResponse<IEnumerable<UserAddressDto>>> GetUserAddressesAsync(string userId)
        {
            var addresses = await _context.UserAddresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.IsDefault)
                .ThenByDescending(a => a.CreatedAt)
                .ToListAsync();

            return new ServiceResponse<IEnumerable<UserAddressDto>>
            {
                Success = true,
                Data = addresses.Select(MapToDto)
            };
        }

        public async Task<ServiceResponse<UserAddressDto>> UpdateAddressAsync(string userId, int addressId, UserAddressDto dto)
        {
            var validation = ValidateAddress(dto);
            if (validation != null)
                return validation;

            var address = await _context.UserAddresses
                .FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);

            if (address == null)
                return new ServiceResponse<UserAddressDto> { Message = "Address not found." };

            if (dto.IsDefault && !address.IsDefault)
                await ClearDefaultAddressesAsync(userId);

            address.Title = dto.Title?.Trim() ?? "";
            address.ReceiverName = dto.ReceiverName.Trim();
            address.ReceiverLastName = dto.ReceiverLastName.Trim();
            address.ReceiverCellNumber = dto.ReceiverCellNumber.Trim();
            address.ReceiverAddress = dto.ReceiverAddress.Trim();
            address.ReceiverPlate = dto.ReceiverPlate?.Trim();
            address.ReceiverFloor = dto.ReceiverFloor?.Trim();
            address.ReceiverUnit = dto.ReceiverUnit?.Trim();
            address.ReceiverZipCode = dto.ReceiverZipCode.Trim();
            address.GeoNameId = dto.GeoNameId.Trim();
            address.Latitude = dto.Latitude;
            address.Longitude = dto.Longitude;
            address.IsDefault = dto.IsDefault;

            await _context.SaveChangesAsync();

            return new ServiceResponse<UserAddressDto>
            {
                Success = true,
                Message = "Address updated successfully.",
                Data = MapToDto(address)
            };
        }

        public async Task<ServiceResponse<bool>> DeleteAddressAsync(string userId, int addressId)
        {
            var address = await _context.UserAddresses
                .FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);

            if (address == null)
                return new ServiceResponse<bool> { Message = "Address not found." };

            _context.UserAddresses.Remove(address);
            await _context.SaveChangesAsync();

            return new ServiceResponse<bool>
            {
                Success = true,
                Message = "Address deleted successfully.",
                Data = true
            };
        }

        public async Task<ServiceResponse<UserAddressDto>> SetDefaultAddressAsync(string userId, int addressId)
        {
            var address = await _context.UserAddresses
                .FirstOrDefaultAsync(a => a.Id == addressId && a.UserId == userId);

            if (address == null)
                return new ServiceResponse<UserAddressDto> { Message = "Address not found." };

            await ClearDefaultAddressesAsync(userId);

            address.IsDefault = true;
            await _context.SaveChangesAsync();

            return new ServiceResponse<UserAddressDto>
            {
                Success = true,
                Message = "Default address updated successfully.",
                Data = MapToDto(address)
            };
        }

        private static ServiceResponse<UserAddressDto>? ValidateAddress(UserAddressDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.ReceiverName))
                return new ServiceResponse<UserAddressDto> { Message = "Receiver name is required." };

            if (string.IsNullOrWhiteSpace(dto.ReceiverLastName))
                return new ServiceResponse<UserAddressDto> { Message = "Receiver last name is required." };

            if (string.IsNullOrWhiteSpace(dto.ReceiverCellNumber))
                return new ServiceResponse<UserAddressDto> { Message = "Receiver cell number is required." };

            if (string.IsNullOrWhiteSpace(dto.ReceiverAddress))
                return new ServiceResponse<UserAddressDto> { Message = "Receiver address is required." };

            if (string.IsNullOrWhiteSpace(dto.ReceiverZipCode))
                return new ServiceResponse<UserAddressDto> { Message = "Receiver zip code is required." };

            if (string.IsNullOrWhiteSpace(dto.GeoNameId))
                return new ServiceResponse<UserAddressDto> { Message = "GeoNameId is required." };

            if (dto.Latitude is < -90 or > 90)
                return new ServiceResponse<UserAddressDto> { Message = "Latitude must be between -90 and 90." };

            if (dto.Longitude is < -180 or > 180)
                return new ServiceResponse<UserAddressDto> { Message = "Longitude must be between -180 and 180." };

            return null;
        }

        private async Task ClearDefaultAddressesAsync(string userId)
        {
            var defaultAddresses = await _context.UserAddresses
                .Where(a => a.UserId == userId && a.IsDefault)
                .ToListAsync();

            foreach (var item in defaultAddresses)
                item.IsDefault = false;
        }

        private static UserAddress MapToEntity(UserAddressDto dto, string userId)
        {
            return new UserAddress
            {
                UserId = userId,
                Title = dto.Title?.Trim() ?? "",
                ReceiverName = dto.ReceiverName.Trim(),
                ReceiverLastName = dto.ReceiverLastName.Trim(),
                ReceiverCellNumber = dto.ReceiverCellNumber.Trim(),
                ReceiverAddress = dto.ReceiverAddress.Trim(),
                ReceiverPlate = dto.ReceiverPlate?.Trim(),
                ReceiverFloor = dto.ReceiverFloor?.Trim(),
                ReceiverUnit = dto.ReceiverUnit?.Trim(),
                ReceiverZipCode = dto.ReceiverZipCode.Trim(),
                GeoNameId = dto.GeoNameId.Trim(),
                Latitude = dto.Latitude,
                Longitude = dto.Longitude,
                IsDefault = dto.IsDefault
            };
        }

        private static UserAddressDto MapToDto(UserAddress address)
        {
            return new UserAddressDto
            {
                Id = address.Id,
                Title = address.Title,
                ReceiverName = address.ReceiverName,
                ReceiverLastName = address.ReceiverLastName,
                ReceiverCellNumber = address.ReceiverCellNumber,
                ReceiverAddress = address.ReceiverAddress,
                ReceiverPlate = address.ReceiverPlate,
                ReceiverFloor = address.ReceiverFloor,
                ReceiverUnit = address.ReceiverUnit,
                ReceiverZipCode = address.ReceiverZipCode,
                GeoNameId = address.GeoNameId,
                Latitude = address.Latitude,
                Longitude = address.Longitude,
                IsDefault = address.IsDefault
            };
        }
    }
}
