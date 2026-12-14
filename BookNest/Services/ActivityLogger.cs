using BookNest.Data;
using Dapper;
using Microsoft.Extensions.Logging;

namespace BookNest.Services;

// Writes one line to the ActivityLog table ("Ana Reyes - Added book Dracula").
// The admin dashboard shows the latest lines under "Recent system activity".
// A problem here must never break the real action, so errors are only logged.
public class ActivityLogger(DatabaseConnection _context, ILogger<ActivityLogger> logger)
{
    public async Task LogAsync(int userId, string description)
    {
        try
        {
            if (description.Length > 300) description = description[..300];

            using var db = _context.CreateConnection();
            await db.ExecuteAsync(
                @"INSERT INTO ActivityLog (UserId, ActorName, Description)
                  SELECT UserId, FullName, @description FROM [User] WHERE UserId = @userId",
                new { userId, description });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not write to ActivityLog (did you run 005-activity-log.sql?)");
        }
    }
}
