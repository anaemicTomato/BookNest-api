namespace BookNest.Models
{
    // One line of the ActivityLog table
    public class ActivityLog
    {
        public string Who { get; set; } = string.Empty;    // ActorName
        public string What { get; set; } = string.Empty;   // Description
        public DateTime CreatedAt { get; set; }
    }
}