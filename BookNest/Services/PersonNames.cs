using System.Text.RegularExpressions;

namespace BookNest.Services;

// First, middle and last name. FullName in the User table is always "First Middle Last".
public static class PersonNames
{
    public const int MaxPart = 50;   // size of the FirstName, MiddleName and LastName columns

    public const string Rule = "Names can only have letters, spaces, hyphens, apostrophes and periods (no numbers).";

    // A name part must start with a letter and then have only letters, spaces, hyphens, apostrophes or periods
    public static bool AllValid(params string?[] parts) =>
        parts.All(p => p is null || Regex.IsMatch(p, @"^\p{L}[\p{L} .'’-]*$"));

    // Trims and collapses spaces. Empty becomes null.
    public static string? Clean(string? s) =>
        string.IsNullOrWhiteSpace(s) ? null : Regex.Replace(s.Trim(), @"\s+", " ");

    public static string Full(string first, string? middle, string last) =>
        string.Join(" ", new[] { first, middle, last }.Where(p => !string.IsNullOrEmpty(p)));
}
