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
    // as in StaffAccountService. When login starts using PasswordHasher,
    // change all three together.
    private static string ToStoredPassword(string password) => password;

    public async Task<ServiceResult> CreateAsync(int staffUserId, CreateMemberRequestDTO dto)
    {
        var first = PersonNames.Clean(dto.FirstName);
        var middle = PersonNames.Clean(dto.MiddleName);
        var last = PersonNames.Clean(dto.LastName);
        var email = dto.Email?.Trim();
        var idNumber = dto.IdNumber?.Trim();

        if (first is null || last is null)
            return ServiceResult.Fail(400, "Enter the first name and the last name.");
        if (first.Length > PersonNames.MaxPart || last.Length > PersonNames.MaxPart || (middle?.Length ?? 0) > PersonNames.MaxPart)
            return ServiceResult.Fail(400, "Each name can have up to 50 characters.");
        if (!PersonNames.AllValid(first, middle, last))
            return ServiceResult.Fail(400, PersonNames.Rule);
        var fullName = PersonNames.Full(first, middle, last);

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(idNumber) || string.IsNullOrEmpty(dto.Password))
            return ServiceResult.Fail(400, "Fill in every field.");
        if (!IdNumbers.IsValid(idNumber))
            return ServiceResult.Fail(400, IdNumbers.Rule);
        if (dto.Password.Length < 8)
            return ServiceResult.Fail(400, "The password needs at least 8 characters.");
        if (!email.Contains('@'))
            return ServiceResult.Fail(400, "Enter a valid email address.");
        // same limits as the columns in the User table
        if (fullName.Length > 150 || email.Length > 256 || dto.Password.Length > 255)
            return ServiceResult.Fail(400, "One of the fields is too long.");

        using var db = _context.CreateConnection();

        var taken = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM [User] WHERE Username = @idNumber OR IdNumber = @idNumber OR Email = @email",
            new { idNumber, email });
        if (taken > 0)
            return ServiceResult.Fail(409, "That ID number or email is already in use.");

        try
        {
            await db.ExecuteAsync(
                // Username is kept equal to the ID number so the member can log in with it
                @"INSERT INTO [User] (FullName, FirstName, MiddleName, LastName, Email, Username, IdNumber, PasswordHash, [Role], ApprovalStatus)
                  VALUES (@fullName, @first, @middle, @last, @email, @idNumber, @idNumber, @passwordHash, 'member', 'approved')",
                new { fullName, first, middle, last, email, idNumber, passwordHash = ToStoredPassword(dto.Password) });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return ServiceResult.Fail(409, "That ID number or email is already in use.");
        }

        await activity.LogAsync(staffUserId, $"Added member account for {fullName}");
        return new ServiceResult(true, 201, null, new { message = $"Member account created for {fullName}." });
    }

    public async Task<ServiceResult> UpdateAsync(int staffUserId, int id, UpdateMemberRequestDTO dto)
    {
        var first = PersonNames.Clean(dto.FirstName);
        var middle = PersonNames.Clean(dto.MiddleName);
        var last = PersonNames.Clean(dto.LastName);
        var email = dto.Email?.Trim();
        var newPassword = string.IsNullOrEmpty(dto.NewPassword) ? null : dto.NewPassword;
        var idNumber = string.IsNullOrWhiteSpace(dto.IdNumber) ? null : dto.IdNumber.Trim();   // null = keep the current one

        if (first is null || last is null || string.IsNullOrWhiteSpace(email))
            return ServiceResult.Fail(400, "Fill in the first name, the last name and the email.");
        if (first.Length > PersonNames.MaxPart || last.Length > PersonNames.MaxPart || (middle?.Length ?? 0) > PersonNames.MaxPart)
            return ServiceResult.Fail(400, "Each name can have up to 50 characters.");
        if (!PersonNames.AllValid(first, middle, last))
            return ServiceResult.Fail(400, PersonNames.Rule);
        var fullName = PersonNames.Full(first, middle, last);
        if (!email.Contains('@'))
            return ServiceResult.Fail(400, "Enter a valid email address.");
        if (fullName.Length > 150 || email.Length > 256)
            return ServiceResult.Fail(400, "One of the fields is too long.");
        if (idNumber is not null && !IdNumbers.IsValid(idNumber))
            return ServiceResult.Fail(400, IdNumbers.Rule);
        if (newPassword is not null && (newPassword.Length < 8 || newPassword.Length > 255))
            return ServiceResult.Fail(400, "The new password needs at least 8 characters.");

        using var db = _context.CreateConnection();

        var emailTaken = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM [User] WHERE Email = @email AND UserId <> @id",
            new { email, id });
        if (emailTaken > 0)
            return ServiceResult.Fail(409, "That email is already used by another account.");

        if (idNumber is not null)
        {
            var idTaken = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM [User] WHERE (IdNumber = @idNumber OR Username = @idNumber) AND UserId <> @id",
                new { idNumber, id });
            if (idTaken > 0)
                return ServiceResult.Fail(409, "That ID number is already used by another account.");
        }

        // The ID number can be edited. Username follows it, because the ID number is the login name.
        // idNumber = null keeps the current ID number and username.
        int changed;
        try
        {
            changed = await db.ExecuteAsync(
                @"UPDATE [User]
                  SET FullName = @fullName, FirstName = @first, MiddleName = @middle, LastName = @last, Email = @email,
                      IdNumber = COALESCE(@idNumber, IdNumber),
                      Username = COALESCE(@idNumber, Username),
                      PasswordHash = COALESCE(@passwordHash, PasswordHash)
                  WHERE UserId = @id AND [Role] = 'member' AND ApprovalStatus = 'approved'",
                new
                {
                    fullName, first, middle, last, email, id, idNumber,
                    passwordHash = newPassword is null ? null : ToStoredPassword(newPassword),
                });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return ServiceResult.Fail(409, "That email or ID number is already used by another account.");
        }

        if (changed == 0)
            return ServiceResult.Fail(404, "Member not found.");

        await activity.LogAsync(staffUserId, $"Edited member account of {fullName}");
        return ServiceResult.Ok(new { message = "Member details saved." });
    }
}
