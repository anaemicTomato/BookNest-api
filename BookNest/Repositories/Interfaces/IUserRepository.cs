using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    public interface IUserRepository
    {
        // Staff and admins, active and removed. PasswordHash is not loaded.
        Task<IEnumerable<User>> GetStaffAsync(string? search);

        // Approved members with their books out, overdue flag and unpaid fines
        Task<IEnumerable<MemberOverview>> SearchMembersAsync(string? search);

        // Members who registered and are waiting for staff approval
        Task<IEnumerable<User>> GetPendingMembersAsync();

        // false when there is no member with this id
        Task<bool> SetMemberActiveAsync(int id, bool isActive);

        // null when there is no member with this id
        Task<User?> GetMemberByIdAsync(int id);

        // Login lookup: an active account by username, PasswordHash included. null if none.
        Task<User?> GetActiveByUsernameAsync(string username);

        Task<bool> UsernameOrEmailExistsAsync(string username, string email);

        // Returns the new id, or null when the username or email is already taken
        Task<int?> CreateAsync(User user);

        // Approves or rejects a member who is still "pending".
        // Returns the member's name, or null when nobody was pending with this id.
        Task<string?> DecidePendingMemberAsync(int id, string approvalStatus);

        Task<string?> GetFullNameAsync(int id);

        // Any loan or reservation, past or present
        Task<bool> MemberHasHistoryAsync(int id);

        // Deletes a deactivated member. false = the database refused (history appeared meanwhile).
        Task<bool> DeleteMemberAsync(int id);
    }
}
