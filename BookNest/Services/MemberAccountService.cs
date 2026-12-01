using BookNest.Data;
using BookNest.DTOs;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BookNest.Services;

// Staff and admins add or edit a member account.
// An account added here is approved straight away. It does not go through the registration requests.
public class MemberAccountService(DatabaseConnection _context, ActivityLogger activity)
{
    // Login compares the typed password directly with PasswordHash, so it is stored the same way here
    // as in RegistrationService and StaffAccountService. When login starts using PasswordHasher,
    // change all three together.
    private static string ToStoredPassword(string password) => password;

    public async Task<ServiceResult> CreateAsync(int staffUserId, CreateMemberRequestDTO dto)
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

        try
        {
            await db.ExecuteAsync(
                @"INSERT INTO Users (FullName, Email, Username, PasswordHash, [Role], ApprovalStatus)
                  VALUES (@fullName, @email, @username, @passwordHash, 'member', 'approved')",
                new { fullName, email, username, passwordHash = ToStoredPassword(dto.Password) });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return ServiceResult.Fail(409, "That username or email is already in use.");
        }

        await activity.LogAsync(staffUserId, $"Added member account for {fullName}");
        return new ServiceResult(true, 201, null, new { message = $"Member account created for {fullName}." });
    }

    public async Task<ServiceResult> UpdateAsync(int staffUserId, int id, UpdateMemberRequestDTO dto)
    {
        var fullName = dto.FullName?.Trim();
        var email = dto.Email?.Trim();
        var newPassword = string.IsNullOrEmpty(dto.NewPassword) ? null : dto.NewPassword;

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email))
            return ServiceResult.Fail(400, "Fill in the name and the email.");
        if (!email.Contains('@'))
            return ServiceResult.Fail(400, "Enter a valid email address.");
        if (fullName.Length > 150 || email.Length > 256)
            return ServiceResult.Fail(400, "One of the fields is too long.");
        if (newPassword is not null && (newPassword.Length < 8 || newPassword.Length > 255))
            return ServiceResult.Fail(400, "The new password needs at least 8 characters.");

        using var db = _context.CreateConnection();

        var emailTaken = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Users WHERE Email = @email AND UserId <> @id",
            new { email, id });
        if (emailTaken > 0)
            return ServiceResult.Fail(409, "That email is already used by another account.");

        int changed;
        try
        {
            if (newPassword is null)
            {
                changed = await db.ExecuteAsync(
                    @"UPDATE Users SET FullName = @fullName, Email = @email
                      WHERE UserId = @id AND [Role] = 'member' AND ApprovalStatus = 'approved'",
                    new { fullName, email, id });
            }
            else
            {
                changed = await db.ExecuteAsync(
                    @"UPDATE Users SET FullName = @fullName, Email = @email, PasswordHash = @passwordHash
                      WHERE UserId = @id AND [Role] = 'member' AND ApprovalStatus = 'approved'",
                    new { fullName, email, id, passwordHash = ToStoredPassword(newPassword) });
            }
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return ServiceResult.Fail(409, "That email is already used by another account.");
        }

        if (changed == 0)
            return ServiceResult.Fail(404, "Member not found.");

        await activity.LogAsync(staffUserId, $"Edited member account of {fullName}");
        return ServiceResult.Ok(new { message = "Member details saved." });
    }
}
