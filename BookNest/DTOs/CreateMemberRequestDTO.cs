namespace BookNest.DTOs
{
    public class CreateMemberRequestDTO
    {
        public string? FirstName { get; set; }
        public string? MiddleName { get; set; }   // optional
        public string? LastName { get; set; }
        public string? FullName { get; set; }     // only used when no name parts are sent (activate / deactivate)
        public string? Email { get; set; }
        public string? IdNumber { get; set; }   // school ID number, e.g. 2024-0336. Becomes the login name.
        public string? Password { get; set; }
    }
}
