namespace BookNest.DTOs
{
    public class CreateStaffRequestDTO
    {
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }   // optional
        public string? LastName { get; set; }
        public string? FullName { get; set; }     // only used when no name parts are sent (activate / deactivate)
        public string? Email { get; set; }
        public string? Username { get; set; }   // used for admin accounts
        public string? IdNumber { get; set; }   // used for staff accounts (becomes the login name)
        public string? Password { get; set; }
        public string? Role { get; set; } = "staff";   // "staff" or "admin"
    }
}
