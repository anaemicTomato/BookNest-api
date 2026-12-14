namespace BookNest.Models
{
    // A member plus the numbers the staff Members and Issue screens show
    public class MemberOverview : User
    {
        public int BooksOut { get; set; }
        public bool HasOverdue { get; set; }
        public decimal UnpaidFines { get; set; }
    }
}