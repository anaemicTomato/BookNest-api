namespace BookNest.DTOs.StaffDTOs
{
    public class ActiveLoanReportDTO
    {
        public int LoanId { get; set; }
        public string Member { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }
    }
}
