using Cafe.Data;
using Cafe.Models;
using Cafe.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты первичного наполнения базы (DbInitializer):
/// роли, пользователи, справочник блюд, активное меню, карты, демо-заказы;
/// повторный запуск не дублирует данные.
/// </summary>
public class DbInitializerTests : IAsyncLifetime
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

    // Идемпотентность: повторный запуск seed ничего не дублирует
    [Fact]
    public async Task Seed_Is_Idempotent()
    {
        await _host.SeedAsync();

        Assert.Equal(9, await _host.Db.Dishes.AsNoTracking().CountAsync());
        Assert.Equal(1, await _host.Db.SeasonalMenus.AsNoTracking().CountAsync());
        Assert.Equal(3, await _host.Db.DiscountCards.AsNoTracking().CountAsync());
        Assert.Equal(3, await _host.Db.Orders.AsNoTracking().CountAsync());
        Assert.Equal(2, await _host.Db.Users.AsNoTracking().CountAsync());
    }
}
