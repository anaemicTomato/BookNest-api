using BookNest.DTOs;
using BookNest.DTOs.StaffDTOs;
using BookNest.Extensions;
using BookNest.Models;
using BookNest.Repositories.Interfaces;
using BookNest.Services;
using BookNest.Settings;
using Mapster;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BookNest.Controllers
{
    [ApiController]
    [Route("api/staff")]
    [Authorize(Roles = "staff,admin")]
    public class StaffController : ControllerBase
    {
        private readonly IStaffRepository _staffRepository;
        private readonly IUserRepository _userRepository;
        private readonly IBookRepository _bookRepository;
        private readonly ICategoryRepository _categoryRepository;
        private readonly ILoanRepository _loanRepository;
        private readonly IFineRepository _fineRepository;
        private readonly LoanService _loanService;
        private readonly LoanRequestService _requests;
        private readonly MemberAccountService _memberAccounts;
        private readonly ActivityLogger _activity;
        private readonly SettingsService _settings;

        public StaffController(
            IStaffRepository staffRepository,
            IUserRepository userRepository,
            IBookRepository bookRepository,
            ICategoryRepository categoryRepository,
            ILoanRepository loanRepository,
            IFineRepository fineRepository,
            LoanService loanService,
            LoanRequestService requests,
            MemberAccountService memberAccounts,
            ActivityLogger activity,
            SettingsService settings)
        {
            _staffRepository = staffRepository;
            _userRepository = userRepository;
            _bookRepository = bookRepository;
            _categoryRepository = categoryRepository;
            _loanRepository = loanRepository;
            _fineRepository = fineRepository;
            _loanService = loanService;
            _requests = requests;
            _memberAccounts = memberAccounts;
            _activity = activity;
            _settings = settings;
        }

        private static string? Clean(string? s) =>
            string.IsNullOrWhiteSpace(s) ? null : s.Trim();

        // ───────────── DASHBOARD (screen 10) ─────────────

        [HttpGet("dashboard")]
        public async Task<IActionResult> Dashboard()
        {
            var counts = (await _staffRepository.GetDashboardCountsAsync()).Adapt<StaffDashboardDTO>();

            // Loans only store a DATE, so recent activity has a date but no clock time
            var recent = (await _staffRepository.GetRecentActivityAsync(10)).Adapt<List<ActivityRowDTO>>();

            return Ok(new
            {
                counts.ActiveLoans,
                counts.DueToday,
                counts.Overdue,
                counts.ReservationsReady,
                recentActivity = recent.Select(a => new
                {
                    a.Member,
                    a.Book,
                    a.Action,
                    date = a.OccurredAt.ToDisplay(),
                }),
            });
        }

        // ───────────── MEMBERS (screens 11 and 14) ─────────────

        [HttpGet("members")]
        public async Task<IActionResult> Members(string? search)
        {
            var members = await _userRepository.SearchMembersAsync(Clean(search));

            return Ok(members.Adapt<List<StaffMemberDTO>>());
        }

        // A staff member or admin registers a member in person. The account is approved right away.
        [HttpPost("members")]
        public async Task<IActionResult> CreateMember(CreateMemberRequestDTO dto) =>
            (await _memberAccounts.CreateAsync(User.GetUserId(), dto)).ToActionResult();

        // Edit a member's name, email and ID number, and optionally set a new password.
        [HttpPut("members/{id:int}")]
        public async Task<IActionResult> UpdateMember(int id, UpdateMemberRequestDTO dto) =>
            (await _memberAccounts.UpdateAsync(User.GetUserId(), id, dto)).ToActionResult();

        [HttpPut("members/{id:int}/active")]
        public async Task<IActionResult> SetMemberActive(int id, SetActiveRequestDTO dto)
        {
            if (!await _userRepository.SetMemberActiveAsync(id, dto.IsActive))
                return NotFound(new { message = "Member not found." });

            var name = await _userRepository.GetFullNameAsync(id);
            await _activity.LogAsync(User.GetUserId(),
                $"{(dto.IsActive ? "Reactivated" : "Deactivated")} member account of {name}");
            return Ok(new { message = dto.IsActive ? "Member reactivated." : "Member deactivated." });
        }

        // ───────────── ISSUE / RETURN (screens 11 and 12) ─────────────

        // Book picker for the Issue tab (available catalog only)
        [HttpGet("books")]
        public async Task<IActionResult> BookPicker(string? search)
        {
            var books = await _bookRepository.SearchAsync(Clean(search), null, includeArchived: false);

            return Ok(books.Adapt<List<StaffBookPickerDTO>>());
        }

        [HttpPost("loans")]
        public async Task<IActionResult> Issue(IssueRequestDTO dto)
        {
            var member = await _userRepository.GetMemberByIdAsync(dto.UserId);

            if (member == null || member.ApprovalStatus != "approved")
                return NotFound(new { message = "Member not found." });
            if (!member.IsActive)
                return Conflict(new { message = "This member account is deactivated." });

            var result = await _loanService.BorrowAsync(dto.UserId, dto.BookId);
            if (result.Success)
            {
                var book = await _bookRepository.GetByIdAsync(dto.BookId);
                await _activity.LogAsync(User.GetUserId(), $"Issued \"{book?.Title}\" to {member.FullName}");
            }
            return result.ToActionResult();
        }

        // Open loans: used by the Return tab search and its summary
        [HttpGet("loans")]
        public async Task<IActionResult> OpenLoans(string? search)
        {
            var loans = await _loanRepository.SearchOpenAsync(Clean(search));
            var rate = (await _settings.GetAsync()).FineRatePerDay;

            return Ok(loans.Adapt<List<StaffLoanRowDTO>>().Select(r => new
            {
                r.LoanId,
                r.Id,
                r.Title,
                r.Author,
                r.MemberId,
                r.Member,
                borrowedAt = r.BorrowedAt.ToDisplay(),
                dueDate = r.DueDate.ToDisplay(),
                r.DaysLate,
                projectedFine = r.DaysLate * rate,
                finePerDay = rate,
            }));
        }

        // null = staff may return any member's loan
        [HttpPost("loans/{loanId:int}/return")]
        public async Task<IActionResult> Return(int loanId)
        {
            var result = await _loanService.ReturnAsync(loanId, null);
            if (result.Success)
            {
                var loan = await _loanRepository.GetByIdAsync(loanId);
                await _activity.LogAsync(User.GetUserId(), $"Returned \"{loan?.Title}\" from {loan?.MemberName}");
            }
            return result.ToActionResult();
        }

        [HttpPost("fines/{fineId:int}/pay")]
        public async Task<IActionResult> PayFine(int fineId)
        {
            return await _fineRepository.MarkPaidAsync(fineId) switch
            {
                FinePayOutcome.Paid => Ok(new { message = "Fine marked as paid." }),
                FinePayOutcome.NotFound => NotFound(new { message = "Fine not found." }),
                _ => Conflict(new { message = "This fine is already paid." }),
            };
        }

        // ───────────── MANAGE BOOKS (screen 13) ─────────────

        [HttpGet("books/all")]
        public async Task<IActionResult> AllBooks(string? search)
        {
            var books = await _bookRepository.SearchAsync(Clean(search), null, includeArchived: true);

            return Ok(books.Adapt<List<StaffBookRowDTO>>());
        }

        [HttpPost("books")]
        public async Task<IActionResult> AddBook(BookRequestDTO dto)
        {
            var error = await ValidateBookAsync(dto);
            if (error is not null) return BadRequest(new { message = error });

            var id = await _bookRepository.CreateAsync(ToBook(dto, 0));
            if (id is null) return Conflict(new { message = "A book with that ISBN already exists." });

            await _activity.LogAsync(User.GetUserId(),
                $"Added {dto.TotalCopies} {(dto.TotalCopies == 1 ? "copy" : "copies")} of \"{dto.Title.Trim()}\"");
            return StatusCode(201, new { id, message = "Book added." });
        }

        [HttpPut("books/{id:int}")]
        public async Task<IActionResult> EditBook(int id, BookRequestDTO dto)
        {
            var error = await ValidateBookAsync(dto);
            if (error is not null) return BadRequest(new { message = error });

            var outcome = await _bookRepository.UpdateAsync(ToBook(dto, id));
            switch (outcome)
            {
                case BookSaveOutcome.NotFound:
                    return NotFound(new { message = "Book not found." });
                case BookSaveOutcome.DuplicateIsbn:
                    return Conflict(new { message = "A book with that ISBN already exists." });
                case BookSaveOutcome.CopiesBelowLoaned:
                    return Conflict(new { message = "Total copies cannot be lower than the number currently on loan." });
            }

            await _activity.LogAsync(User.GetUserId(), $"Edited book \"{dto.Title.Trim()}\"");
            return Ok(new { message = "Book updated." });
        }

        private async Task<string?> ValidateBookAsync(BookRequestDTO dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Title) || string.IsNullOrWhiteSpace(dto.Author)
                || string.IsNullOrWhiteSpace(dto.Isbn))
                return "Title, author and ISBN are required.";
            if (dto.TotalCopies < 1)
                return "Copies must be at least 1.";

            return await _categoryRepository.ExistsAsync(dto.CategoryId) ? null : "Choose a valid category.";
        }

        // DTO -> model. A new book starts with every copy available.
        private static Book ToBook(BookRequestDTO dto, int id)
        {
            var book = dto.Adapt<Book>();
            book.Id = id;
            book.Title = book.Title.Trim();
            book.Author = book.Author.Trim();
            book.Isbn = book.Isbn.Trim();
            book.AvailableCopies = book.TotalCopies;
            return book;
        }

        // ───────────── BORROW / RETURN REQUESTS ─────────────
        // Members send these from the catalog and My Books. Staff approve them on Issue & Return.

        [HttpGet("requests/counts")]
        public async Task<IActionResult> RequestCounts() => Ok(await _requests.CountsAsync());

        // type = borrow or return. Pending requests grouped by member.
        [HttpGet("requests")]
        public async Task<IActionResult> Requests(string type)
        {
            if (type != "borrow" && type != "return")
                return BadRequest(new { message = "Type must be borrow or return." });

            return Ok(await _requests.GetGroupedAsync(type));
        }

        [HttpPost("requests/approve")]
        public async Task<IActionResult> ApproveRequests(ApproveRequestsDTO dto) =>
            (await _requests.ApproveAsync(User.GetUserId(), dto.RequestIds)).ToActionResult();

        // ───────────── LIBRARY SETTINGS (Issue & Return -> Settings) ─────────────

        [HttpGet("settings")]
        public async Task<IActionResult> GetSettings()
        {
            var s = await _settings.GetAsync();
            return Ok(new { s.LoanDays, s.FineRatePerDay, s.MaxActiveLoans });
        }

        [HttpPut("settings")]
        public async Task<IActionResult> SaveSettings(UpdateSettingsRequestDTO dto) =>
            (await _settings.UpdateAsync(User.GetUserId(), dto)).ToActionResult();

        // ───────────── CATEGORIES (Book Management -> Edit categories) ─────────────

        [HttpPost("categories")]
        public async Task<IActionResult> AddCategory(CategoryRequestDTO dto)
        {
            var name = Clean(dto.Name);
            if (name is null || name.Length > 100)
                return BadRequest(new { message = "Enter a category name (up to 100 characters)." });

            var id = await _categoryRepository.CreateAsync(name);
            if (id is null) return Conflict(new { message = "A category with that name already exists." });

            await _activity.LogAsync(User.GetUserId(), $"Added category \"{name}\"");
            return StatusCode(201, new { id, name, bookCount = 0, message = "Category added." });
        }

        [HttpPut("categories/{id:int}")]
        public async Task<IActionResult> RenameCategory(int id, CategoryRequestDTO dto)
        {
            var name = Clean(dto.Name);
            if (name is null || name.Length > 100)
                return BadRequest(new { message = "Enter a category name (up to 100 characters)." });

            switch (await _categoryRepository.RenameAsync(id, name))
            {
                case CategorySaveOutcome.NotFound:
                    return NotFound(new { message = "Category not found." });
                case CategorySaveOutcome.DuplicateName:
                    return Conflict(new { message = "A category with that name already exists." });
            }

            await _activity.LogAsync(User.GetUserId(), $"Renamed a category to \"{name}\"");
            return Ok(new { id, name, message = "Category saved." });
        }

        // Only a category without books can be deleted
        [HttpDelete("categories/{id:int}")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            switch (await _categoryRepository.DeleteEmptyAsync(id))
            {
                case CategoryDeleteOutcome.NotFound:
                    return NotFound(new { message = "Category not found." });
                case CategoryDeleteOutcome.HasBooks:
                    return Conflict(new { message = "This category still has books. Move or delete them first." });
            }

            await _activity.LogAsync(User.GetUserId(), "Deleted a category");
            return Ok(new { id, message = "Category deleted." });
        }

        // ───────────── REPORTS (screen 15) ─────────────
        // from / to are optional (yyyy-MM-dd) and filter by the date the book was borrowed.

        [HttpGet("reports/active-loans")]
        public async Task<IActionResult> ActiveLoansReport(DateTime? from, DateTime? to)
        {
            var loans = await _loanRepository.GetActiveAsync(from, to);

            return Ok(loans.Adapt<List<ActiveLoanReportDTO>>()
                .Select(r => new { r.LoanId, r.Member, r.Title, dueDate = r.DueDate.ToDisplay() }));
        }

        // Overdue is "right now", so the date range does not apply
        [HttpGet("reports/overdue")]
        public async Task<IActionResult> OverdueReport()
        {
            var loans = await _loanRepository.GetOverdueAsync();

            return Ok(loans.Adapt<List<OverdueReportDTO>>());
        }

        [HttpGet("reports/popular")]
        public async Task<IActionResult> PopularReport(DateTime? from, DateTime? to)
        {
            var books = await _loanRepository.GetPopularAsync(from, to);

            return Ok(books.Adapt<List<PopularBookDTO>>());
        }
    }
}