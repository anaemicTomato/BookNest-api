namespace BookNest.DTOs
{
    public class UpdateStaffRequestDTO
    {
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }   // optional
        public string? LastName { get; set; }
        public string? FullName { get; set; }     // only used when no name parts are sent (activate / deactivate)
        public string? Email { get; set; }
        public string? IdNumber { get; set; }   // staff accounts only
        public string? Role { get; set; }              // "staff" or "admin"
        public bool IsActive { get; set; } = true;
    }
}
