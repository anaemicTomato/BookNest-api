using BookNest.Data;
using BookNest.DTOs;
using Dapper;
using Microsoft.Data.SqlClient;

namespace BookNest.Services;

// Rules for admin-managed staff accounts (create, edit, remove).
// "Remove" never deletes a row: it sets IsActive = 0 so loan history is kept.
public class StaffAccountService(DatabaseConnection _context)
{
    private static readonly string[] StaffRoles = { "staff", "admin" };

    // The login endpoint compares the typed password directly with PasswordHash
    // (same as the test accounts), so the password is stored the same way for now.
    // When login starts using PasswordHasher, change ONLY this method.
    private static string ToStoredPassword(string password) => password;

    public async Task<ServiceResult> CreateAsync(CreateStaffRequestDTO dto)
    {
        var fullName = dto.FullName?.Trim();
        var email = dto.Email?.Trim();
        var username = dto.Username?.Trim();
        var role = (dto.Role ?? "staff").Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(username) || dto.Password is null || dto.Password.Length < 8)
            return ServiceResult.Fail(400, "Fill in every field. The password needs at least 8 characters.");
        if (!email.Contains('@'))
            return ServiceResult.Fail(400, "Enter a valid email address.");
        if (!StaffRoles.Contains(role))
            return ServiceResult.Fail(400, "Role must be staff or admin.");

        using var db = _context.CreateConnection();

        var taken = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Users WHERE Username = @username OR Email = @email",
            new { username, email });
        if (taken > 0)
            return ServiceResult.Fail(409, "That username or email is already in use.");

        try
        {
            var id = await db.ExecuteScalarAsync<int>(
                @"INSERT INTO Users (FullName, Email, Username, PasswordHash, [Role])
                  OUTPUT INSERTED.UserId
                  VALUES (@fullName, @email, @username, @passwordHash, @role)",
                new { fullName, email, username, passwordHash = ToStoredPassword(dto.Password), role });

            return new ServiceResult(true, 201, null, new
            {
                id,
                fullName,
                email,
                username,
                role,
                isActive = true,
                message = $"Account created for {fullName}.",
            });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            // two requests slipped past the check above at the same moment
            return ServiceResult.Fail(409, "That username or email is already in use.");
        }
    }

    public async Task<ServiceResult> UpdateAsync(int actingAdminId, int id, UpdateStaffRequestDTO dto)
    {
        var fullName = dto.FullName?.Trim();
        var email = dto.Email?.Trim();
        var role = dto.Role?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || role is null)
            return ServiceResult.Fail(400, "Fill in the name, email and role.");
        if (!email.Contains('@'))
            return ServiceResult.Fail(400, "Enter a valid email address.");
        if (!StaffRoles.Contains(role))
            return ServiceResult.Fail(400, "Role must be staff or admin.");

        using var db = _context.CreateConnection();

        // Only staff and admin rows can be managed here. Members are not found on purpose.
        var target = await db.QuerySingleOrDefaultAsync<StaffAccountRowDTO>(
            @"SELECT UserId AS Id, FullName, Email, Username, [Role], IsActive
              FROM Users WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
            new { id });
        if (target is null) return ServiceResult.Fail(404, "Staff account not found.");

        // An admin cannot lock themselves out or demote themselves. This also means
        // the last active admin can never be removed by the admin screen.
        if (id == actingAdminId && (role != target.Role || !dto.IsActive))
            return ServiceResult.Fail(409, "You cannot change your own role or deactivate your own account.");

        var emailTaken = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM Users WHERE Email = @email AND UserId <> @id",
            new { email, id });
        if (emailTaken > 0)
            return ServiceResult.Fail(409, "That email is already in use.");

        try
        {
            await db.ExecuteAsync(
                @"UPDATE Users
                  SET FullName = @fullName, Email = @email, [Role] = @role, IsActive = @isActive
                  WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
                new { fullName, email, role, isActive = dto.IsActive, id });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return ServiceResult.Fail(409, "That email is already in use.");
        }

        return ServiceResult.Ok(new
        {
            id,
            fullName,
            email,
            username = target.Username,
            role,
            isActive = dto.IsActive,
            message = "Account updated.",
        });
    }

    // "Remove" and "Restore" buttons: same rules as an edit, only IsActive changes.
    public async Task<ServiceResult> SetActiveAsync(int actingAdminId, int id, bool isActive)
    {
        using var db = _context.CreateConnection();
        var target = await db.QuerySingleOrDefaultAsync<StaffAccountRowDTO>(
            @"SELECT UserId AS Id, FullName, Email, Username, [Role], IsActive
              FROM Users WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
            new { id });
        if (target is null) return ServiceResult.Fail(404, "Staff account not found.");

        var result = await UpdateAsync(actingAdminId, id, new UpdateStaffRequestDTO
        {
            FullName = target.FullName,
            Email = target.Email,
            Role = target.Role,
            IsActive = isActive,
        });

        return result.Success
            ? ServiceResult.Ok(new
            {
                id,
                isActive,
                message = isActive ? "Account restored." : "Account removed. Their history is kept.",
            })
            : result;
    }

    // The "Set new password" button in the edit form. Admin sets a new temporary password.
    public async Task<ServiceResult> ResetPasswordAsync(int id, string? newPassword)
    {
        if (newPassword is null || newPassword.Length < 8)
            return ServiceResult.Fail(400, "The new password needs at least 8 characters.");

        using var db = _context.CreateConnection();
        var changed = await db.ExecuteAsync(
            "UPDATE Users SET PasswordHash = @hash WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
            new { hash = ToStoredPassword(newPassword), id });
        if (changed == 0) return ServiceResult.Fail(404, "Staff account not found.");

        return ServiceResult.Ok(new { id, message = "Password changed. Share the new password with them." });
    }

    // The Delete button, shown only after Remove. Only a removed STAFF account can be deleted:
    // never yourself, never an admin (so the last admin can never disappear).
    public async Task<ServiceResult> DeleteAsync(int actingAdminId, int id)
    {
        using var db = _context.CreateConnection();
        var target = await db.QuerySingleOrDefaultAsync<StaffAccountRowDTO>(
            @"SELECT UserId AS Id, FullName, Email, Username, [Role], IsActive
              FROM Users WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
            new { id });
        if (target is null) return ServiceResult.Fail(404, "Staff account not found.");

        if (id == actingAdminId)
            return ServiceResult.Fail(409, "You cannot delete your own account.");
        if (target.Role != "staff")
            return ServiceResult.Fail(409, "Admin accounts cannot be deleted.");
        if (target.IsActive)
            return ServiceResult.Fail(409, "Remove the account first, then you can delete it.");

        try
        {
            await db.ExecuteAsync(
                "DELETE FROM Users WHERE UserId = @id AND [Role] = 'staff' AND IsActive = 0", new { id });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // some table still points at this account
            return ServiceResult.Fail(409, "This account has history, so it cannot be deleted. Keep it removed instead.");
        }

        return ServiceResult.Ok(new { id, message = "Staff account deleted." });
    }
}
