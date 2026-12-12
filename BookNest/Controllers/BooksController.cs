using BookNest.DTOs;
using BookNest.Extensions;
using BookNest.Repositories.Interfaces;
using BookNest.Services;
using Mapster;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookNest.Controllers;

[ApiController]
[Route("api/books")]
[Authorize]
public class BooksController : ControllerBase
{
    private readonly IBookRepository _bookRepository;
    private readonly ICategoryRepository _categoryRepository;
    private readonly LoanService _loanService;

    public BooksController(
        IBookRepository bookRepository,
        ICategoryRepository categoryRepository,
        LoanService loanService)
    {
        _bookRepository = bookRepository;
        _categoryRepository = categoryRepository;
        _loanService = loanService;
    }

    [HttpGet("/api/categories")]   // the leading slash makes this route absolute
    public async Task<IActionResult> Categories()
    {
        var categories = await _categoryRepository.GetAllAsync();

        return Ok(categories.Adapt<List<CategoryItemDTO>>());
    }

    [HttpGet]
    public async Task<IActionResult> List(string? search, int? categoryId)
    {
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var books = await _bookRepository.SearchAsync(search, categoryId, includeArchived: false);

        return Ok(books.Adapt<List<BookListItemDTO>>());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var book = await _bookRepository.GetDetailsAsync(id, User.GetUserId());

        if (book == null)
        {
            return NotFound(new { message = "Book not found." });
        }

        return Ok(book.Adapt<BookDetailDTO>());
    }

    [HttpPost("{id:int}/borrow")]
    [Authorize(Roles = "member")]
    public async Task<IActionResult> Borrow(int id) =>
        (await _loanService.BorrowAsync(User.GetUserId(), id)).ToActionResult();

    [HttpPost("{id:int}/reserve")]
    [Authorize(Roles = "member")]
    public async Task<IActionResult> Reserve(int id) =>
        (await _loanService.ReserveAsync(User.GetUserId(), id)).ToActionResult();
}
