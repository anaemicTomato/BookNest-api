using BookNest.Models;

namespace BookNest.Repositories.Interfaces
{
    public interface IUserRepository
    {
        // Staff and admins, active and removed. PasswordHash is not loaded.
        Task<IEnumerable<User>> GetStaffAsync(string? search);

        // Approved members with their books out, overdue flag and unpaid fines
        Task<IEnumerable<MemberOverview>> SearchMembersAsync(string? search);

        // false when there is no member with this id
        Task<bool> SetMemberActiveAsync(int id, bool isActive);

        // null when there is no member with this id
        Task<User?> GetMemberByIdAsync(int id);

        // Login lookup: an active account by username or ID number, PasswordHash included. null if none.
        Task<User?> GetActiveByUsernameAsync(string username);

        Task<bool> UsernameOrEmailExistsAsync(string username, string email);

        // Returns the new id, or null when the username or email is already taken
        Task<int?> CreateAsync(User user);

        Task<string?> GetFullNameAsync(int id);

        // Any loan or reservation, past or present
        Task<bool> MemberHasHistoryAsync(int id);

        // Deletes a deactivated member. false = the database refused (history appeared meanwhile).
        Task<bool> DeleteMemberAsync(int id);
    }
}
