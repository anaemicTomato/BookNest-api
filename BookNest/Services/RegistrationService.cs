using BookNest.Data;
using BookNest.DTOs;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BookNest.Services;

// Rules for member self-registration and the staff approval step.
// A new account starts as 'pending'. Staff approve or reject it. Only 'approved' accounts can log in.
public class RegistrationService(DatabaseConnection _context, ActivityLogger activity)
{
    // The login endpoint compares the typed password directly with PasswordHash
    // (same as the test accounts and StaffAccountService), so the password is stored the same way for now.
    // When login starts using PasswordHasher, change this method AND the check in AuthController.Login.
    private static string ToStoredPassword(string password) => password;

    public async Task<ServiceResult> RegisterAsync(RegisterRequestDTO dto)
    {
        var fullName = dto.FullName?.Trim();
        var email = dto.Email?.Trim();
        var username = dto.Username?.Trim();

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(dto.Password))
            return ServiceResult.Fail(400, "Fill in every field.");
        if (dto.Password.Length < 8)
            return ServiceResult.Fail(400, "The password needs at least 8 characters.");
        if (!email.Contains('@'))
            return ServiceResult.Fail(400, "Enter a valid email address.");
        if (username.Contains(' '))
            return ServiceResult.Fail(400, "The username cannot contain spaces.");
        // same limits as the columns in the Users table
        if (fullName.Length > 150 || email.Length > 256 || username.Length > 50 || dto.Password.Length > 255)
            return ServiceResult.Fail(400, "One of the fields is too long.");

        using var db = _context.CreateConnection();

        var taken = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Users WHERE Username = @username OR Email = @email",
            new { username, email });
        if (taken > 0)
            return ServiceResult.Fail(409, "That username or email is already in use.");

        int id;
        try
        {
            id = await db.ExecuteScalarAsync<int>(
                @"INSERT INTO Users (FullName, Email, Username, PasswordHash, [Role], ApprovalStatus)
                  OUTPUT INSERTED.UserId
                  VALUES (@fullName, @email, @username, @passwordHash, 'member', 'pending')",
                new { fullName, email, username, passwordHash = ToStoredPassword(dto.Password) });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            // two requests slipped past the check above at the same moment
            return ServiceResult.Fail(409, "That username or email is already in use.");
        }

        await activity.LogAsync(id, "Registered a member account (waiting for approval)");

        return new ServiceResult(true, 201, null, new
        {
            message = "Registration sent. A staff member will review it. Try logging in later to see if it was approved.",
        });
    }

    // Staff approve or reject a pending registration.
    public async Task<ServiceResult> DecideAsync(int staffUserId, int id, bool approve)
    {
        var newStatus = approve ? "approved" : "rejected";
        using var db = _context.CreateConnection();

        // Only a member who is still pending can be decided. Anyone else changes 0 rows.
        var name = await db.QuerySingleOrDefaultAsync<string?>(
            @"UPDATE Users SET ApprovalStatus = @newStatus
              OUTPUT INSERTED.FullName
              WHERE UserId = @id AND [Role] = 'member' AND ApprovalStatus = 'pending'",
            new { newStatus, id });

        if (name is null)
            return ServiceResult.Fail(409, "This request was already reviewed, or it no longer exists.");

        await activity.LogAsync(staffUserId, $"{(approve ? "Approved" : "Rejected")} registration of {name}");

        return ServiceResult.Ok(new
        {
            message = approve
                ? $"{name} was approved and can now log in."
                : $"{name}'s registration was rejected.",
        });
    }
}
