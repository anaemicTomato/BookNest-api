namespace BookNest.DTOs.StaffDTOs
{
    public class StaffBookPickerDTO
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Author { get; set; } = string.Empty;
        public string Isbn { get; set; } = string.Empty;
        public int AvailableCopies { get; set; }
    }
}
