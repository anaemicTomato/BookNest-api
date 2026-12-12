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

        // Today shows the clock time, yesterday shows "Yesterday", older shows the date.
        private static string WhenText(DateTime time)
        {
            var today = DateTime.Today;
            if (time.Date == today) return time.ToString("h:mm tt", CultureInfo.InvariantCulture);
            if (time.Date == today.AddDays(-1)) return "Yesterday";
            return time.ToDisplay();
        }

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
            const string historyMessage =
                "This member has borrowing history, so the account cannot be deleted. Keep it deactivated instead.";

            var member = await _userRepository.GetMemberByIdAsync(id);
            if (member == null) return NotFound(new { message = "Member not found." });

            if (member.IsActive)
                return Conflict(new { message = "Deactivate the member first, then you can delete the account." });

            if (await _userRepository.MemberHasHistoryAsync(id))
                return Conflict(new { message = historyMessage });

            if (!await _userRepository.DeleteMemberAsync(id))
                return Conflict(new { message = historyMessage });

            await _activity.LogAsync(User.GetUserId(), $"Deleted member account of {member.FullName}");
            return Ok(new { id, message = "Member account deleted." });
        }
    }
}
