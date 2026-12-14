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
        public int DaysLeft { get; set; }            // days until due (negative when late), open loans
        public int DaysLate { get; set; }            // days past the due date, filled by the open-loan and overdue queries
        public bool WasLate { get; set; }            // returned after the due date, history query
        public bool ReturnRequested { get; set; }   // a return request is waiting for staff
    }
}