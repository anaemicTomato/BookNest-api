namespace BookNest.Models
{
    // The four counters on the staff dashboard
    public class StaffCounts
    {
        public int ActiveLoans { get; set; }
        public int DueToday { get; set; }
        public int Overdue { get; set; }
        public int ReservationsReady { get; set; }
    }
}