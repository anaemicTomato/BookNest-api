using BookNest.Data;
using BookNest.Models;
using BookNest.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.AspNetCore.Mvc;
using BookNest.DTOs;
using BookNest.Extensions;
using Dapper;

namespace BookNest.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly PasswordHasher<User> _hasher = new();
        private readonly DatabaseConnection _context;
        private readonly TokenService _tokenService;
        private readonly RegistrationService _registration;

        public AuthController(DatabaseConnection context, TokenService tokenService, RegistrationService registration)
        {
            _context = context;
            _tokenService = tokenService;
            _registration = registration;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginRequestDTO dto)
        {
            using var db = _context.CreateConnection();
            var user = await db.QuerySingleOrDefaultAsync<User>(
                @"SELECT UserId, FullName, Email, Username, PasswordHash, [Role], IsActive, ApprovalStatus
              FROM Users WHERE Username = @Username AND IsActive = 1",
                new { dto.Username });

            if (user == null)
                return Unauthorized(new { message = "Invalid username or password." });

            if (dto.Password != user.PasswordHash)
                return Unauthorized(new { message = "Invalid username or password." });

            // The password is right, so it is safe to tell this person where their registration stands.
            // (Checking after the password means a stranger cannot find out which usernames are pending.)
            if (user.ApprovalStatus == "pending")
                return StatusCode(403, new { message = "Your account is still waiting for approval by library staff. Please try again later." });

            if (user.ApprovalStatus == "rejected")
                return StatusCode(403, new { message = "Your registration was not approved. Please ask the library desk for help." });

            // Generate the JWT
            var token = _tokenService.GenerateToken(user);

            return Ok(new AuthResponseDTO
            {
                Token = token,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role
            });
        }

        // A new member signs up. The account starts as "pending" until staff approve it.
        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterRequestDTO dto) =>
            (await _registration.RegisterAsync(dto)).ToActionResult();

        //private bool PasswordMatches(User user, string password)
        //{
        //    try
        //    {
        //        return _hasher.VerifyHashedPassword(user, user.PasswordHash, password)
        //               != PasswordVerificationResult.Failed;
        //    }
        //    catch (FormatException)
        //    {
        //        return false;   // the sample users in the SQL script have a placeholder hash
        //    }
        //}
    }
}
