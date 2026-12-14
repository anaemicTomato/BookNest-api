using System.Text.RegularExpressions;

namespace BookNest.Services;

// School or staff ID numbers in the format YYYY-NNNN, e.g. 2024-0336:
// the year the person enrolled or started, then the number they got (0336 = the 336th to enroll).
public static class IdNumbers
{
    public const string Rule = "The ID number must look like 2024-0336: the year of enrollment, a dash, then the 4-digit enrollment number.";

    public static bool IsValid(string? id) => id is not null && Regex.IsMatch(id, @"^\d{4}-\d{4}$");
}
