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
        private readonly LoanService _loanService;
        private readonly LoanSettings _loanSettings;

        public MemberController(
            ILoanRepository loanRepository,
            IFineRepository fineRepository,
            IReservationRepository reservationRepository,
            IBookRepository bookRepository,
            LoanService loanService,
            IOptions<LoanSettings> loanOptions)
        {
            _loanRepository = loanRepository;
            _fineRepository = fineRepository;
            _reservationRepository = reservationRepository;
            _bookRepository = bookRepository;
            _loanService = loanService;
            _loanSettings = loanOptions.Value;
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
                finePerDay = _loanSettings.FineRatePerDay,
            });
        }

        [HttpPost("loans/{loanId:int}/return")]
        public async Task<IActionResult> Return(int loanId) =>
            (await _loanService.ReturnAsync(loanId, User.GetUserId())).ToActionResult();
    }
}