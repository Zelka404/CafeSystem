using Cafe.Controllers;
using Cafe.Models;
using Cafe.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты справочника скидочных карт постоянных клиентов:
/// регистрация, уникальность номера, удаление карты без истории заказов.
/// </summary>
public class DiscountCardTests : IAsyncLifetime
{
    private CafeTestHost _host = null!;
    private DiscountCardsController _cards = null!;

    public async Task InitializeAsync()
    {
        _host = await CafeTestHost.CreateAsync();
        _cards = CafeTestHost.WithTempData(new DiscountCardsController(_host.Db));
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
    }

    [Fact]
    public async Task Create_Registers_Card()
    {
        var card = new DiscountCard { Number = "1001", DiscountPercent = 5m, OwnerName = "Иван Иванов" };

        var result = await _cards.Create(card);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        var saved = await _host.Db.DiscountCards.AsNoTracking().SingleAsync();
        Assert.Equal("1001", saved.Number);
        Assert.Equal(5m, saved.DiscountPercent);
        Assert.Equal("Иван Иванов", saved.OwnerName);
    }

    // Два клиента не могут зарегистрировать карту с одним номером
    [Fact]
    public async Task Create_Rejects_Duplicate_Number()
    {
        var card = new DiscountCard { Number = "1001", DiscountPercent = 5m, OwnerName = "Иван Иванов" };
        await _cards.Create(card);
        var duplicate = new DiscountCard { Number = "1001", DiscountPercent = 10m, OwnerName = "Пётр Смирнов" };

        var result = await _cards.Create(duplicate);

        var view = Assert.IsType<ViewResult>(result);
        Assert.True(view.ViewData.ModelState[nameof(DiscountCard.Number)]?.Errors.Count > 0);
        Assert.Equal(1, await _host.Db.DiscountCards.CountAsync());
    }

    // По карте, использованной в заказах, хранится история — удалить её нельзя
    [Fact]
    public async Task Delete_Blocked_When_Card_Is_Used_In_Orders()
    {
        var card = new DiscountCard { Number = "1001", DiscountPercent = 5m, OwnerName = "Иван Иванов" };
        _host.Db.DiscountCards.Add(card);
        var cashier = await _host.CreateUserAsync("cashier@cafe.ru", "Cashier_123");
        _host.Db.Orders.Add(new Order
        {
            Status = OrderStatus.New,
            CashierId = cashier.Id,
            DiscountCardId = card.DiscountCardId,
        });
        await _host.Db.SaveChangesAsync();

        var result = await _cards.DeleteConfirmed(card.DiscountCardId);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.NotNull(_cards.TempData["Error"]);
        Assert.True(await _host.Db.DiscountCards.AsNoTracking().AnyAsync(c => c.DiscountCardId == card.DiscountCardId));
    }

}
