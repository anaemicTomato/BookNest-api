namespace BookNest.Models
{
    // One row of the Reservations table. Status: waiting, ready, fulfilled or cancelled.
    public class Reservation
    {
        public int ReservationId { get; set; }
        public int UserId { get; set; }
        public int BookId { get; set; }
        public DateTime ReservedAt { get; set; }
        public string Status { get; set; } = "waiting";

        public string Title { get; set; } = string.Empty;   // from the join with Books
        public int PlaceInLine { get; set; }                // calculated: 1 = next in line
    }
}