using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    public interface IFineRepository
    {
        Task<decimal> GetUnpaidTotalAsync(int userId);

        // A member's unpaid fines with the book title and days late
        Task<IEnumerable<Fine>> GetUnpaidByUserAsync(int userId);

        Task<FinePayOutcome> MarkPaidAsync(int fineId);
    }
}