using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    public interface IBookRepository
    {
        // Matches title, author or ISBN. A null filter means "no filter".
        Task<IEnumerable<Book>> SearchAsync(string? search, int? categoryId, bool includeArchived);

        // null when the book does not exist or is archived
        Task<BookDetails?> GetDetailsAsync(int id, int userId);

        // Returns the new id, or null when the ISBN already exists
        Task<int?> CreateAsync(Book book);

        // A new TotalCopies moves AvailableCopies by the same amount
        Task<BookSaveOutcome> UpdateAsync(Book book);

        // The newest books in the catalog (member dashboard "New arrivals")
        Task<IEnumerable<Book>> GetNewArrivalsAsync(int count);

        // Any book by id, archived or not. null when it does not exist.
        Task<Book?> GetByIdAsync(int id);

        Task SetArchivedAsync(int id, bool isArchived);

        // Any loan or reservation, past or present
        Task<bool> HasHistoryAsync(int id);

        // Deletes an archived book. false = the database refused (history appeared meanwhile).
        Task<bool> DeleteArchivedAsync(int id);
    }
}