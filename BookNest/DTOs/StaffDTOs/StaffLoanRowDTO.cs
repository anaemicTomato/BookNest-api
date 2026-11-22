namespace BookNest.DTOs.StaffDTOs
{
    public class StaffLoanRowDTO
    {
        public int LoanId { get; set; }
        public int Id { get; set; }  
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public int MemberId { get; set; }
        public string Member { get; set; } = string.Empty;
        public DateTime BorrowedAt { get; set; }
        public DateTime DueDate { get; set; }
        public int DaysLate { get; set; }
    }
}
