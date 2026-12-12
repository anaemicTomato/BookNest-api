namespace BookNest.Models
{
    // One line of "Recent activity" on the staff dashboard (a borrow, a return or a reservation)
    public class RecentActivity
    {
        public string Member { get; set; } = string.Empty;
        public string Book { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;   // Borrowed, Returned, Returned late, Reserved
        public DateTime OccurredAt { get; set; }
    }
}