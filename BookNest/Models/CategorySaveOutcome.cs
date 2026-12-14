namespace BookNest.Models
{
    public enum CategorySaveOutcome { Saved, NotFound, DuplicateName }

    public enum CategoryDeleteOutcome { Deleted, NotFound, HasBooks }
}
