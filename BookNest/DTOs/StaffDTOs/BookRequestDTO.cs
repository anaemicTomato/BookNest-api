namespace BookNest.DTOs.StaffDTOs
{
    public class BookRequestDTO
    {
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string Isbn { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public int TotalCopies { get; set; }
    }
}
