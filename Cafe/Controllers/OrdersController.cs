using Cafe.Data;
using Cafe.Models;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Controllers;

/// <summary>
/// Оформление заказов посетителей кассиром (прецедент «Оформить заказ»),
/// применение скидочных карт, автоматический расчёт стоимости
/// и ведение заказа по диаграмме состояний заказа (раздел 2.7 записки).
/// </summary>
[Authorize(Roles = "Cashier")]
public class OrdersController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public OrdersController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // GET: /Orders
    public async Task<IActionResult> Index(OrderStatus? status)
    {
        var orders = _db.Orders
            .Include(o => o.Cashier)
            .Include(o => o.Card)
            .AsNoTracking()
            .AsQueryable();

        if (status.HasValue)
        {
            orders = orders.Where(o => o.Status == status.Value);
        }

        ViewBag.Status = status;
        return View(await orders.OrderByDescending(o => o.CreatedAt).ToListAsync());
    }

    // GET: /Orders/Create — выбор позиций из действующего сезонного меню
    // и блюд постоянного меню (состояние «Доступно», в наличии)
    public async Task<IActionResult> Create()
    {
        var menu = await _db.SeasonalMenus
            .Include(m => m.Items!)
            .ThenInclude(i => i.Dish)
            .FirstOrDefaultAsync(m => m.IsActive);

        var model = new OrderCreateViewModel();

        if (menu != null)
        {
            ViewBag.MenuName = menu.SeasonName;
            foreach (var item in menu.Items.Where(i => i.Dish!.Status == DishStatus.InMenu).OrderBy(i => i.Dish!.Category).ThenBy(i => i.Dish!.Name))
            {
                model.Positions.Add(new OrderPositionRow
                {
                    SeasonalMenuItemId = item.SeasonalMenuItemId,
                    DishId = item.DishId,
                    DishName = item.Dish!.Name,
                    Category = item.Dish.Category,
                    Price = item.Price,
                    Quantity = 1,
                });
            }
        }

        // Постоянное меню кафе: блюда в состоянии «Доступно», не входящие
        // в действующее сезонное меню (они и так есть в списке выше)
        var seasonalDishIds = menu?.Items.Select(i => i.DishId).ToList() ?? new List<int>();
        var permanent = await _db.Dishes
            .Where(d => d.Status == DishStatus.Available && !seasonalDishIds.Contains(d.DishId))
            .OrderBy(d => d.Category)
            .ThenBy(d => d.Name)
            .AsNoTracking()
            .ToListAsync();
        foreach (var dish in permanent)
        {
            model.Positions.Add(new OrderPositionRow
            {
                SeasonalMenuItemId = null, // блюдо постоянного меню
                DishId = dish.DishId,
                DishName = dish.Name,
                Category = dish.Category,
                Price = dish.BasePrice,
                Quantity = 1,
            });
        }

        return View(model);
    }

    // POST: /Orders/Create — заказ создаётся в состоянии «Новый»
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(OrderCreateViewModel model)
    {
        if (model.Positions.Any(p => p.Selected && (p.Quantity < 1 || p.Quantity > 1000)))
        {
            ModelState.AddModelError(string.Empty, "Укажите от 1 до 1000 порций для каждого выбранного блюда");
            await FillMenuNameAsync();
            return View(model);
        }
        var chosen = model.Positions.Where(p => p.Selected && p.Quantity > 0).ToList();
        if (chosen.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Выберите хотя бы одну позицию и укажите количество");
            await FillMenuNameAsync();
            return View(model);
        }

        var menu = await _db.SeasonalMenus
            .Include(m => m.Items!)
            .ThenInclude(i => i.Dish)
            .FirstOrDefaultAsync(m => m.IsActive);

        var user = await _userManager.GetUserAsync(User);

        var order = new Order
        {
            Status = OrderStatus.New, // начальное состояние по диаграмме заказа
            CashierId = user!.Id,
        };

        foreach (var p in chosen)
        {
            if (p.SeasonalMenuItemId is int menuItemId)
            {
                // позиция сезонного меню: цена — цена на текущий сезон
                var menuItem = menu?.Items.FirstOrDefault(i => i.SeasonalMenuItemId == menuItemId);
                if (menuItem == null || menuItem.Dish!.Status != DishStatus.InMenu)
                {
                    continue; // блюдо стало недоступным — альтернативный поток
                }

                order.Items.Add(new OrderItem
                {
                    DishId = menuItem.DishId,
                    Quantity = p.Quantity,
                    PricePerUnit = menuItem.Price,
                });
            }
            else
            {
                // блюдо постоянного меню: цена — базовая цена
                var dish = await _db.Dishes.AsNoTracking()
                    .FirstOrDefaultAsync(d => d.DishId == p.DishId);
                if (dish == null || dish.Status != DishStatus.Available)
                {
                    continue; // позиция недоступна — альтернативный поток
                }

                order.Items.Add(new OrderItem
                {
                    DishId = dish.DishId,
                    Quantity = p.Quantity,
                    PricePerUnit = dish.BasePrice,
                });
            }
        }

        if (order.Items.Count != chosen.Count)
        {
            ModelState.AddModelError(string.Empty, "Часть блюд недоступна. Обновите меню и уточните состав заказа");
            await FillMenuNameAsync();
            return View(model);
        }

        // Скидочная карта может применяться сразу при создании
        var cardNumber = model.CardNumber?.Trim();
        if (!string.IsNullOrEmpty(cardNumber))
        {
            var card = await _db.DiscountCards.FirstOrDefaultAsync(c => c.Number == cardNumber);
            if (card == null)
            {
                ModelState.AddModelError(nameof(model.CardNumber), "Скидочная карта с таким номером не найдена");
                await FillMenuNameAsync();
                return View(model);
            }
            order.Card = card;
            order.DiscountPercent = card.DiscountPercent;
        }

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Заказ №{order.OrderId} создан. Выполните расчёт стоимости";
        return RedirectToAction(nameof(Details), new { id = order.OrderId });
    }

    // GET: /Orders/Details/5 — карточка заказа с допустимыми переходами
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var order = await _db.Orders
            .Include(o => o.Items!)
            .ThenInclude(i => i.Dish)
            .Include(o => o.Cashier)
            .Include(o => o.Card)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrderId == id);

        if (order == null)
        {
            return NotFound();
        }

        return View(order);
    }

    // POST: /Orders/ApplyCard/5 — применение скидочной карты к заказу
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyCard(int id, ApplyCardViewModel model)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderId == id);
        if (order == null)
        {
            return NotFound();
        }

        if (order.Status != OrderStatus.New && order.Status != OrderStatus.Calculated)
        {
            TempData["Error"] = "Карта применяется только к новому или рассчитанному (до оплаты) заказу";
            return RedirectToAction(nameof(Details), new { id });
        }

        var card = await _db.DiscountCards.FirstOrDefaultAsync(c => c.Number == model.CardNumber.Trim());
        if (card == null)
        {
            TempData["Error"] = "Скидочная карта с таким номером не найдена";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Card = card;
        order.DiscountPercent = card.DiscountPercent;
        if (order.Status == OrderStatus.Calculated)
        {
            order.Subtotal = order.Items.Sum(i => i.GetSubtotal());
            order.TotalAmount = Math.Round(order.Subtotal * (1 - order.DiscountPercent / 100m), 2, MidpointRounding.AwayFromZero);
        }

        await _db.SaveChangesAsync();
        TempData["Success"] = $"Карта №{card.Number} ({card.DiscountPercent:0.#} %) применена к заказу №{order.OrderId}";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Orders/Calculate/5 — Новый → Рассчитан (автоматический расчёт стоимости)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Calculate(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderId == id);
        if (order == null)
        {
            return NotFound();
        }

        if (order.Status != OrderStatus.New)
        {
            TempData["Error"] = "Рассчитать можно только новый заказ";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Subtotal = order.Items.Sum(i => i.GetSubtotal());
        order.TotalAmount = Math.Round(order.Subtotal * (1 - order.DiscountPercent / 100m), 2, MidpointRounding.AwayFromZero);
        order.Status = OrderStatus.Calculated; // Новый → Рассчитан
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Заказ №{order.OrderId} рассчитан: {order.TotalAmount:N2} ₽";
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Orders/Pay/5 — Рассчитан → Оплачен (оплата, формирование чека)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderId == id);
        if (order == null)
        {
            return NotFound();
        }

        if (order.Status != OrderStatus.Calculated)
        {
            TempData["Error"] = "Оплатить можно только рассчитанный заказ";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Status = OrderStatus.Paid; // Рассчитан → Оплачен
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Оплата заказа №{order.OrderId} принята. Чек сформирован";
        return RedirectToAction(nameof(Receipt), new { id });
    }

    // POST: /Orders/StartCooking/5 — Оплачен → В готовке
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartCooking(int id)
    {
        return await Transition(id, OrderStatus.Paid, OrderStatus.InCooking,
            "Заказ передан на кухню.");
    }

    // POST: /Orders/MarkReady/5 — В готовке → Готов к выдаче
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkReady(int id)
    {
        return await Transition(id, OrderStatus.InCooking, OrderStatus.Ready,
            "Повар подтвердил готовность блюд.");
    }

    // POST: /Orders/Issue/5 — Готов к выдаче → Выдан и закрыт
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Issue(int id)
    {
        return await Transition(id, OrderStatus.Ready, OrderStatus.IssuedAndClosed,
            "Заказ выдан посетителю, обслуживание завершено.");
    }

    // POST: /Orders/Cancel/5 — Новый|Рассчитан → Отменён (отказ до оплаты)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null)
        {
            return NotFound();
        }

        if (order.Status is not (OrderStatus.New or OrderStatus.Calculated))
        {
            TempData["Error"] = "Отменить можно только заказ до оплаты";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Status = OrderStatus.Cancelled;
        await _db.SaveChangesAsync();
        TempData["Success"] = $"Заказ №{order.OrderId} отменён";
        return RedirectToAction(nameof(Index));
    }

    // GET: /Orders/Receipt/5 — чек (печатная форма)
    public async Task<IActionResult> Receipt(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var order = await _db.Orders
            .Include(o => o.Items!)
            .ThenInclude(i => i.Dish)
            .Include(o => o.Cashier)
            .Include(o => o.Card)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrderId == id);

        if (order == null)
        {
            return NotFound();
        }

        if (order.Status is OrderStatus.New or OrderStatus.Calculated or OrderStatus.Cancelled)
        {
            TempData["Error"] = "Чек доступен только после оплаты";
            return RedirectToAction(nameof(Details), new { id });
        }

        return View(order);
    }

    /// <summary>Название действующего сезонного меню для заголовка формы заказа.</summary>
    private async Task FillMenuNameAsync()
    {
        ViewBag.MenuName = (await _db.SeasonalMenus
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.IsActive))?.SeasonName;
    }

    /// <summary>Общий переход между двумя состояниями заказа с проверкой допустимости.</summary>
    private async Task<IActionResult> Transition(int id, OrderStatus from, OrderStatus to, string message)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order == null)
        {
            return NotFound();
        }

        if (order.Status != from)
        {
            TempData["Error"] = "Недопустимый переход для текущего состояния заказа";
            return RedirectToAction(nameof(Details), new { id });
        }

        order.Status = to;
        await _db.SaveChangesAsync();
        TempData["Success"] = message;
        return RedirectToAction(nameof(Details), new { id });
    }
}

