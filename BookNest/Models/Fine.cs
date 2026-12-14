namespace BookNest.Models
{
    // One row of the Fines table (one fine per loan)
    public class Fine
    {
        public int FineId { get; set; }
        public int LoanId { get; set; }
        public decimal Amount { get; set; }
        public bool IsPaid { get; set; }
        public string Title { get; set; } = string.Empty;   // book title, filled by the member fines query
        public int DaysLate { get; set; }                   // days between the due date and the return date
    }
}