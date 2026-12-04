using Biblioteca.Data;
using Biblioteca.Models;
using Biblioteca.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.ML;
using System.Diagnostics;

namespace Biblioteca.Controllers;

public class BooksController : Controller
{
    private readonly LibraryContext _context;
    private readonly ILogger<BooksController> _logger;
    public record SuggestGenreRequest(string Description);

    [HttpPost]
    public IActionResult SuggestGenre([FromBody] SuggestGenreRequest req,
        [FromServices] PredictionEnginePool<BookText, GenrePrediction> pool)
    {
        if (string.IsNullOrWhiteSpace(req.Description))
            return BadRequest("Descrierea este goală.");
        var p = pool.Predict("GenreClassifier", new BookText { Description = req.Description });
        return Json(new { genre = p.Genre, confidence = p.Score.Max() });
    }


    public BooksController(LibraryContext context, ILogger<BooksController> logger)
    {
        _context = context;
        _logger = logger;
    }

    // GET: BOOKS
    public async Task<IActionResult> Index(string? sortOrder, string? currentFilter,
                                           string? searchString, int? publisherId, int? pageNumber)
    {
        ViewData["CurrentSort"] = sortOrder;
        ViewData["TitleSortParm"] = sortOrder == "title" ? "title_desc" : "title";
        ViewData["AuthorSortParm"] = sortOrder == "author" ? "author_desc" : "author";
        ViewData["PriceSortParm"] = sortOrder == "price" ? "price_desc" : "price";

        if (searchString != null) pageNumber = 1;
        else searchString = currentFilter;

        ViewData["CurrentFilter"] = searchString;
        ViewData["CurrentPublisher"] = publisherId;
        ViewData["PublisherList"] = new SelectList(
            _context.Publisher.OrderBy(p => p.Name), "ID", "Name", publisherId);

        var books = _context.Book.AsQueryable();

        if (!string.IsNullOrEmpty(searchString))
            books = books.Where(b => b.Title.Contains(searchString));

        if (publisherId.HasValue)
            books = books.Where(b => b.Publishers.Any(p => p.ID == publisherId.Value));

        books = sortOrder switch
        {
            "title" => books.OrderBy(b => b.Title),
            "title_desc" => books.OrderByDescending(b => b.Title),
            "author" => books.OrderBy(b => b.Author!.LastName).ThenBy(b => b.Author!.FirstName),
            "author_desc" => books.OrderByDescending(b => b.Author!.LastName).ThenByDescending(b => b.Author!.FirstName),
            "price" => books.OrderBy(b => b.Price),
            "price_desc" => books.OrderByDescending(b => b.Price),
            _ => books.OrderByDescending(b => b.Year) // [V2 = B0] an, descrescător
        };

        var rows = books.Select(b => new BookListItem(
            b.ID,
            b.Title,
            b.Author != null ? b.Author.FirstName + " " + b.Author.LastName : "",
            b.Genre != null ? b.Genre.Name : "",
            b.Price,
            b.Orders.Count));

        const int pageSize = 6; // [V1 = A1] 6 cărți pe pagină
        return View(await PaginatedList<BookListItem>.CreateAsync(rows, pageNumber ?? 1, pageSize));
    }
    // GET: BOOKS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var book = await _context.Book
            .Include(b => b.Author)
            .Include(b => b.Genre)
            .Include(b => b.Orders).ThenInclude(o => o.Customer)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null) return NotFound();

        return View(book);
    }

    // GET: BOOKS/Create
    public IActionResult Create()
    {
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName");
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name");
        return View();
    }

    // POST: BOOKS/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("ID,Title,Year,Price,Description,AuthorID,GenreID")] Book book)
    {
        if (ModelState.IsValid)
        {
            _context.Add(book);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName", book.AuthorID);
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name", book.GenreID);
        return View(book);
    }

    // GET: Books/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();
        var book = await _context.Book.FindAsync(id);
        if (book == null) return NotFound();

        var vm = new BookEditViewModel
        {
            ID = book.ID,
            Title = book.Title,
            Year = book.Year,
            Price = book.Price,
            AuthorID = book.AuthorID,
            GenreID = book.GenreID
        };
        ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName", book.AuthorID);
        ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name", book.GenreID);
        return View(vm);
    }

    // POST: Books/Edit/5 (Protejat cu ViewModel)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BookEditViewModel vm)
    {
        if (id != vm.ID) return NotFound();
        if (!ModelState.IsValid)
        {
            ViewData["AuthorID"] = new SelectList(_context.Author.OrderBy(a => a.LastName), "ID", "FullName", vm.AuthorID);
            ViewData["GenreID"] = new SelectList(_context.Genre.OrderBy(g => g.Name), "ID", "Name", vm.GenreID);
            return View(vm);
        }

        var book = await _context.Book.FindAsync(id);
        if (book == null) return NotFound();

        book.Title = vm.Title;
        book.Year = vm.Year;
        book.Price = vm.Price;
        book.AuthorID = vm.AuthorID;
        book.GenreID = vm.GenreID;

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    // GET: BOOKS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var book = await _context.Book
            .FirstOrDefaultAsync(m => m.ID == id);
        if (book == null) return NotFound();

        return View(book);
    }

    // POST: BOOKS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var book = await _context.Book.FindAsync(id);
        if (book != null)
        {
            _context.Book.Remove(book);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool BookExists(int? id)
    {
        return _context.Book.Any(e => e.ID == id);
    }
}