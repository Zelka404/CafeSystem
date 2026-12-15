using Cafe.Data;
using Cafe.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Controllers;

/// <summary>Справочник скидочных карт постоянных клиентов (администратор).</summary>
[Authorize(Roles = "Admin")]
public class DiscountCardsController : Controller
{
    private readonly ApplicationDbContext _db;

    public DiscountCardsController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET: /DiscountCards
    public async Task<IActionResult> Index()
    {
        var cards = await _db.DiscountCards
            .AsNoTracking()
            .OrderBy(c => c.Number)
            .ToListAsync();
        return View(cards);
    }

    // GET: /DiscountCards/Create
    public IActionResult Create()
    {
        return View(new DiscountCard());
    }

    // POST: /DiscountCards/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DiscountCard card)
    {
        if (!ModelState.IsValid)
        {
            return View(card);
        }

        card.Number = card.Number.Trim();
        card.OwnerName = card.OwnerName.Trim();

        var exists = await _db.DiscountCards.AnyAsync(c => c.Number == card.Number);
        if (exists)
        {
            ModelState.AddModelError(nameof(card.Number), "Карта с таким номером уже зарегистрирована");
            return View(card);
        }

        _db.DiscountCards.Add(card);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Карта №{card.Number} зарегистрирована";
        return RedirectToAction(nameof(Index));
    }

    // GET: /DiscountCards/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var card = await _db.DiscountCards.AsNoTracking().FirstOrDefaultAsync(c => c.DiscountCardId == id);
        if (card == null)
        {
            return NotFound();
        }

        return View(card);
    }

    // POST: /DiscountCards/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var card = await _db.DiscountCards.FindAsync(id);
        if (card == null)
        {
            return NotFound();
        }

        var used = await _db.Orders.AnyAsync(o => o.DiscountCardId == id);
        if (used)
        {
            TempData["Error"] = "По карте уже оформлялись заказы — удалить её нельзя";
            return RedirectToAction(nameof(Index));
        }

        _db.DiscountCards.Remove(card);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Карта №{card.Number} удалена";
        return RedirectToAction(nameof(Index));
    }
}
