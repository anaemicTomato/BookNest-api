namespace BookNest.Models
{
    public class User
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        // School or staff ID number (e.g. 2024-0336). Members and staff log in with it. null for old accounts and admins.
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public string? IdNumber { get; set; }
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "member";
        public bool IsActive { get; set; } = true;
        // "pending" (waiting for staff), "approved" (can log in) or "rejected"
        public string ApprovalStatus { get; set; } = "approved";
    }
}
