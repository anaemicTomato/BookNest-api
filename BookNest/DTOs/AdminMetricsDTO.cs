namespace BookNest.DTOs
{
    public class AdminMetricsDTO
    {
        public int TotalBooks { get; set; }
        public int Members { get; set; }
        public int StaffAccounts { get; set; }
        public int ActiveLoans { get; set; }
        public List<LoansPerMonthDTO> LoansPerMonth { get; set; } = new();
        public List<BooksByCategoryDTO> BooksByCategory { get; set; } = new();
        public List<ActivityItemDTO> RecentActivity { get; set; } = new();
    }
}
