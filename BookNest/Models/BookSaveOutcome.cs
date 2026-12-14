
namespace BookNest.Models
{
    // What happened when a book was saved. The controller turns this into a status code.
    public enum BookSaveOutcome
    {
        Saved,
        NotFound,
        DuplicateIsbn,
        CopiesBelowLoaned,
    }
}
