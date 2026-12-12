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
        private readonly RegistrationService _registration;

        public AuthController(
            IUserRepository userRepository,
            TokenService tokenService,
            RegistrationService registration)
        {
            _userRepository = userRepository;
            _tokenService = tokenService;
            _registration = registration;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequestDTO dto)
        {
            var user = await _userRepository.GetActiveByUsernameAsync(dto.Username);

            if (user == null)
                return Unauthorized(new { message = "Invalid username or password." });

            // The password is stored as typed for now (same as the test accounts and StaffAccountService).
            // When this moves to PasswordHasher, change ToStoredPassword in RegistrationService too.
            if (dto.Password != user.PasswordHash)
                return Unauthorized(new { message = "Invalid username or password." });

            // The password is right, so it is safe to tell this person where their registration stands.
            // (Checking after the password means a stranger cannot find out which usernames are pending.)
            if (user.ApprovalStatus == "pending")
                return StatusCode(403, new { message = "Your account is still waiting for approval by library staff. Please try again later." });

            if (user.ApprovalStatus == "rejected")
                return StatusCode(403, new { message = "Your registration was not approved. Please ask the library desk for help." });

            // Generate the JWT
            var response = user.Adapt<AuthResponseDTO>();   // Username, FullName, Role match by name
            response.Token = _tokenService.GenerateToken(user);

            return Ok(response);
        }

        // A new member signs up. The account starts as "pending" until staff approve it.
        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterRequestDTO dto) =>
            (await _registration.RegisterAsync(dto)).ToActionResult();
    }
}
