using Cafe.Data;
using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using Cafe.Controllers;
using Cafe.Models;
using Cafe.Tests.Infrastructure;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Xunit;

namespace Cafe.Tests;

/// <summary>
/// Юнит-тесты аутентификации: регистрация кассира, вход, неверный пароль,
/// блокировка учётной записи после неудачных попыток.
/// </summary>
public class AccountTests : IAsyncLifetime
{
    private CafeTestHost _host = null!;

    public async Task InitializeAsync()
    {
        _host = await CafeTestHost.CreateAsync();
    }

    public async Task DisposeAsync()
    {
        await _host.DisposeAsync();
    }

    // В Debug гость может выбрать любую из двух учебных ролей
    [Fact]
    public async Task DebugRegistrationSupportsBothRoles()
    {
        var controller = _host.CreateAccountController();
        var model = new RegisterViewModel
        {
            FullName = "Мария Кузнецова",
            Email = "maria@cafe.ru",
            Password = "Cashier_123",
            ConfirmPassword = "Cashier_123",
        };

        var result = await controller.Register(model);

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Home", redirect.ControllerName);

        var user = await _host.Users.FindByEmailAsync("maria@cafe.ru");
        Assert.NotNull(user);
        Assert.Equal("Мария Кузнецова", user!.FullName);
        Assert.True(await _host.Users.IsInRoleAsync(user, "Cashier"));
        Assert.False(await _host.Users.IsInRoleAsync(user, "Admin"));

        var guest = _host.CreateAccountController(new StaffSetup(true));
        Assert.IsType<RedirectToActionResult>(await guest.Register(Employee("Admin")));
        var admin = Assert.Single(await _host.Users.GetUsersInRoleAsync("Admin"));
        Assert.Equal("staff@example.test", admin.Email);
        Assert.False(await _host.Users.IsInRoleAsync(admin, "Cashier"));
    }

    // Дубликат e-mail: ошибки Identity выдаются на русском
    // (RussianIdentityErrorDescriber), а не на английском по умолчанию
    [Fact]
    public async Task Register_With_Duplicate_Email_Shows_Russian_Error()
    {
        await _host.CreateUserAsync("taken@cafe.ru", "Cashier_123");
        var controller = _host.CreateAccountController();

        var model = new RegisterViewModel
        {
            FullName = "Пётр Смирнов",
            Email = "taken@cafe.ru",
            Password = "Cashier_456",
            ConfirmPassword = "Cashier_456",
        };

        var result = await controller.Register(model);

        var view = Assert.IsType<ViewResult>(result);
        var messages = controller.ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .ToList();
        Assert.Contains(messages, m => m.Contains("уже зарегистрирован", StringComparison.Ordinal));
        Assert.DoesNotContain(messages, m => m.Contains("already taken", StringComparison.Ordinal));
        Assert.Null(await _host.Users.FindByEmailAsync("Cashier_456@cafe.ru"));
    }

    // Вход с верными учётными данными перенаправляет на главную страницу
    [Fact]
    public async Task Login_With_Valid_Credentials_Redirects_To_Home()
    {
        await _host.CreateUserAsync("cashier@cafe.ru", "Cashier_123", "Cashier");
        var controller = _host.CreateAccountController();

        var result = await controller.Login(new LoginViewModel
        {
            Email = "cashier@cafe.ru",
            Password = "Cashier_123",
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Home", redirect.ControllerName);
    }

    // После пяти неудачных попыток учётная запись блокируется на 10 минут
    [Fact]
    public async Task Login_Locks_Account_After_Five_Failures()
    {
        await _host.CreateUserAsync("cashier@cafe.ru", "Cashier_123", "Cashier");
        var controller = _host.CreateAccountController();
        var wrongPassword = new LoginViewModel { Email = "cashier@cafe.ru", Password = "Wrong_999" };

        for (var attempt = 0; attempt < 5; attempt++)
        {
            await controller.Login(wrongPassword);
            // реальный HTTP-запрос приходит с чистым ModelState,
            // при прямом вызове контроллера ошибки нужно сбрасывать
            controller.ModelState.Clear();
        }

        // даже с верным паролем вход блокируется
        var result = await controller.Login(new LoginViewModel
        {
            Email = "cashier@cafe.ru",
            Password = "Cashier_123",
        });

        Assert.IsType<ViewResult>(result);
        Assert.True(controller.ModelState[string.Empty]?.Errors
            .Any(e => e.ErrorMessage.Contains("заблокирована")));
    }


    private static RegisterViewModel Employee(string role = "Cashier", string? code = null) =>
        new() { Email = "staff@example.test", FullName = "Сотрудник", Password = "Example_123",
                ConfirmPassword = "Example_123", Role = role, SetupCode = code };

    [Fact]
    public async Task InitialSetupRequiresCodeAndClosesAfterFirstAdmin()
    {
        var setup = new StaffSetup(false);
        var code = setup.Begin();
        var invalid = _host.CreateAccountController(setup);
        Assert.IsType<ViewResult>(await invalid.Register(Employee(code: "wrong")));
        Assert.Empty(_host.Db.Users);
        var controller = _host.CreateAccountController(setup);
        Assert.IsType<RedirectToActionResult>(await controller.Register(Employee(code: code)));
        var admin = Assert.Single(await _host.Users.GetUsersInRoleAsync("Admin"));
        Assert.Equal("staff@example.test", admin.Email);
        Assert.False(setup.Pending);
        Assert.IsType<ForbidResult>(await controller.Register(Employee(code: code)));
    }

    [Fact]
    public async Task ReleaseRejectsGuestAndCashierRegistration()
    {
        var controller = _host.CreateAccountController(new StaffSetup(false));
        Assert.IsType<ForbidResult>(controller.Register());
        Assert.IsType<ForbidResult>(await controller.Register(Employee("Admin")));
        var user = await _host.CreateUserAsync("worker@example.test", "Cashier_123", "Cashier");
        controller.ControllerContext = _host.ControllerContextFor(user);
        Assert.IsType<ForbidResult>(await controller.Register(Employee("Admin")));
        Assert.Empty(await _host.Users.GetUsersInRoleAsync("Admin"));
    }

    [Fact]
    public async Task AdminAddsCashierWithoutChangingSession()
    {
        var admin = await _host.CreateUserAsync("owner@example.test", "Owner_123", "Admin");
        var controller = _host.CreateAccountController(new StaffSetup(false));
        controller.ControllerContext = _host.ControllerContextFor(admin);
        ((ClaimsIdentity)controller.User.Identity!).AddClaim(new Claim(ClaimTypes.Role, "Admin"));
        Assert.IsType<RedirectToActionResult>(await controller.Register(Employee()));
        var cashier = Assert.Single(await _host.Users.GetUsersInRoleAsync("Cashier"));
        Assert.Equal("staff@example.test", cashier.Email);
        Assert.Equal(admin.Id, _host.Users.GetUserId(controller.User));
    }
}
