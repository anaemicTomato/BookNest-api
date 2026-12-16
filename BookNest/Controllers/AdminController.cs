using BookNest.DTOs;
using BookNest.Extensions;
using BookNest.Repositories.Interfaces;
using BookNest.Services;
using Mapster;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace BookNest.Controllers
{
    [ApiController]
    [Route("api/admin")]
    [Authorize(Roles = "admin")]
    public class AdminController : ControllerBase
    {
        private readonly IAdminRepository _adminRepository;
        private readonly IBookRepository _bookRepository;
        private readonly IUserRepository _userRepository;
        private readonly StaffAccountService _staffService;
        private readonly ActivityLogger _activity;

        public AdminController(
            IAdminRepository adminRepository,
            IBookRepository bookRepository,
            IUserRepository userRepository,
            StaffAccountService staffService,
            ActivityLogger activity)
        {
            _adminRepository = adminRepository;
            _bookRepository = bookRepository;
            _userRepository = userRepository;
            _staffService = staffService;
            _activity = activity;
        }

        // ---------- Screen 16: System metrics ----------

        [HttpGet("metrics")]
        public async Task<IActionResult> Metrics()
        {
            var metrics = (await _adminRepository.GetMetricsAsync()).Adapt<AdminMetricsDTO>();

            metrics.LoansPerMonth = (await _adminRepository.GetLoansPerMonthAsync())
                .Adapt<List<LoansPerMonthDTO>>();
            metrics.BooksByCategory = (await _adminRepository.GetBooksByCategoryAsync())
                .Adapt<List<BooksByCategoryDTO>>();

            // "Recent system activity" card: the 8 newest lines of the ActivityLog table
            var activity = await _adminRepository.GetLatestActivityAsync(8);
            metrics.RecentActivity = activity.Select(a =>
            {
                var item = a.Adapt<ActivityItemDTO>();
                item.Time = WhenText(a.CreatedAt);
                return item;
            }).ToList();

            return Ok(metrics);
        }

        // Every log line shows its date and clock time, e.g. "Dec 16, 2026, 9:20 AM"
        private static string WhenText(DateTime time) =>
            time.ToString("MMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture);

        // ---------- Screen 17: Manage Staff ----------

        // Staff and admins, active and removed. React shows IsActive as Active / Removed.
        [HttpGet("staff")]
        public async Task<IActionResult> StaffList(string? search)
        {
            search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

            var staff = await _userRepository.GetStaffAsync(search);

            return Ok(staff.Adapt<List<StaffAccountRowDTO>>());
        }

        [HttpPost("staff")]
        public async Task<IActionResult> CreateStaff(CreateStaffRequestDTO dto)
        {
            var result = await _staffService.CreateAsync(dto);
            if (result.Success)
                await _activity.LogAsync(User.GetUserId(), $"Created staff account for {dto.FullName?.Trim()}");
            return result.ToActionResult();
        }

        [HttpPut("staff/{id:int}")]
        public async Task<IActionResult> UpdateStaff(int id, UpdateStaffRequestDTO dto)
        {
            var result = await _staffService.UpdateAsync(User.GetUserId(), id, dto);
            if (result.Success)
                await _activity.LogAsync(User.GetUserId(), $"Updated staff account of {dto.FullName?.Trim()}");
            return result.ToActionResult();
        }

        // The Remove / Restore buttons. "Remove" sets IsActive = 0 so history is kept.
        [HttpPut("staff/{id:int}/active")]
        public async Task<IActionResult> SetStaffActive(int id, SetStaffActiveRequestDTO dto)
        {
            var result = await _staffService.SetActiveAsync(User.GetUserId(), id, dto.IsActive);
            if (result.Success)
            {
                var name = await _userRepository.GetFullNameAsync(id);
                await _activity.LogAsync(User.GetUserId(),
                    $"{(dto.IsActive ? "Restored" : "Removed")} staff account of {name}");
            }
            return result.ToActionResult();
        }

        // Set a new temporary password for a staff account (edit form).
        [HttpPut("staff/{id:int}/password")]
        public async Task<IActionResult> ResetStaffPassword(int id, ResetStaffPasswordRequestDTO dto)
        {
            var result = await _staffService.ResetPasswordAsync(id, dto.NewPassword);
            if (result.Success)
            {
                var name = await _userRepository.GetFullNameAsync(id);
                await _activity.LogAsync(User.GetUserId(), $"Reset the password of {name}");
            }
            return result.ToActionResult();
        }

        // The Delete button on a removed staff account. Permanent, so it asks first in React.
        [HttpDelete("staff/{id:int}")]
        public async Task<IActionResult> DeleteStaff(int id)
        {
            var name = await _userRepository.GetFullNameAsync(id);   // read before it is deleted

            var result = await _staffService.DeleteAsync(User.GetUserId(), id);
            if (result.Success)
                await _activity.LogAsync(User.GetUserId(), $"Deleted staff account of {name}");
            return result.ToActionResult();
        }

        // ---------- Screen 18: Manage Books (admin only part) ----------
        // The list, add and edit actions are the staff module's endpoints in StaffController
        // (GET /api/staff/books/all, POST /api/staff/books, PUT /api/staff/books/{id});
        // admins are allowed on every /api/staff endpoint. Only archive / restore lives here.

        [HttpPut("books/{id:int}/archive")]
        public async Task<IActionResult> Archive(int id, ArchiveBookRequestDTO dto)
        {
            var book = await _bookRepository.GetByIdAsync(id);
            if (book == null) return NotFound(new { message = "Book not found." });

            await _bookRepository.SetArchivedAsync(id, dto.IsArchived);

            await _activity.LogAsync(User.GetUserId(),
                $"{(dto.IsArchived ? "Archived" : "Restored")} book \"{book.Title}\"");

            return Ok(new
            {
                id,
                isArchived = dto.IsArchived,
                message = dto.IsArchived ? "Book archived. Its loan history is kept." : "Book restored to the catalog.",
            });
        }

        // ---------- Delete buttons (admin only) ----------
        // A delete is permanent, so it is only allowed for a book / member that is already
        // archived / deactivated AND has no loan or reservation history. History is never
        // erased: reports and fines depend on it. Otherwise the answer is a clear 409 message.

        [HttpDelete("books/{id:int}")]
        public async Task<IActionResult> DeleteBook(int id)
        {
            const string historyMessage =
                "This book has loan or reservation history, so it cannot be deleted. Keep it archived instead.";

            var book = await _bookRepository.GetByIdAsync(id);
            if (book == null) return NotFound(new { message = "Book not found." });

            if (!book.IsArchived)
                return Conflict(new { message = "Archive the book first, then you can delete it." });

            if (await _bookRepository.HasHistoryAsync(id))
                return Conflict(new { message = historyMessage });

            if (!await _bookRepository.DeleteArchivedAsync(id))
                return Conflict(new { message = historyMessage });

            await _activity.LogAsync(User.GetUserId(), $"Deleted book \"{book.Title}\"");
            return Ok(new { id, message = "Book deleted." });
        }

        [HttpDelete("members/{id:int}")]
        public async Task<IActionResult> DeleteMember(int id)
        {
            var member = await _userRepository.GetMemberByIdAsync(id);
            if (member == null) return NotFound(new { message = "Member not found." });

            if (member.IsActive)
                return Conflict(new { message = "Deactivate the member first, then you can delete the account." });

            // A member who still has borrowed books cannot be deleted, active or not. Returned books do not matter.
            if (await _userRepository.MemberHasOpenLoansAsync(id))
                return Conflict(new { message = "Can't delete this member because he/she has borrowed books. The books must be returned first." });

            // Their requests, fines, loan history and reservations are deleted with the account
            if (!await _userRepository.DeleteMemberAsync(id))
                return Conflict(new { message = "The member could not be deleted. Please try again." });

            await _activity.LogAsync(User.GetUserId(), $"Deleted member account of {member.FullName}");
            return Ok(new { id, message = "Member account deleted." });
        }
    }
}
