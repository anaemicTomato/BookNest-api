using BookNest.Data;
using BookNest.DTOs;
using BookNest.Settings;
using Dapper;
using Microsoft.Extensions.Options;

namespace BookNest.Services;

// Loan rules that staff and admins can change in the app (Issue & Return -> Settings).
// They live in the one-row LibrarySetting table (006-major-update.sql).
// If that table or row is missing, the LoanSettings values from appsettings.json are used.
public class SettingsService(DatabaseConnection _context, IOptions<LoanSettings> defaults, ActivityLogger activity)
{
    public async Task<LoanSettings> GetAsync()
    {
        try
        {
            using var db = _context.CreateConnection();
            var row = await db.QuerySingleOrDefaultAsync<LoanSettings>(
                "SELECT LoanDays, FineRatePerDay, MaxActiveLoans FROM LibrarySetting WHERE SettingId = 1");
            if (row is not null) return row;
        }
        catch (Microsoft.Data.SqlClient.SqlException)
        {
            // table not created yet (006 not run): fall back to appsettings.json
        }
        return defaults.Value;
    }

    public async Task<ServiceResult> UpdateAsync(int userId, UpdateSettingsRequestDTO dto)
    {
        if (dto.LoanDays < 1 || dto.LoanDays > 365)
            return ServiceResult.Fail(400, "Loan duration must be between 1 and 365 days.");
        if (dto.FineRatePerDay < 0 || dto.FineRatePerDay > 100000)
            return ServiceResult.Fail(400, "The fine per day cannot be negative.");
        if (dto.MaxActiveLoans < 1 || dto.MaxActiveLoans > 1000)
            return ServiceResult.Fail(400, "Each member must be allowed at least 1 book.");

        using var db = _context.CreateConnection();
        var changed = await db.ExecuteAsync(
            @"UPDATE LibrarySetting
              SET LoanDays = @LoanDays, FineRatePerDay = @FineRatePerDay, MaxActiveLoans = @MaxActiveLoans
              WHERE SettingId = 1",
            dto);
        if (changed == 0)
            await db.ExecuteAsync(
                @"INSERT INTO LibrarySetting (SettingId, LoanDays, FineRatePerDay, MaxActiveLoans)
                  VALUES (1, @LoanDays, @FineRatePerDay, @MaxActiveLoans)",
                dto);

        await activity.LogAsync(userId, "Changed the library settings");
        return ServiceResult.Ok(new
        {
            loanDays = dto.LoanDays,
            fineRatePerDay = dto.FineRatePerDay,
            maxActiveLoans = dto.MaxActiveLoans,
            message = "Settings saved.",
        });
    }
}
