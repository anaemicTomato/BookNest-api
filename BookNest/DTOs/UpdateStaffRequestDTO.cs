namespace BookNest.DTOs
{
    public class UpdateStaffRequestDTO
    {
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? Role { get; set; }              // "staff" or "admin"
        public bool IsActive { get; set; } = true;
    }
}
