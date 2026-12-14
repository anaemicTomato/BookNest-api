using System.Text.RegularExpressions;

namespace BookNest.Services;

// First, middle and last name. FullName in the User table is always "First Middle Last".
public static class PersonNames
{
    public const int MaxPart = 50;   // size of the FirstName, MiddleName and LastName columns

    // Trims and collapses spaces. Empty becomes null.
    public static string? Clean(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : Regex.Replace(s.Trim(), @"\s+", " ");

    public static string Full(string first, string? middle, string last) =>
        string.Join(" ", new[] { first, middle, last }.Where(p => !string.IsNullOrEmpty(p)));
}
