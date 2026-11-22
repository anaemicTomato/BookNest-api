namespace BookNest.DTOs
{
    public class CreateStaffRequestDTO
    {
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? Username { get; set; }
        public string? Password { get; set; }
        public string? Role { get; set; } = "staff";   // "staff" or "admin"
    }
}
