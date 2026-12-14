namespace BookNest.DTOs
{
    // One row read from the ActivityLog table
    public class ActivityLogRowDTO
    {
        public string Who { get; set; } = string.Empty;
        public string What { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }
}
