using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    public interface ICategoryRepository
    {
        Task<IEnumerable<Category>> GetAllAsync();

        Task<bool> ExistsAsync(int id);
    }
}
