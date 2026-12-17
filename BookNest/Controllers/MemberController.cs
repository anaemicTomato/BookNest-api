using BookNest.DTOs;
using BookNest.Extensions;
using BookNest.Repositories.Interfaces;
using BookNest.Services;
using BookNest.Settings;
using Mapster;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace BookNest.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize(Roles = "member")]
    public class MemberController : ControllerBase
    {
        private readonly ILoanRepository _loanRepository;
        private readonly IFineRepository _fineRepository;
        private readonly IReservationRepository _reservationRepository;
        private readonly IBookRepository _bookRepository;
        private readonly LoanRequestService _requests;
        private readonly SettingsService _settings;

        public MemberController(
            ILoanRepository loanRepository,
            IFineRepository fineRepository,
            IReservationRepository reservationRepository,
            IBookRepository bookRepository,
            LoanRequestService requests,
            SettingsService settings)
        {
            _loanRepository = loanRepository;
            _fineRepository = fineRepository;
            _reservationRepository = reservationRepository;
            _bookRepository = bookRepository;
            _requests = requests;
            _settings = settings;
        }

        private static object ToJson(BorrowedRowDTO b) => new
        {
            b.LoanId,
            b.Id,
            b.Title,
            b.Author,
            borrowedAt = b.BorrowedAt.ToDisplay(),
            dueDate = b.DueDate.ToDisplay(),
            b.DaysLeft,
            b.ReturnRequested,
        };

        [HttpGet("dashboard")]
        public async Task<IActionResult> Dashboard()
        {
            var userId = User.GetUserId();
            var rate = (await _settings.GetAsync()).FineRatePerDay;

            var loans = (await _loanRepository.GetCurrentByUserAsync(userId)).ToList();
            var unpaidRecorded = await _fineRepository.GetUnpaidTotalAsync(userId);

            // Accruing fines for books still out and overdue
            var accruing = loans
                .Where(l => l.DaysLeft < 0)
                .Sum(l => Math.Abs(l.DaysLeft) * rate);

            return Ok(new
            {
                unpaidFines = unpaidRecorded + accruing,
                borrowed = loans.Adapt<List<BorrowedRowDTO>>().Select(ToJson),
                newArrivals = (await _bookRepository.GetNewArrivalsAsync(6)).Adapt<List<ArrivalRowDTO>>(),
            });
        }

        [HttpGet("loans")]
        public async Task<IActionResult> CurrentLoans()
        {
            var loans = await _loanRepository.GetCurrentByUserAsync(User.GetUserId());

            return Ok(loans.Adapt<List<BorrowedRowDTO>>().Select(ToJson));
        }

        // Borrow requests that staff have not approved yet
        [HttpGet("borrow-requests")]
        public async Task<IActionResult> BorrowRequests() =>
            Ok(await _requests.GetMyBorrowRequestsAsync(User.GetUserId()));

        [HttpGet("history")]
        public async Task<IActionResult> History()
        {
            var loans = await _loanRepository.GetHistoryByUserAsync(User.GetUserId());

            return Ok(loans.Adapt<List<HistoryRowDTO>>().Select(h => new
            {
                h.LoanId,
                h.Id,
                h.Title,
                h.Author,
                borrowedAt = h.BorrowedAt.ToDisplay(),
                returnedAt = h.ReturnedAt.ToDisplay(),
                h.WasLate,
            }));
        }

        [HttpGet("loan-status")]
        public async Task<IActionResult> LoanStatus()
        {
            var userId = User.GetUserId();
            var rate = (await _settings.GetAsync()).FineRatePerDay;

            var deadlines = (await _loanRepository.GetCurrentByUserAsync(userId)).ToList();
            var holds = await _reservationRepository.GetOpenByUserAsync(userId);

            var recorded = (await _fineRepository.GetUnpaidByUserAsync(userId))
                .Adapt<List<FineRowDTO>>()
                .Select(f => new
                {
                    f.FineId,
                    f.Title,
                    f.Amount,
                    f.DaysLate,
                    isAccruing = false
                });

            // Live fines for still-borrowed overdue books (no Fine row yet)
            var accruing = deadlines
                .Where(l => l.DaysLeft < 0)
                .Select(l => new
                {
                    FineId = 0,                         // not yet recorded
                    Title = l.Title,
                    Amount = Math.Abs(l.DaysLeft) * rate,
                    DaysLate = Math.Abs(l.DaysLeft),
                    isAccruing = true
                });

            var fines = recorded.Concat(accruing).ToList();

            return Ok(new
            {
                deadlines = deadlines.Adapt<List<BorrowedRowDTO>>().Select(ToJson),
                holds = holds.Adapt<List<HoldRowDTO>>(),
                fines,
                totalUnpaid = fines.Sum(f => f.Amount),
                finePerDay = rate,
            });
        }

        // A member does not return directly any more: this sends a request that staff approve
        [HttpPost("loans/{loanId:int}/return-request")]
        public async Task<IActionResult> RequestReturn(int loanId) =>
            (await _requests.RequestReturnAsync(User.GetUserId(), loanId)).ToActionResult();

        [HttpDelete("borrow-requests/{requestId:int}")]
        public async Task<IActionResult> CancelBorrowRequest(int requestId) =>
            (await _requests.CancelBorrowAsync(User.GetUserId(), requestId)).ToActionResult();
            
        [HttpDelete("loans/{loanId:int}/return-request")]
        public async Task<IActionResult> CancelReturnRequest(int loanId) =>
            (await _requests.CancelReturnAsync(User.GetUserId(), loanId)).ToActionResult();
    }
}