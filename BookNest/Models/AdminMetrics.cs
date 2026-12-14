namespace BookNest.Models
{
    // The four counters on the admin dashboard
    public class AdminMetrics
    {
        public int TotalBooks { get; set; }
        public int Members { get; set; }
        public int StaffAccounts { get; set; }
        public int ActiveLoans { get; set; }
    }
}