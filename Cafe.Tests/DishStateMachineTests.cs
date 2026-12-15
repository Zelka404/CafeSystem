using Cafe.Controllers;
using Cafe.Models;
using Cafe.Tests.Infrastructure;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты управления состояниями блюда по диаграмме состояний
/// (раздел 2.8 записки): Новое → Доступно ⇄ В сезонном меню ⇄ Недоступно,
/// Архивировано, самопетля «обновление базовой цены».
/// </summary>
public class DishStateMachineTests : IAsyncLifetime
{
    private CafeTestHost _host = null!;
    private DishesController _dishes = null!;

    public async Task InitializeAsync()
    {
        _host = await CafeTestHost.CreateAsync();
        _dishes = CafeTestHost.WithTempData(new DishesController(_host.Db));
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
    }

    private Dish AddDish(string name, DishStatus status, decimal price = 300m)
    {
        var dish = new Dish { Name = name, Category = "Кухня", BasePrice = price, Status = status };
        _host.Db.Dishes.Add(dish);
        _host.Db.SaveChanges();
        return dish;
    }

    private Dish Reload(int id) => _host.Db.Dishes.AsNoTracking().Single(d => d.DishId == id);

    // Переход Новое → Доступно (активация позиции)
    [Fact]
    public async Task Activate_Moves_New_To_Available()
    {
        var dish = AddDish("Круассан с миндалём", DishStatus.New, 150m);

        var result = await _dishes.Activate(dish.DishId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(DishStatus.Available, Reload(dish.DishId).Status);
    }

    // Самопетля «Доступно»: обновление базовой цены без смены состояния
    [Fact]
    public async Task Edit_Updates_BasePrice_And_Keeps_State()
    {
        var dish = AddDish("Борщ деревенский", DishStatus.Available, 280m);
        var model = new DishFormViewModel
        {
            DishId = dish.DishId,
            Name = "Борщ деревенский",
            Category = "Супы",
            BasePrice = 320m,
            Status = DishStatus.Available, // состояние не меняется — только цена
        };

        var result = await _dishes.Edit(dish.DishId, model);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        var reloaded = Reload(dish.DishId);
        Assert.Equal(320m, reloaded.BasePrice);
        Assert.Equal(DishStatus.Available, reloaded.Status);
    }

    // Переход В сезонном меню → Недоступно (исчерпание порций)
    [Fact]
    public async Task MarkOutOfStock_Moves_InMenu_To_OutOfStock()
    {
        var dish = AddDish("Лимонад «Летний бриз»", DishStatus.InMenu, 180m);

        var result = await _dishes.MarkOutOfStock(dish.DishId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(DishStatus.OutOfStock, Reload(dish.DishId).Status);
    }

    // Переход Недоступно → В сезонном меню (поступление запаса)
    [Fact]
    public async Task Restock_Moves_OutOfStock_Back_To_InMenu()
    {
        var dish = AddDish("Лимонад «Летний бриз»", DishStatus.OutOfStock, 180m);

        var result = await _dishes.Restock(dish.DishId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(DishStatus.InMenu, Reload(dish.DishId).Status);
    }

    // Каскад истории: блюдо в заказах физически не удаляется
    [Fact]
    public async Task Delete_Blocked_When_Dish_Is_Used_In_Orders()
    {
        var cashier = await _host.CreateUserAsync("cashier@cafe.ru", "Cashier_123");
        var dish = AddDish("Суп-крем грибной", DishStatus.InMenu, 320m);
        _host.Db.Orders.Add(new Order
        {
            Status = OrderStatus.New,
            CashierId = cashier.Id,
            Items = { new OrderItem { DishId = dish.DishId, Quantity = 1, PricePerUnit = 320m } },
        });
        await _host.Db.SaveChangesAsync();

        var result = await _dishes.DeleteConfirmed(dish.DishId);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Details", redirect.ActionName);
        Assert.True(await _host.Db.Dishes.AsNoTracking().AnyAsync(d => d.DishId == dish.DishId));
    }

}
