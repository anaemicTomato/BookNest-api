namespace BookNest.DTOs.StaffDTOs
{
    public class OverdueReportDTO
    {
        public int LoanId { get; set; }
        public string Member { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public int DaysLate { get; set; }
    }
}
