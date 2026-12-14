using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    public interface ICategoryRepository
    {
        Task<IEnumerable<Category>> GetAllAsync();

        Task<bool> ExistsAsync(int id);

        // Returns the new id, or null when a category with that name already exists
        Task<int?> CreateAsync(string name);

        Task<CategorySaveOutcome> RenameAsync(int id, string name);

        // Deletes the category only when no book (archived ones included) is in it
        Task<CategoryDeleteOutcome> DeleteEmptyAsync(int id);
    }
}
