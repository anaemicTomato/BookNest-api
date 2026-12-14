namespace BookNest.DTOs
{
    // Staff approve one or more pending borrow or return requests of one member
    public class ApproveRequestsDTO
    {
        public List<int> RequestIds { get; set; } = new();
    }
}
