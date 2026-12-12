namespace BookNest.Models
{
    // One row of the Loans table. Title, Author and MemberName come from joins
    // and are only filled by the queries that need them.
    public class Loan
    {
        public int LoanId { get; set; }
        public int UserId { get; set; }
        public int BookId { get; set; }
        public DateTime BorrowedAt { get; set; }
        public DateTime DueDate { get; set; }
        public DateTime? ReturnedAt { get; set; }   // null while the book is still out

        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
    }
}