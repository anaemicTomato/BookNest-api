namespace BookNest.DTOs.StaffDTOs
{
    public class ActivityRowDTO
    {
        public string Member { get; set; } = string.Empty;
        public string Book { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public DateTime OccurredAt { get; set; }
    }
}
