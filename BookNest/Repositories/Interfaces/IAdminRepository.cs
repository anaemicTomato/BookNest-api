using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    // Read-only numbers for the admin dashboard (System metrics screen)
    public interface IAdminRepository
    {
        Task<AdminMetrics> GetMetricsAsync();

        // The last 6 months including this one, oldest first. Months with no loans show 0.
        Task<IEnumerable<LoansPerMonth>> GetLoansPerMonthAsync();

        // Every category is listed, even one with no books. Archived books are not counted.
        Task<IEnumerable<BooksByCategory>> GetBooksByCategoryAsync();

        // Newest first. Empty if the ActivityLog table does not exist yet.
        Task<IEnumerable<ActivityLog>> GetLatestActivityAsync(int count);
    }
}
