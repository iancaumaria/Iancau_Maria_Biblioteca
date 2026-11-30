using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Biblioteca.Data;
using Biblioteca.Models;

namespace Biblioteca.Controllers;

public class OrdersController : Controller
{
    private readonly LibraryContext _context;

    public OrdersController(LibraryContext context)
    {
        _context = context;
    }

    // GET: Orders
    public async Task<IActionResult> Index(int? customerId)
    {
        ViewData["CustomerList"] = new SelectList(
            _context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", customerId);

        var orders = _context.Order
            .Include(o => o.Book)
            .Include(o => o.Customer)
            .AsNoTracking()
            .AsQueryable();

        if (customerId.HasValue)
            orders = orders.Where(o => o.CustomerID == customerId.Value);

        orders = orders.OrderByDescending(o => o.OrderDate);

        return View(await orders.ToListAsync());
    }

    // GET: Orders/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order
            .Include(o => o.Book)
            .Include(o => o.Customer)
            .FirstOrDefaultAsync(m => m.OrderID == id);
        if (order == null) return NotFound();

        return View(order);
    }

    // GET: Orders/Create
    public IActionResult Create()
    {
        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title");
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name");
        return View(new Order { OrderDate = DateTime.Today });
    }

    // POST: Orders/Create (protejat cu [Bind] împotriva overposting-ului pe entitățile de navigare)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("OrderID,CustomerID,BookID,OrderDate")] Order order)
    {
        ModelState.Remove(nameof(Order.Customer));
        ModelState.Remove(nameof(Order.Book));

        if (ModelState.IsValid)
        {
            _context.Add(order);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title", order.BookID);
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", order.CustomerID);
        return View(order);
    }

    // GET: Orders/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order.FindAsync(id);
        if (order == null) return NotFound();

        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title", order.BookID);
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", order.CustomerID);
        return View(order);
    }

    // POST: Orders/Edit/5 (protejat cu [Bind] împotriva overposting-ului)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, [Bind("OrderID,CustomerID,BookID,OrderDate")] Order order)
    {
        if (id != order.OrderID) return NotFound();

        ModelState.Remove(nameof(Order.Customer));
        ModelState.Remove(nameof(Order.Book));

        if (ModelState.IsValid)
        {
            var existingOrder = await _context.Order.FindAsync(id);
            if (existingOrder == null) return NotFound();

            existingOrder.CustomerID = order.CustomerID;
            existingOrder.BookID = order.BookID;
            existingOrder.OrderDate = order.OrderDate;

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        ViewData["BookID"] = new SelectList(_context.Book.OrderBy(b => b.Title), "ID", "Title", order.BookID);
        ViewData["CustomerID"] = new SelectList(_context.Customer.OrderBy(c => c.Name), "CustomerID", "Name", order.CustomerID);
        return View(order);
    }

    // GET: Orders/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null) return NotFound();

        var order = await _context.Order
            .Include(o => o.Book)
            .Include(o => o.Customer)
            .FirstOrDefaultAsync(m => m.OrderID == id);
        if (order == null) return NotFound();

        return View(order);
    }

    // POST: Orders/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var order = await _context.Order.FindAsync(id);
        if (order != null)
        {
            _context.Order.Remove(order);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }
}