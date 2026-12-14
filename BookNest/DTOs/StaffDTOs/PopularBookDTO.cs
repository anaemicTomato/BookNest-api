namespace BookNest.DTOs.StaffDTOs
{
    public class PopularBookDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public int TimesBorrowed { get; set; }
    }
}
