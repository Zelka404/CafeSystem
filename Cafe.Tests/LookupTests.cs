using Cafe.Controllers;
using Cafe.Models;
using Cafe.ViewModels;
using Cafe.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты прецедента «Просмотреть состав и стоимость своего заказа»:
/// посетитель без входа ищет заказ по номеру.
/// </summary>
public class LookupTests : IAsyncLifetime
{
    private CafeTestHost _host = null!;
    private LookupController _lookup = null!;
    private int _orderId;
    private string _cashierId = null!;

    public async Task InitializeAsync()
    {
        _host = await CafeTestHost.CreateAsync();
        _lookup = new LookupController(_host.Db);

        var cashier = await _host.CreateUserAsync("cashier@cafe.ru", "Cashier_123");
        _cashierId = cashier.Id;
        var dish = new Dish { Name = "Паста Карбонара", Category = "Кухня", BasePrice = 480m, Status = DishStatus.InMenu };
        _host.Db.Dishes.Add(dish);
        await _host.Db.SaveChangesAsync();

        var order = new Order
        {
            CreatedAt = new DateTime(2026, 1, 1, 9, 0, 0),
            Status = OrderStatus.Calculated,
            CashierId = cashier.Id,
            Subtotal = 500m,
            TotalAmount = 450m
        };
        order.Items.Add(new OrderItem { DishId = dish.DishId, Quantity = 1, PricePerUnit = 500m });
        _host.Db.Orders.Add(order);
        await _host.Db.SaveChangesAsync();

        _orderId = order.OrderId;
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
    }

    // Посетитель находит заказ по номеру и видит состав и стоимость
    [Fact]
    public async Task Details_Finds_Order_By_Number()
    {
        var result = await _lookup.Details(_orderId);

        var view = Assert.IsType<ViewResult>(result);
        var order = Assert.IsType<Order>(view.Model);
        Assert.Equal(_orderId, order.OrderId);
        Assert.Equal(OrderStatus.Calculated, order.Status);
        Assert.Single(order.Items);
        Assert.Equal(450m, order.TotalAmount);
    }

    // Неизвестный номер заказа возвращает посетителя на форму поиска
    [Fact]
    public async Task Details_With_Unknown_Number_Shows_Search_Again()
    {
        var result = await _lookup.Details(9999);

        var view = Assert.IsType<ViewResult>(result);
        Assert.Equal("Index", view.ViewName);
        var model = Assert.IsType<LookupIndexViewModel>(view.Model);
        Assert.Equal(9999, model.NotFoundOrder);
        Assert.Single(model.RecentOrders);
    }

}
