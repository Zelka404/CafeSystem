using Cafe.Data;
using Cafe.Models;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Controllers;

/// <summary>
/// Формирование и активация сезонного меню (прецедент «Сформировать меню на сезон»).
/// Включение блюда в меню и исключение из него переводят блюдо между состояниями
/// «Доступно» и «В сезонном меню» (диаграмма состояний блюда).
/// </summary>
[Authorize(Roles = "Admin")]
public class MenusController : Controller
{
    private readonly ApplicationDbContext _db;

    public MenusController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET: /Menus
    public async Task<IActionResult> Index()
    {
        var menus = await _db.SeasonalMenus
            .Include(m => m.Items)
            .AsNoTracking()
            .OrderByDescending(m => m.StartDate)
            .ToListAsync();
        return View(menus);
    }

    // GET: /Menus/Create
    public IActionResult Create()
    {
        return View(new MenuFormViewModel());
    }

    // POST: /Menus/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MenuFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (model.EndDate < model.StartDate)
        {
            ModelState.AddModelError(nameof(model.EndDate), "Дата окончания не может быть раньше даты начала");
            return View(model);
        }

        var menu = new SeasonalMenu
        {
            SeasonName = model.SeasonName.Trim(),
            StartDate = model.StartDate,
            EndDate = model.EndDate,
            IsActive = false,
        };
        _db.SeasonalMenus.Add(menu);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Меню «{menu.SeasonName}» создано. Добавьте позиции и активируйте меню";
        return RedirectToAction(nameof(Details), new { id = menu.MenuId });
    }

    // GET: /Menus/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var menu = await _db.SeasonalMenus
            .Include(m => m.Items!)
            .ThenInclude(i => i.Dish)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.MenuId == id);

        if (menu == null)
        {
            return NotFound();
        }

        ViewBag.AvailableDishes = await _db.Dishes
            .Where(d => d.Status == DishStatus.Available)
            .OrderBy(d => d.Name)
            .AsNoTracking()
            .ToListAsync();

        return View(menu);
    }

    // POST: /Menus/AddItem/5 — Доступно → В сезонном меню
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddItem(int id, MenuItemFormViewModel model)
    {
        var menu = await _db.SeasonalMenus.FindAsync(id);
        if (menu == null)
        {
            return NotFound();
        }

        var dish = await _db.Dishes.FindAsync(model.DishId);
        if (dish == null)
        {
            return NotFound();
        }

        var exists = await _db.SeasonalMenuItems
            .AnyAsync(i => i.MenuId == id && i.DishId == model.DishId);
        if (exists)
        {
            TempData["Error"] = "Это блюдо уже включено в меню";
            return RedirectToAction(nameof(Details), new { id });
        }

        if (dish.Status != DishStatus.Available)
        {
            TempData["Error"] = $"В меню включаются только доступные блюда. Состояние «{DishStatusNames.Of(dish.Status)}» не допускает включения.";
            return RedirectToAction(nameof(Details), new { id });
        }

        _db.SeasonalMenuItems.Add(new SeasonalMenuItem
        {
            MenuId = id,
            DishId = model.DishId,
            Price = model.Price,
        });
        dish.Status = DishStatus.InMenu; // Доступно → В сезонном меню
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Блюдо «{dish.Name}» включено в меню «{menu.SeasonName}»";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Menus/RemoveItem/5 — В сезонном меню → Доступно (исключение из меню)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveItem(int itemId)
    {
        var item = await _db.SeasonalMenuItems
            .Include(i => i.Dish)
            .FirstOrDefaultAsync(i => i.SeasonalMenuItemId == itemId);
        if (item == null)
        {
            return NotFound();
        }

        var menuId = item.MenuId;
        var dish = item.Dish!;
        _db.SeasonalMenuItems.Remove(item);

        // Если блюдо не останется ни в одном активном меню — возвращаем в «Доступно».
        // Удаляемая позиция исключается из проверки: её строка ещё в БД
        // (удаление фиксируется при SaveChanges ниже).
        var stillInActiveMenu = await _db.SeasonalMenuItems
            .AnyAsync(i => i.DishId == dish.DishId
                && i.Menu != null && i.Menu.IsActive
                && i.SeasonalMenuItemId != itemId);
        if (!stillInActiveMenu)
        {
            dish.Status = DishStatus.Available; // В сезонном меню → Доступно
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Блюдо «{dish.Name}» исключено из меню";
        return RedirectToAction(nameof(Details), new { id = menuId });
    }

    // POST: /Menus/Activate/5 — активация сезонного меню (постусловие прецедента 2).
    // Даты начала/окончания носят информационный характер (плановый срок сезона):
    // будущие меню можно сформировать и активировать заранее, а меню, выставленное
    // сегодня, не блокируется на следующий день — смена меню всегда ручная.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Activate(int id)
    {
        var menu = await _db.SeasonalMenus
            .Include(m => m.Items!)
            .ThenInclude(i => i.Dish)
            .FirstOrDefaultAsync(m => m.MenuId == id);
        if (menu == null)
        {
            return NotFound();
        }

        if (menu.Items.Count == 0)
        {
            TempData["Error"] = "Нельзя активировать пустое меню — добавьте хотя бы одну позицию";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Снимаем активность с прочих меню; блюда, оставшиеся только в них,
        // возвращаются в «Доступно» (в активном меню они больше не участвуют)
        var others = await _db.SeasonalMenus
            .Include(m => m.Items!)
            .ThenInclude(i => i.Dish)
            .Where(m => m.IsActive && m.MenuId != id)
            .ToListAsync();
        var newMenuDishIds = menu.Items.Select(i => i.DishId).ToHashSet();
        foreach (var other in others)
        {
            other.IsActive = false;
            foreach (var item in other.Items.Where(i => i.Dish!.Status == DishStatus.InMenu
                && !newMenuDishIds.Contains(i.DishId)))
            {
                item.Dish!.Status = DishStatus.Available;
            }
        }

        menu.IsActive = true;
        foreach (var item in menu.Items.Where(i => i.Dish!.Status == DishStatus.Available))
        {
            item.Dish!.Status = DishStatus.InMenu;
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Меню «{menu.SeasonName}» активно и доступно кассирам для оформления заказов. Срок действия: {menu.StartDate:dd.MM.yyyy} – {menu.EndDate:dd.MM.yyyy}";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Menus/Deactivate/5 — деактивация (истечение срока действия)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Deactivate(int id)
    {
        var menu = await _db.SeasonalMenus.FindAsync(id);
        if (menu == null)
        {
            return NotFound();
        }

        menu.IsActive = false;

        // Блюда, оставшиеся только в этом активном меню, возвращаются в «Доступно»
        var items = await _db.SeasonalMenuItems
            .Include(i => i.Dish)
            .Where(i => i.MenuId == id)
            .ToListAsync();
        foreach (var item in items.Where(i => i.Dish!.Status == DishStatus.InMenu))
        {
            var stillActive = await _db.SeasonalMenuItems
                .AnyAsync(i => i.DishId == item.DishId && i.Menu != null && i.Menu.IsActive && i.MenuId != id);
            if (!stillActive)
            {
                item.Dish!.Status = DishStatus.Available;
            }
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Меню «{menu.SeasonName}» деактивировано";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Menus/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var menu = await _db.SeasonalMenus
            .Include(m => m.Items)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.MenuId == id);
        if (menu == null)
        {
            return NotFound();
        }

        return View(menu);
    }

    // POST: /Menus/Delete/5 — блюда возвращаются в состояние «Доступно»
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var menu = await _db.SeasonalMenus
            .Include(m => m.Items!)
            .ThenInclude(i => i.Dish)
            .FirstOrDefaultAsync(m => m.MenuId == id);
        if (menu == null)
        {
            return NotFound();
        }

        var dishIds = menu.Items.Select(i => i.DishId).Distinct().ToList();
        _db.SeasonalMenus.Remove(menu);
        await _db.SaveChangesAsync();

        foreach (var dishId in dishIds)
        {
            var dish = await _db.Dishes.FindAsync(dishId);
            if (dish != null && dish.Status == DishStatus.InMenu)
            {
                var stillActive = await _db.SeasonalMenuItems
                    .AnyAsync(i => i.DishId == dishId && i.Menu != null && i.Menu.IsActive);
                if (!stillActive)
                {
                    dish.Status = DishStatus.Available;
                }
            }
        }
        await _db.SaveChangesAsync();

        TempData["Success"] = "Меню удалено";
        return RedirectToAction(nameof(Index));
    }
}

