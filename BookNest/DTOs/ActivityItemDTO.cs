namespace BookNest.DTOs
{
    // One line of "Recent system activity" as React shows it
    public class ActivityItemDTO
    {
        public string Who { get; set; } = string.Empty;
        public string What { get; set; } = string.Empty;
        public string Time { get; set; } = string.Empty;   // "Dec 16, 2026, 9:20 AM"
    }
}
