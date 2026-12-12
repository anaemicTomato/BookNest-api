using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    public interface ILoanRepository
    {
        // A member's loans that are still out, soonest due first (DaysLeft filled in)
        Task<IEnumerable<Loan>> GetCurrentByUserAsync(int userId);

        // A member's returned loans, newest first (WasLate filled in)
        Task<IEnumerable<Loan>> GetHistoryByUserAsync(int userId);

        // Staff Return tab: every loan still out, optionally filtered by title, ISBN or member name
        Task<IEnumerable<Loan>> SearchOpenAsync(string? search);

        // One loan with its book title and member name. null if it does not exist.
        Task<Loan?> GetByIdAsync(int loanId);

        // Reports. from and to filter by the date the book was borrowed.
        Task<IEnumerable<Loan>> GetActiveAsync(DateTime? from, DateTime? to);
        Task<IEnumerable<Loan>> GetOverdueAsync();
        Task<IEnumerable<PopularBook>> GetPopularAsync(DateTime? from, DateTime? to);
    }
}