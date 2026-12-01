namespace BookNest.Models
{
    public class User
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "member";
        public bool IsActive { get; set; } = true;
        // "pending" (waiting for staff), "approved" (can log in) or "rejected"
        public string ApprovalStatus { get; set; } = "approved";
    }
}
