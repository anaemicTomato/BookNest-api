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
        var first = PersonNames.Clean(dto.FirstName);
        var middle = PersonNames.Clean(dto.MiddleName);
        var last = PersonNames.Clean(dto.LastName);
        var email = dto.Email?.Trim();
        var role = (dto.Role ?? "staff").Trim().ToLowerInvariant();
        // Staff are issued ID numbers and log in with them. Admins keep a normal username.
        var idNumber = role == "staff" ? dto.IdNumber?.Trim() : null;
        var username = role == "staff" ? idNumber : dto.Username?.Trim();

        if (first is null || last is null)
            return ServiceResult.Fail(400, "Enter the first name and the last name.");
        if (first.Length > PersonNames.MaxPart || last.Length > PersonNames.MaxPart || (middle?.Length ?? 0) > PersonNames.MaxPart)
            return ServiceResult.Fail(400, "Each name can have up to 50 characters.");
        if (!PersonNames.AllValid(first, middle, last))
            return ServiceResult.Fail(400, PersonNames.Rule);
        var fullName = PersonNames.Full(first, middle, last);

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(username) || dto.Password is null || dto.Password.Length < 8)
            return ServiceResult.Fail(400, "Fill in every field. The password needs at least 8 characters.");
        if (!email.Contains('@'))
            return ServiceResult.Fail(400, "Enter a valid email address.");
        if (!StaffRoles.Contains(role))
            return ServiceResult.Fail(400, "Role must be staff or admin.");
        if (role == "staff" && !IdNumbers.IsValid(idNumber))
            return ServiceResult.Fail(400, IdNumbers.Rule);

        using var db = _context.CreateConnection();

        var taken = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM [User] WHERE Username = @username OR IdNumber = @username OR Email = @email",
            new { username, email });
        if (taken > 0)
            return ServiceResult.Fail(409, "That username, ID number or email is already in use.");

        try
        {
            var id = await db.ExecuteScalarAsync<int>(
                @"INSERT INTO [User] (FullName, FirstName, MiddleName, LastName, Email, Username, IdNumber, PasswordHash, [Role])
                  OUTPUT INSERTED.UserId
                  VALUES (@fullName, @first, @middle, @last, @email, @username, @idNumber, @passwordHash, @role)",
                new { fullName, first, middle, last, email, username, idNumber, passwordHash = ToStoredPassword(dto.Password), role });

            return new ServiceResult(true, 201, null, new
            {
                id,
                fullName,
                email,
                username,
                idNumber,
                role,
                isActive = true,
                message = $"Account created for {fullName}.",
            });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            // two requests slipped past the check above at the same moment
            return ServiceResult.Fail(409, "That username, ID number or email is already in use.");
        }
    }

    public async Task<ServiceResult> UpdateAsync(int actingAdminId, int id, UpdateStaffRequestDTO dto)
    {
        // Name parts come from the edit form. Activate / deactivate sends only FullName, and the parts stay as they are.
        var setParts = !string.IsNullOrWhiteSpace(dto.FirstName) || !string.IsNullOrWhiteSpace(dto.LastName);
        var first = PersonNames.Clean(dto.FirstName);
        var middle = PersonNames.Clean(dto.MiddleName);
        var last = PersonNames.Clean(dto.LastName);
        var fullName = setParts && first is not null && last is not null
            ? PersonNames.Full(first, middle, last)
            : dto.FullName?.Trim();
        var email = dto.Email?.Trim();
        var role = dto.Role?.Trim().ToLowerInvariant();
        var idNumber = string.IsNullOrWhiteSpace(dto.IdNumber) ? null : dto.IdNumber.Trim();   // null = keep the current one

        if (setParts && (first is null || last is null))
            return ServiceResult.Fail(400, "Enter the first name and the last name.");
        if (setParts && (first!.Length > PersonNames.MaxPart || last!.Length > PersonNames.MaxPart || (middle?.Length ?? 0) > PersonNames.MaxPart))
            return ServiceResult.Fail(400, "Each name can have up to 50 characters.");
        if (setParts && !PersonNames.AllValid(first, middle, last))
            return ServiceResult.Fail(400, PersonNames.Rule);
        if (string.IsNullOrWhiteSpace(fullName) || string.IsNullOrWhiteSpace(email) || role is null)
            return ServiceResult.Fail(400, "Fill in the name, email and role.");
        if (!email.Contains('@'))
            return ServiceResult.Fail(400, "Enter a valid email address.");
        if (!StaffRoles.Contains(role))
            return ServiceResult.Fail(400, "Role must be staff or admin.");
        if (idNumber is not null && !IdNumbers.IsValid(idNumber))
            return ServiceResult.Fail(400, IdNumbers.Rule);

        using var db = _context.CreateConnection();

        // Only staff and admin rows can be managed here. Members are not found on purpose.
        var target = await db.QuerySingleOrDefaultAsync<StaffAccountRowDTO>(
            @"SELECT UserId AS Id, FullName, Email, Username, IdNumber, [Role], IsActive
              FROM [User] WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
            new { id });
        if (target is null) return ServiceResult.Fail(404, "Staff account not found.");

        // An admin cannot lock themselves out or demote themselves. This also means
        // the last active admin can never be removed by the admin screen.
        if (id == actingAdminId && (role != target.Role || !dto.IsActive))
            return ServiceResult.Fail(409, "You cannot change your own role or deactivate your own account.");

        var emailTaken = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(1) FROM [User] WHERE Email = @email AND UserId <> @id",
            new { email, id });
        if (emailTaken > 0)
            return ServiceResult.Fail(409, "That email is already in use.");

        // The ID number of a staff account can be edited. Username follows it (the ID number is the login name).
        // Admin accounts keep their username.
        var newId = role == "staff" ? idNumber : null;
        if (newId is not null)
        {
            var idTaken = await db.ExecuteScalarAsync<int>(
                "SELECT COUNT(1) FROM [User] WHERE (IdNumber = @newId OR Username = @newId) AND UserId <> @id",
                new { newId, id });
            if (idTaken > 0)
                return ServiceResult.Fail(409, "That ID number is already used by another account.");
        }

        try
        {
            await db.ExecuteAsync(
                @"UPDATE [User]
                  SET FullName = @fullName, Email = @email, [Role] = @role, IsActive = @isActive,
                      FirstName  = CASE WHEN @setParts = 1 THEN @first  ELSE FirstName  END,
                      MiddleName = CASE WHEN @setParts = 1 THEN @middle ELSE MiddleName END,
                      LastName   = CASE WHEN @setParts = 1 THEN @last   ELSE LastName   END,
                      IdNumber = COALESCE(@newId, IdNumber),
                      Username = COALESCE(@newId, Username)
                  WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
                new { fullName, email, role, isActive = dto.IsActive, id, newId, setParts, first, middle, last });
        }
        catch (SqlException ex) when (ex.Number is 2627 or 2601)
        {
            return ServiceResult.Fail(409, "That email or ID number is already in use.");
        }

        return ServiceResult.Ok(new
        {
            id,
            fullName,
            email,
            username = newId ?? target.Username,
            idNumber = newId ?? target.IdNumber,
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
            @"SELECT UserId AS Id, FullName, Email, Username, IdNumber, [Role], IsActive
              FROM [User] WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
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
            "UPDATE [User] SET PasswordHash = @hash WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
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
            @"SELECT UserId AS Id, FullName, Email, Username, IdNumber, [Role], IsActive
              FROM [User] WHERE UserId = @id AND [Role] IN ('staff', 'admin')",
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
                "DELETE FROM [User] WHERE UserId = @id AND [Role] = 'staff' AND IsActive = 0", new { id });
        }
        catch (SqlException ex) when (ex.Number == 547)
        {
            // some table still points at this account
            return ServiceResult.Fail(409, "This account has history, so it cannot be deleted. Keep it removed instead.");
        }

        return ServiceResult.Ok(new { id, message = "Staff account deleted." });
    }
}
