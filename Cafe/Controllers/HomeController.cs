using Cafe.Data;
using Cafe.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Controllers;

/// <summary>
/// Главная страница. Для персонала — панель показателей системы,
/// для посетителей (без входа) — меню кафе: постоянное меню и сезонное меню.
/// </summary>
[AllowAnonymous]
public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        // Действующее сезонное меню нужно и для панели, и для страницы посетителя
        var activeMenu = await _db.SeasonalMenus
            .Include(m => m.Items!)
            .ThenInclude(i => i.Dish)
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.IsActive);

        if (User.Identity?.IsAuthenticated != true)
        {
            // Страница посетителя без входа: меню кафе с ценами
            var seasonalDishIds = activeMenu?.Items.Select(i => i.DishId).ToList() ?? new List<int>();
            ViewBag.MenuName = activeMenu?.SeasonName;
            ViewBag.SeasonalItems = activeMenu?.Items
                .Where(i => i.Dish!.Status == DishStatus.InMenu)
                .OrderBy(i => i.Dish!.Category)
                .ThenBy(i => i.Dish!.Name)
                .ToList() ?? new List<SeasonalMenuItem>();
            ViewBag.PermanentDishes = await _db.Dishes
                .Where(d => d.Status == DishStatus.Available && !seasonalDishIds.Contains(d.DishId))
                .OrderBy(d => d.Category)
                .ThenBy(d => d.Name)
                .AsNoTracking()
                .ToListAsync();
            return View();
        }

        // Панель персонала: показатели работы системы
        ViewBag.UserFullName = User.Identity?.Name;
        ViewBag.DishCount = await _db.Dishes.CountAsync(d => d.Status != DishStatus.Archived);
        ViewBag.ActiveMenuName = activeMenu?.SeasonName;
        ViewBag.ActiveMenuItems = activeMenu?.Items.Count ?? 0;
        ViewBag.OrdersToday = await _db.Orders
            .CountAsync(o => o.CreatedAt.Date == DateTime.Today);
        ViewBag.OpenOrders = await _db.Orders
            .CountAsync(o => o.Status != OrderStatus.IssuedAndClosed && o.Status != OrderStatus.Cancelled);
        ViewBag.Cards = await _db.DiscountCards.CountAsync();

        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View();
    }
}
