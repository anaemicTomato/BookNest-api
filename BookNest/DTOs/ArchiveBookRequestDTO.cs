namespace BookNest.DTOs
{
    public class ArchiveBookRequestDTO
    {
        public bool IsArchived { get; set; } = true;   // false restores the book
    }
}
