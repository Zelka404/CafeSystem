using Cafe.Controllers;
using Cafe.Models;
using Cafe.Tests.Infrastructure;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты прецедента «Сформировать меню на сезон»: создание меню,
/// включение/исключение блюд (переходы Доступно ⇄ В сезонном меню),
/// активация и деактивация меню.
/// </summary>
public class SeasonalMenuTests : IAsyncLifetime
{
    private CafeTestHost _host = null!;
    private MenusController _menus = null!;

    public async Task InitializeAsync()
    {
        _host = await CafeTestHost.CreateAsync();
        _menus = CafeTestHost.WithTempData(new MenusController(_host.Db));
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

    private SeasonalMenu AddMenu(string name = "Весеннее меню", bool isActive = false,
        DateTime? start = null, DateTime? end = null)
    {
        var menu = new SeasonalMenu
        {
            SeasonName = name,
            StartDate = start ?? DateTime.Today.AddDays(-1),
            EndDate = end ?? DateTime.Today.AddDays(30),
            IsActive = isActive,
        };
        _host.Db.SeasonalMenus.Add(menu);
        _host.Db.SaveChanges();
        return menu;
    }

    private Dish Reload(int dishId) => _host.Db.Dishes.AsNoTracking().Single(d => d.DishId == dishId);

    // Меню с некорректным периодом не создаётся
    [Fact]
    public async Task Create_Menu_Rejects_End_Date_Before_Start()
    {
        var model = new MenuFormViewModel
        {
            SeasonName = "Весеннее меню",
            StartDate = DateTime.Today,
            EndDate = DateTime.Today.AddDays(-1),
        };

        var result = await _menus.Create(model);

        var view = Assert.IsType<ViewResult>(result);
        Assert.True(view.ViewData.ModelState[nameof(MenuFormViewModel.EndDate)]?.Errors.Count > 0);
        Assert.False(await _host.Db.SeasonalMenus.AnyAsync());
    }

    // Включение блюда в меню: Доступно → В сезонном меню
    [Fact]
    public async Task AddItem_Moves_Dish_From_Available_To_InMenu()
    {
        var menu = AddMenu();
        var dish = AddDish("Суп-крем грибной", DishStatus.Available, 320m);

        var result = await _menus.AddItem(menu.MenuId,
            new MenuItemFormViewModel { DishId = dish.DishId, Price = 330m });

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(DishStatus.InMenu, Reload(dish.DishId).Status);
        var item = await _host.Db.SeasonalMenuItems.AsNoTracking().SingleAsync();
        Assert.Equal(330m, item.Price);
    }

    // Исключение блюда из активного меню: В сезонном меню → Доступно
    [Fact]
    public async Task RemoveItem_Returns_Dish_To_Available()
    {
        var menu = AddMenu(isActive: true);
        var dish = AddDish("Суп-крем грибной", DishStatus.InMenu, 320m);
        var item = new SeasonalMenuItem { MenuId = menu.MenuId, DishId = dish.DishId, Price = 330m };
        _host.Db.SeasonalMenuItems.Add(item);
        await _host.Db.SaveChangesAsync();

        var result = await _menus.RemoveItem(item.SeasonalMenuItemId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(DishStatus.Available, Reload(dish.DishId).Status);
        Assert.False(await _host.Db.SeasonalMenuItems.AnyAsync());
    }

    // Пустое меню нельзя активировать
    [Fact]
    public async Task Activate_Rejects_Empty_Menu()
    {
        var menu = AddMenu();

        var result = await _menus.Activate(menu.MenuId);

        Assert.IsType<RedirectToActionResult>(result);
        Assert.NotNull(_menus.TempData["Error"]);
        Assert.False((await _host.Db.SeasonalMenus.AsNoTracking()
            .SingleAsync(m => m.MenuId == menu.MenuId)).IsActive);
    }

    // Активация: единственное активное меню, доступные блюда переходят в меню
    [Fact]
    public async Task Activate_Switches_Active_Menu_And_Promotes_Dishes()
    {
        var oldMenu = AddMenu("Осеннее меню", isActive: true);
        var promoted = AddDish("Суп-крем грибной", DishStatus.Available, 320m);
        var newMenu = AddMenu("Зимнее меню");
        _host.Db.SeasonalMenuItems.Add(new SeasonalMenuItem
        {
            MenuId = newMenu.MenuId, DishId = promoted.DishId, Price = 330m,
        });
        await _host.Db.SaveChangesAsync();

        var result = await _menus.Activate(newMenu.MenuId);

        Assert.IsType<RedirectToActionResult>(result);
        var menus = await _host.Db.SeasonalMenus.AsNoTracking().ToDictionaryAsync(m => m.MenuId);
        Assert.False(menus[oldMenu.MenuId].IsActive);
        Assert.True(menus[newMenu.MenuId].IsActive);
        Assert.Equal(DishStatus.InMenu, Reload(promoted.DishId).Status);
    }

}
