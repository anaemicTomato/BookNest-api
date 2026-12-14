using BookNest.DTOs;
using BookNest.Extensions;
using BookNest.Repositories.Interfaces;
using BookNest.Services;
using Mapster;
using Microsoft.AspNetCore.Mvc;

namespace BookNest.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly IUserRepository _userRepository;
        private readonly TokenService _tokenService;

        public AuthController(
            IUserRepository userRepository,
            TokenService tokenService)
        {
            _userRepository = userRepository;
            _tokenService = tokenService;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequestDTO dto)
        {
            // dto.Username holds what was typed: a username (admin) or an ID number (member, staff)
            var user = await _userRepository.GetActiveByUsernameAsync(dto.Username.Trim());

            if (user == null)
                return Unauthorized(new { message = "Invalid username, ID number or password." });

            // The password is stored as typed for now (same as the test accounts and StaffAccountService).
            // When this moves to PasswordHasher, change ToStoredPassword in MemberAccountService and StaffAccountService too.
            if (dto.Password != user.PasswordHash)
                return Unauthorized(new { message = "Invalid username, ID number or password." });

            // Old accounts that registered themselves before self-registration was removed may still be pending or rejected.
            if (user.ApprovalStatus == "pending")
                return StatusCode(403, new { message = "Your account is still waiting for approval by library staff. Please try again later." });

            if (user.ApprovalStatus == "rejected")
                return StatusCode(403, new { message = "Your registration was not approved. Please ask the library desk for help." });

            // Generate the JWT
            var response = user.Adapt<AuthResponseDTO>();   // Username, FullName, Role match by name
            response.Token = _tokenService.GenerateToken(user);

            return Ok(response);
        }
    }
}
