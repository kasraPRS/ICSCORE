using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using UserApi.Core.Interfaces;
using UserApi.Core.Models.DTOs;

namespace UserApi.Controllers
{
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    [ApiController]
    [Route("api/[controller]")]
    public class UserAddressController : ControllerBase
    {
        private readonly IUserAddressService _userAddressService;

        public UserAddressController(IUserAddressService userAddressService)
        {
            _userAddressService = userAddressService;
        }

        [HttpPost("add")]
        public async Task<IActionResult> AddAddress([FromBody] UserAddressDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return BadRequest("User ID not found in token.");

            var response = await _userAddressService.AddAddressAsync(userId, dto);
            if (response.Success)
                return Ok(new { message = response.Message, address = response.Data });

            return BadRequest(response.Message);
        }

        [HttpGet("user-addresses")]
        public async Task<IActionResult> GetUserAddresses()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return BadRequest("User ID not found in token.");

            var response = await _userAddressService.GetUserAddressesAsync(userId);
            if (response.Success)
                return Ok(response.Data);

            return BadRequest(response.Message);
        }

        [HttpPut("edit/{id}")]
        public async Task<IActionResult> UpdateAddress(int id, [FromBody] UserAddressDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return BadRequest("User ID not found in token.");

            var response = await _userAddressService.UpdateAddressAsync(userId, id, dto);
            if (response.Success)
                return Ok(new { message = response.Message, address = response.Data });

            return BadRequest(response.Message);
        }

        [HttpDelete("delete/{id}")]
        public async Task<IActionResult> DeleteAddress(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return BadRequest("User ID not found in token.");

            var response = await _userAddressService.DeleteAddressAsync(userId, id);
            if (response.Success)
                return Ok(new { message = response.Message });

            return BadRequest(response.Message);
        }

        [HttpPut("set-default/{id}")]
        public async Task<IActionResult> SetDefaultAddress(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return BadRequest("User ID not found in token.");

            var response = await _userAddressService.SetDefaultAddressAsync(userId, id);
            if (response.Success)
                return Ok(new { message = response.Message, address = response.Data });

            return BadRequest(response.Message);
        }
    }
}
