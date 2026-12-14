namespace BookNest.DTOs.StaffDTOs
{

    public class StaffDashboardDTO
    {
        public int ActiveLoans { get; set; }
        public int DueToday { get; set; }
        public int Overdue { get; set; }
        public int ReservationsReady { get; set; }
    }
}

