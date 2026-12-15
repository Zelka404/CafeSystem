using Cafe.Data;
using Cafe.Models;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Controllers;

/// <summary>
/// Просмотр состава и стоимости своего заказа посетителем
/// (прецедент «Просмотреть состав и стоимость своего заказа»).
/// Доступ без входа в систему — по номеру заказа.
/// </summary>
[AllowAnonymous]
public class LookupController : Controller
{
    /// <summary>Сколько недавних заказов показывать на форме поиска.</summary>
    public const int RecentOrdersCount = 10;

    private readonly ApplicationDbContext _db;

    public LookupController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET: /Lookup
    public async Task<IActionResult> Index()
    {
        return View(await BuildIndexViewModelAsync());
    }

    // GET: /Lookup/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return RedirectToAction(nameof(Index));
        }

        var order = await _db.Orders
            .Include(o => o.Items!)
            .ThenInclude(i => i.Dish)
            .Include(o => o.Card)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrderId == id);

        if (order == null)
        {
            var model = await BuildIndexViewModelAsync();
            model.NotFoundOrder = id;
            return View("Index", model);
        }

        return View(order);
    }

    /// <summary>Модель страницы «Проверить заказ»: недавние заказы сверху вниз.</summary>
    private async Task<LookupIndexViewModel> BuildIndexViewModelAsync()
    {
        var recent = await _db.Orders
            .AsNoTracking()
            .OrderByDescending(o => o.CreatedAt)
            .Take(RecentOrdersCount)
            .Select(o => new RecentOrderRow
            {
                OrderId = o.OrderId,
                CreatedAt = o.CreatedAt,
                Status = o.Status,
                TotalAmount = o.TotalAmount
            })
            .ToListAsync();

        return new LookupIndexViewModel { RecentOrders = recent };
    }
}
