namespace BookNest.DTOs
{
    public class UpdateMemberRequestDTO
    {
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }   // optional
        public string? LastName { get; set; }
        public string? FullName { get; set; }     // only used when no name parts are sent (activate / deactivate)
        public string? Email { get; set; }
        public string? IdNumber { get; set; }   // can be edited, unlike a username

        // optional: leave empty to keep the current password
        public string? NewPassword { get; set; }
    }
}
