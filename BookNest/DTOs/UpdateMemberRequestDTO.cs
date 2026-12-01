namespace BookNest.DTOs
{
    public class UpdateMemberRequestDTO
    {
        public string? FullName { get; set; }
        public string? Email { get; set; }

        // optional: leave empty to keep the current password
        public string? NewPassword { get; set; }
    }
}
