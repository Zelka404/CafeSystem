using Cafe.Controllers;
using Cafe.Models;
using Cafe.Tests.Infrastructure;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты жизненного цикла заказа по диаграмме состояний заказа
/// (раздел 2.7 записки): Новый → Рассчитан → Оплачен → В готовке →
/// Готов к выдаче → Выдан и закрыт; Отменён (до оплаты).
/// Проверяются и расчёт стоимости со скидочными картами, и недопустимые переходы.
/// </summary>
public class OrderLifecycleTests : IAsyncLifetime
{
    private CafeTestHost _host = null!;
    private ApplicationUser _cashier = null!;
    private SeasonalMenu _menu = null!;
    private SeasonalMenuItem _pastaItem = null!;
    private SeasonalMenuItem _saladItem = null!;
    private DiscountCard _card10 = null!;

    public async Task InitializeAsync()
    {
        _host = await CafeTestHost.CreateAsync();
        _cashier = await _host.CreateUserAsync("cashier@cafe.ru", "Cashier_123", "Cashier", "Анна Кассирова");

        var pasta = new Dish { Name = "Паста Карбонара", Category = "Кухня", BasePrice = 480m, Status = DishStatus.InMenu };
        var salad = new Dish { Name = "Салат «Цезарь»", Category = "Салаты", BasePrice = 350m, Status = DishStatus.InMenu };
        _menu = new SeasonalMenu
        {
            SeasonName = "Тестовое зимнее меню",
            StartDate = DateTime.Today.AddDays(-1),
            EndDate = DateTime.Today.AddDays(60),
            IsActive = true,
        };
        _card10 = new DiscountCard { Number = "1002", DiscountPercent = 10m, OwnerName = "Пётр Смирнов" };

        _host.Db.Dishes.AddRange(pasta, salad);
        _host.Db.SeasonalMenus.Add(_menu);
        _host.Db.DiscountCards.Add(_card10);
        await _host.Db.SaveChangesAsync();

        _pastaItem = new SeasonalMenuItem { MenuId = _menu.MenuId, DishId = pasta.DishId, Price = 500m };
        _saladItem = new SeasonalMenuItem { MenuId = _menu.MenuId, DishId = salad.DishId, Price = 370m };
        _host.Db.SeasonalMenuItems.AddRange(_pastaItem, _saladItem);
        await _host.Db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
    }

    private OrdersController Controller()
    {
        var controller = new OrdersController(_host.Db, _host.Users);
        controller.ControllerContext = _host.ControllerContextFor(_cashier);
        return CafeTestHost.WithTempData(controller);
    }

    private OrderCreateViewModel OrderForm(bool withCard = true)
    {
        var model = new OrderCreateViewModel();
        model.Positions.Add(new OrderPositionRow
        {
            SeasonalMenuItemId = _pastaItem.SeasonalMenuItemId,
            DishName = "Паста Карбонара",
            Category = "Кухня",
            Price = 500m,
            Selected = true,
            Quantity = 2,
        });
        model.Positions.Add(new OrderPositionRow
        {
            SeasonalMenuItemId = _saladItem.SeasonalMenuItemId,
            DishName = "Салат «Цезарь»",
            Category = "Салаты",
            Price = 370m,
            Selected = true,
            Quantity = 1,
        });
        if (withCard)
        {
            model.CardNumber = "1002";
        }

        return model;
    }

    private async Task<int> CreateOrderAsync(bool withCard = true)
    {
        var result = await Controller().Create(OrderForm(withCard));
        Assert.IsType<RedirectToActionResult>(result);
        return await _host.Db.Orders.AsNoTracking().Select(o => o.OrderId).SingleAsync();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1001)]
    public async Task InvalidPortionCountRejectsWholeOrder(int count)
    {
        var form = OrderForm();
        form.Positions[0].Quantity = count;
        Assert.IsType<ViewResult>(await Controller().Create(form));
        Assert.False(await _host.Db.Orders.AnyAsync());
    }

    [Fact]
    public async Task MissingItemRejectsWholeOrder()
    {
        var form = OrderForm();
        form.Positions[0].SeasonalMenuItemId = int.MaxValue;
        Assert.IsType<ViewResult>(await Controller().Create(form));
        Assert.False(await _host.Db.Orders.AnyAsync());
    }

    private Order Reload(int orderId) =>
        _host.Db.Orders
            .Include(o => o.Items)
            .Include(o => o.Card)
            .AsNoTracking()
            .Single(o => o.OrderId == orderId);

    // Альтернативный поток: без выбранной позиции заказ не создаётся
    [Fact]
    public async Task Create_Without_Selection_Returns_View_With_Error()
    {
        var model = OrderForm();
        model.Positions.ForEach(p => p.Selected = false);
        model.CardNumber = null;

        var controller = Controller();
        var result = await controller.Create(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.IsType<OrderCreateViewModel>(view.Model);
        Assert.True(controller.ModelState[string.Empty]?.Errors.Count > 0);
        Assert.False(await _host.Db.Orders.AnyAsync());
    }

    // Альтернативный поток: неизвестный номер скидочной карты
    [Fact]
    public async Task Create_With_Unknown_Card_Returns_View_With_Error()
    {
        var model = OrderForm(withCard: false);
        model.CardNumber = "9999";

        var controller = Controller();
        var result = await controller.Create(model);

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState[nameof(OrderCreateViewModel.CardNumber)]?.Errors.Count > 0);
        Assert.False(await _host.Db.Orders.AnyAsync());
    }

    // Блюдо постоянного меню (состояние «Доступно») заказывается по базовой цене
    // даже без активного сезонного меню
    [Fact]
    public async Task Create_Uses_Permanent_Menu_Dish_With_Base_Price()
    {
        var borsch = new Dish { Name = "Борщ деревенский", Category = "Супы", BasePrice = 280m, Status = DishStatus.Available };
        _host.Db.Dishes.Add(borsch);
        await _host.Db.SaveChangesAsync();
        _menu.IsActive = false; // сезонного меню нет
        await _host.Db.SaveChangesAsync();

        var model = new OrderCreateViewModel();
        model.Positions.Add(new OrderPositionRow
        {
            SeasonalMenuItemId = null, // строка постоянного меню
            DishId = borsch.DishId,
            DishName = "Борщ деревенский",
            Category = "Супы",
            Price = 280m,
            Selected = true,
            Quantity = 2,
        });

        var result = await Controller().Create(model);

        Assert.IsType<RedirectToActionResult>(result);
        var order = await _host.Db.Orders.Include(o => o.Items).AsNoTracking().SingleAsync();
        Assert.Equal(OrderStatus.New, order.Status);
        var item = Assert.Single(order.Items);
        Assert.Equal(borsch.DishId, item.DishId);
        Assert.Equal(280m, item.PricePerUnit); // базовая цена — цена постоянного меню
        Assert.Equal(2, item.Quantity);
    }

    // Новый → Рассчитан: система вычисляет стоимость с учётом скидки
    [Fact]
    public async Task Calculate_Sets_Totals_And_Moves_New_To_Calculated()
    {
        var orderId = await CreateOrderAsync();

        var controller = Controller();
        var result = await controller.Calculate(orderId);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        var order = Reload(orderId);
        Assert.Equal(OrderStatus.Calculated, order.Status);
        Assert.Equal(1370.00m, order.Subtotal);      // 2 × 500 + 1 × 370
        Assert.Equal(1233.00m, order.TotalAmount);   // скидка 10 %
    }

    // Карта, применённая к рассчитанному заказу, пересчитывает итог
    [Fact]
    public async Task ApplyCard_To_Calculated_Order_Recalculates_Total()
    {
        var orderId = await CreateOrderAsync(withCard: false);
        var controller = Controller();
        await controller.Calculate(orderId);

        var result = await controller.ApplyCard(orderId, new ApplyCardViewModel { CardNumber = "1002" });

        Assert.IsType<RedirectToActionResult>(result);
        var order = Reload(orderId);
        Assert.Equal(10m, order.DiscountPercent);
        Assert.Equal(1370.00m, order.Subtotal);
        Assert.Equal(1233.00m, order.TotalAmount);
        Assert.Equal(_card10.DiscountCardId, order.DiscountCardId);
    }

    // Недопустимый переход: оплатить нельзя не рассчитанный заказ
    [Fact]
    public async Task Pay_Rejected_From_New()
    {
        var orderId = await CreateOrderAsync();

        var controller = Controller();
        var result = await controller.Pay(orderId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(controller.TempData["Error"]);
        Assert.Equal(OrderStatus.New, Reload(orderId).Status);
    }

    // Полный жизненный цикл: Новый → Рассчитан → Оплачен → В готовке →
    // Готов к выдаче → Выдан и закрыт
    [Fact]
    public async Task Full_Lifecycle_From_New_To_IssuedAndClosed()
    {
        var orderId = await CreateOrderAsync();
        var controller = Controller();

        await controller.Calculate(orderId);
        Assert.Equal(OrderStatus.Calculated, Reload(orderId).Status);

        await controller.Pay(orderId);
        Assert.Equal(OrderStatus.Paid, Reload(orderId).Status);

        await controller.StartCooking(orderId);
        Assert.Equal(OrderStatus.InCooking, Reload(orderId).Status);

        await controller.MarkReady(orderId);
        Assert.Equal(OrderStatus.Ready, Reload(orderId).Status);

        var result = await controller.Issue(orderId);
        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(OrderStatus.IssuedAndClosed, Reload(orderId).Status);
    }

    // Отказ до оплаты: Рассчитан → Отменён
    [Fact]
    public async Task Cancel_From_Calculated_Sets_Cancelled()
    {
        var orderId = await CreateOrderAsync();
        var controller = Controller();
        await controller.Calculate(orderId);

        var result = await controller.Cancel(orderId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(OrderStatus.Cancelled, Reload(orderId).Status);
    }

    // После оплаты заказ отменить нельзя
    [Fact]
    public async Task Cancel_Rejected_After_Payment()
    {
        var orderId = await CreateOrderAsync();
        var controller = Controller();
        await controller.Calculate(orderId);
        await controller.Pay(orderId);

        var result = await controller.Cancel(orderId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(controller.TempData["Error"]);
        Assert.Equal(OrderStatus.Paid, Reload(orderId).Status);
    }

    // Чек открывается для оплаченного заказа
    [Fact]
    public async Task Receipt_Returns_View_With_Order_Model()
    {
        var orderId = await CreateOrderAsync();
        var controller = Controller();
        Assert.IsType<RedirectToActionResult>(await controller.Receipt(orderId));
        await controller.Calculate(orderId);
        await controller.Pay(orderId);

        var result = await controller.Receipt(orderId);

        var view = Assert.IsType<ViewResult>(result);
        var order = Assert.IsType<Order>(view.Model);
        Assert.Equal(orderId, order.OrderId);
        Assert.Equal(OrderStatus.Paid, order.Status);
    }

}

