namespace BookNest.Models
{
  
    public class Book
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string Isbn { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string Category { get; set; } = string.Empty;   // category name, from the join
        public int TotalCopies { get; set; }
        public int AvailableCopies { get; set; }
        public bool IsArchived { get; set; }
    }
}
