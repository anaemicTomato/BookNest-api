namespace BookNest.Models
{
    // A book plus what is true for one particular member (book details page)
    public class BookDetails : Book
    {
        public bool HasLoan { get; set; }
        public bool HasReservation { get; set; }
        public bool CanBorrow { get; set; }
        public bool HasPendingBorrow { get; set; }   // a borrow request is waiting for staff
    }
}
