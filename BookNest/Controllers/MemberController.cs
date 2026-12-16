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

            var loans = await _loanRepository.GetCurrentByUserAsync(userId);
            var unpaidFines = await _fineRepository.GetUnpaidTotalAsync(userId);
            var arrivals = await _bookRepository.GetNewArrivalsAsync(6);

            return Ok(new
            {
                unpaidFines,
                borrowed = loans.Adapt<List<BorrowedRowDTO>>().Select(ToJson),
                newArrivals = arrivals.Adapt<List<ArrivalRowDTO>>(),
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

            var deadlines = await _loanRepository.GetCurrentByUserAsync(userId);
            var holds = await _reservationRepository.GetOpenByUserAsync(userId);
            var fines = (await _fineRepository.GetUnpaidByUserAsync(userId))
                .Adapt<List<FineRowDTO>>();

            return Ok(new
            {
                deadlines = deadlines.Adapt<List<BorrowedRowDTO>>().Select(ToJson),
                holds = holds.Adapt<List<HoldRowDTO>>(),
                fines,
                totalUnpaid = fines.Sum(f => f.Amount),
                finePerDay = (await _settings.GetAsync()).FineRatePerDay,
            });
        }

        // A member does not return directly any more: this sends a request that staff approve
        [HttpPost("loans/{loanId:int}/return-request")]
        public async Task<IActionResult> RequestReturn(int loanId) =>
            (await _requests.RequestReturnAsync(User.GetUserId(), loanId)).ToActionResult();
    }
}