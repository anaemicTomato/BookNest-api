using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    public interface IReservationRepository
    {
        // A member's reservations that are waiting or ready, with their place in line
        Task<IEnumerable<Reservation>> GetOpenByUserAsync(int userId);
    }
}