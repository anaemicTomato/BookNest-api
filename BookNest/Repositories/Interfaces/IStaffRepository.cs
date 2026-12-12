using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    // Read-only numbers for the staff dashboard
    public interface IStaffRepository
    {
        Task<StaffCounts> GetDashboardCountsAsync();

        // Newest first. Loans only store a date, so there is no clock time.
        Task<IEnumerable<RecentActivity>> GetRecentActivityAsync(int count);
    }
}