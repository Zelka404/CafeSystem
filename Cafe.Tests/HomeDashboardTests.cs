using Cafe.Controllers;
using Cafe.Models;
using Cafe.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты главной страницы (панели персонала): счётчики системы.
/// </summary>
public class HomeDashboardTests : IAsyncLifetime
{
    private CafeTestHost _host = null!;

    public async Task InitializeAsync()
    {
        _host = await CafeTestHost.CreateAsync();
        await _host.SeedAsync();
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
    }

    [Fact]
    public async Task Index_Shows_System_Counters()
    {
        var admin = await _host.Users.FindByEmailAsync("admin@cafe.ru");
        Assert.NotNull(admin);

        var controller = CafeTestHost.WithTempData(new HomeController(_host.Db));
        controller.ControllerContext = _host.ControllerContextFor(admin!);

        var result = await controller.Index();

        Assert.IsType<ViewResult>(result);
        Assert.Equal(8, controller.ViewBag.DishCount);            // 9 блюд минус архивированный глинтвейн
        Assert.Equal("Зимнее меню 2026–2027", controller.ViewBag.ActiveMenuName);
        Assert.Equal(4, controller.ViewBag.ActiveMenuItems);
        Assert.Equal(3, controller.ViewBag.Cards);
        Assert.Equal(3, controller.ViewBag.OpenOrders);            // оплачен + рассчитан + новый

        // «заказов за сегодня» сверяется с базой (не зависит от времени суток теста)
        var expectedToday = await _host.Db.Orders.AsNoTracking()
            .CountAsync(o => o.CreatedAt.Date == DateTime.Today);
        Assert.Equal(expectedToday, controller.ViewBag.OrdersToday);
    }
}
