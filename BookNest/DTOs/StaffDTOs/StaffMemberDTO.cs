namespace BookNest.DTOs.StaffDTOs
{
    public class StaffMemberDTO
    {
        public int Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }
        public string? LastName { get; set; }
        public string? IdNumber { get; set; }
        public bool IsActive { get; set; }
        public int BooksOut { get; set; }
        public bool HasOverdue { get; set; }
        public decimal UnpaidFines { get; set; }
    }
}
