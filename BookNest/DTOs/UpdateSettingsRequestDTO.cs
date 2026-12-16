namespace BookNest.DTOs
{
    public class UpdateSettingsRequestDTO
    {
        public int LoanDays { get; set; }              // days a book can be kept before it is late
        public decimal FineRatePerDay { get; set; }    // fine for each day a book is late
        public int MaxActiveLoans { get; set; }        // books one member can have out at the same time
    }
}
