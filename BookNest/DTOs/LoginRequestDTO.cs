using System.ComponentModel.DataAnnotations;

namespace BookNest.DTOs
{
    public class LoginRequestDTO
    {
        [Required(ErrorMessage = "Username or ID number is required.")]
        public string Username { get; set; } = string.Empty;
        [Required(ErrorMessage = "Password is required.")]
        public string Password { get; set; } = string.Empty;
    }
}
