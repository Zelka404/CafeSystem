using Cafe.Data;
using Cafe.Models;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Controllers;

/// <summary>
/// Ведение справочника блюд и напитков (администратор) и управление
/// состояниями блюда по диаграмме состояний (раздел 2.8 записки).
/// </summary>
[Authorize(Roles = "Admin")]
public class DishesController : Controller
{
    private readonly ApplicationDbContext _db;

    public DishesController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET: /Dishes?status=&category=&q=
    public async Task<IActionResult> Index(DishStatus? status, string? category, string? q)
    {
        var dishes = _db.Dishes.AsNoTracking();

        if (status.HasValue)
        {
            dishes = dishes.Where(d => d.Status == status.Value);
        }
        if (!string.IsNullOrWhiteSpace(category))
        {
            dishes = dishes.Where(d => d.Category == category);
        }

        ViewBag.Categories = await _db.Dishes
            .Select(d => d.Category)
            .Distinct()
            .OrderBy(c => c)
            .ToListAsync();
        ViewBag.StatusFilter = new List<SelectListItem>
        {
            new() { Value = "", Text = "Все" },
        };
        foreach (var (st, name) in DishStatusNames.Names.OrderBy(k => (int)k.Key))
        {
            ViewBag.StatusFilter.Add(new SelectListItem
            {
                Value = ((int)st).ToString(),
                Text = name,
                Selected = status == st,
            });
        }
        ViewBag.Status = status;
        ViewBag.Category = category;
        ViewBag.Q = q;

        var list = await dishes.OrderBy(d => d.Name).ToListAsync();

        // Поиск без учёта регистра: SQLite Contains чувствителен к регистру
        // кириллицы, поэтому сравнение выполняется после загрузки списка
        if (!string.IsNullOrWhiteSpace(q))
        {
            var needle = q.Trim().ToUpperInvariant();
            list = list.Where(d => d.Name.ToUpperInvariant().Contains(needle)).ToList();
        }

        return View(list);
    }

    // GET: /Dishes/Create — состояние выбирает администратор (по умолчанию «Новое»)
    public IActionResult Create()
    {
        ViewBag.Statuses = DishStatusNames.Names
            .Where(k => k.Key != DishStatus.InMenu) // «В сезонном меню» назначается через сезонное меню
            .Select(k => new SelectListItem
            {
                Value = ((int)k.Key).ToString(),
                Text = k.Value,
                Selected = k.Key == DishStatus.New,
            })
            .ToList();
        return View(new DishFormViewModel());
    }

    // POST: /Dishes/Create — блюдо добавляется в выбранном состоянии
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DishFormViewModel model)
    {
        if (model.Status == DishStatus.InMenu)
        {
            // защита от подделки формы: «В сезонном меню» назначается включением в меню
            ModelState.AddModelError(nameof(model.Status),
                "Состояние «В сезонном меню» назначается через сезонное меню");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Statuses = DishStatusNames.Names
                .Where(k => k.Key != DishStatus.InMenu)
                .Select(k => new SelectListItem
                {
                    Value = ((int)k.Key).ToString(),
                    Text = k.Value,
                    Selected = k.Key == model.Status,
                })
                .ToList();
            return View(model);
        }

        var dish = new Dish
        {
            Name = model.Name.Trim(),
            Category = model.Category,
            BasePrice = model.BasePrice,
            Status = model.Status, // состояние задаётся вручную (по умолчанию «Новое»)
        };
        _db.Dishes.Add(dish);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Блюдо «{dish.Name}» добавлено в справочник в состоянии «{DishStatusNames.Of(dish.Status)}»";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Dishes/Edit/5 — обновление карточки, цены и состояния (ручное управление)
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var dish = await _db.Dishes.FindAsync(id);
        if (dish == null)
        {
            return NotFound();
        }

        var model = new DishFormViewModel
        {
            DishId = dish.DishId,
            Name = dish.Name,
            Category = dish.Category,
            BasePrice = dish.BasePrice,
            Status = dish.Status,
        };
        ViewBag.Statuses = StatusItems(dish.Status);
        return View(model);
    }

    // POST: /Dishes/Edit/5 — самопереход «обновление базовой цены» либо
    // ручная смена состояния администратором (на случай ошибки/сбоя)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DishFormViewModel model)
    {
        if (id != model.DishId)
        {
            return NotFound();
        }

        var dish = await _db.Dishes.FindAsync(id);
        if (dish == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            ViewBag.Statuses = StatusItems(model.Status);
            return View(model);
        }

        dish.Name = model.Name.Trim();
        dish.Category = model.Category;
        dish.BasePrice = model.BasePrice;
        dish.Status = model.Status; // ручное управление состоянием
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Карточка блюда «{dish.Name}» обновлена: состояние «{DishStatusNames.Of(dish.Status)}», базовая цена {dish.BasePrice:N2} ₽";
        return RedirectToAction(nameof(Details), new { id = dish.DishId });
    }

    /// <summary>Список состояний для ручного выбора администратором (все состояния).</summary>
    private static List<SelectListItem> StatusItems(DishStatus selected)
    {
        return DishStatusNames.Names
            .OrderBy(k => (int)k.Key)
            .Select(k => new SelectListItem
            {
                Value = ((int)k.Key).ToString(),
                Text = k.Value,
                Selected = k.Key == selected,
            })
            .ToList();
    }

    // GET: /Dishes/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var dish = await _db.Dishes
            .Include(d => d.SeasonalMenuItems!)
            .ThenInclude(i => i.Menu)
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DishId == id);

        if (dish == null)
        {
            return NotFound();
        }

        return View(dish);
    }

    // POST: /Dishes/Activate/5 — Новое → Доступно (активация позиции)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(int id)
    {
        var dish = await _db.Dishes.FindAsync(id);
        if (dish == null || dish.Status != DishStatus.New)
        {
            return BadRequest("Активировать можно только блюдо в состоянии «Новое»");
        }

        dish.Status = DishStatus.Available;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Позиция «{dish.Name}» активирована: Новое → Доступно";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Dishes/MarkOutOfStock/5 — В сезонном меню → Недоступно (исчерпание порций)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkOutOfStock(int id)
    {
        var dish = await _db.Dishes.FindAsync(id);
        if (dish == null || dish.Status != DishStatus.InMenu)
        {
            return BadRequest("Отметить исчерпание можно только для блюда в сезонном меню");
        }

        dish.Status = DishStatus.OutOfStock;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Порции блюда «{dish.Name}» исчерпаны: В сезонном меню → Недоступно";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Dishes/Restock/5 — Недоступно → В сезонном меню (поступление запаса)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restock(int id)
    {
        var dish = await _db.Dishes.FindAsync(id);
        if (dish == null || dish.Status != DishStatus.OutOfStock)
        {
            return BadRequest("Поступление запаса фиксируется только для недоступного блюда");
        }

        dish.Status = DishStatus.InMenu;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Запас блюда «{dish.Name}» поступил: Недоступно → В сезонном меню";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Dishes/Archive/5 — Доступно|Недоступно → Архивировано
    // (удаление из справочника / списание позиции)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Archive(int id)
    {
        var dish = await _db.Dishes
            .Include(d => d.SeasonalMenuItems!)
            .ThenInclude(i => i.Menu)
            .FirstOrDefaultAsync(d => d.DishId == id);

        if (dish == null)
        {
            return NotFound();
        }

        if (dish.Status == DishStatus.InMenu)
        {
            TempData["Error"] = "Сначала исключите блюдо из всех активных меню, затем архивируйте";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (dish.Status is not (DishStatus.Available or DishStatus.OutOfStock))
        {
            return BadRequest("Архивировать можно только доступные или недоступные блюда");
        }

        dish.Status = DishStatus.Archived;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Блюдо «{dish.Name}» архивировано";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Dishes/Delete/5 — физическое удаление карточки (если нет заказов)
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var dish = await _db.Dishes.AsNoTracking().FirstOrDefaultAsync(d => d.DishId == id);
        if (dish == null)
        {
            return NotFound();
        }

        return View(dish);
    }

    // POST: /Dishes/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var dish = await _db.Dishes
            .Include(d => d.OrderItems)
            .FirstOrDefaultAsync(d => d.DishId == id);

        if (dish == null)
        {
            return NotFound();
        }

        if (dish.OrderItems.Count > 0)
        {
            TempData["Error"] = "Блюдо фигурирует в заказах — его карточку удалить нельзя, только заархивировать";
            return RedirectToAction(nameof(Details), new { id });
        }

        _db.Dishes.Remove(dish);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Карточка блюда «{dish.Name}» удалена из базы данных";
        return RedirectToAction(nameof(Index));
    }
}
