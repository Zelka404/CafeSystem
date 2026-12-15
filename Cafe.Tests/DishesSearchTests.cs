using Cafe.Controllers;
using Cafe.Models;
using Cafe.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты справочника блюд на уровне контроллера: поиск по названию
/// без учёта регистра (SQLite Contains чувствителен к регистру кириллицы,
/// поэтому сравнение выполняется после загрузки списка).
/// </summary>
public class DishesSearchTests : IAsyncLifetime
{
    private CafeTestHost _host = null!;
    private DishesController _controller = null!;

    public async Task InitializeAsync()
    {
        _host = await CafeTestHost.CreateAsync();
        _controller = new DishesController(_host.Db);

        _host.Db.Dishes.AddRange(
            new Dish { Name = "Борщ деревенский", Category = "Супы", BasePrice = 280m, Status = DishStatus.Available },
            new Dish { Name = "Салат «Цезарь»", Category = "Салаты", BasePrice = 370m, Status = DishStatus.InMenu },
            new Dish { Name = "Паста Карбонара", Category = "Кухня", BasePrice = 480m, Status = DishStatus.InMenu });
        await _host.Db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
    }

    // Поиск по части названия и фильтр по категории работают вместе
    [Fact]
    public async Task Search_And_Category_Filter_Combine()
    {
        var result = await _controller.Index(status: null, category: "Кухня", q: "паста");

        var view = Assert.IsType<ViewResult>(result);
        var dishes = Assert.IsType<List<Dish>>(view.Model);
        Assert.Equal("Паста Карбонара", Assert.Single(dishes).Name);
    }

}
