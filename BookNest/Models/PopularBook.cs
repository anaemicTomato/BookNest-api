namespace BookNest.Models
{
    // One line of the "Popular books" report
    public class PopularBook
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public int TimesBorrowed { get; set; }
    }
}