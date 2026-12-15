using Cafe.Data;
using Cafe.Models;
using Cafe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Cafe.Controllers;

public class AccountController : Controller
{
    private readonly StaffSetup _setup;
    private readonly ApplicationDbContext _db;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        SignInManager<ApplicationUser> signInManager,
        UserManager<ApplicationUser> userManager,
        ILogger<AccountController> logger, StaffSetup setup, ApplicationDbContext db)
    {
        _signInManager = signInManager;
        _userManager = userManager;
        _logger = logger;
        _setup = setup;
        _db = db;
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Неверный логин или пароль");
            return View(model);
        }

        // Аутентификация: проверка подлинности логина и пароля (раздел 1.1 записки)
        var result = await _signInManager.PasswordSignInAsync(
            user, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            _logger.LogInformation("Пользователь {Email} вошёл в систему", model.Email);

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction(nameof(HomeController.Index), "Home");
        }

        if (result.IsLockedOut)
        {
            ModelState.AddModelError(string.Empty, "Учётная запись временно заблокирована. Повторите попытку позже");
        }
        else
        {
            ModelState.AddModelError(string.Empty, "Неверный логин или пароль");
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    private bool IsManager => User?.IsInRole("Admin") == true;
    private bool MayRegister => IsManager || _setup.Pending ||
        (_setup.Demo && User?.Identity?.IsAuthenticated != true);

    // Создание первого администратора, сотрудника или учебного пользователя.
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register(string? returnUrl = null)
    {
        if (!MayRegister) return Forbid();
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    // POST: /Account/Register — роль определяется сервером
    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model, string? returnUrl = null)
    {
        var first = !IsManager && _setup.Pending;
        if (!first && !MayRegister) return Forbid();
        ViewBag.ReturnUrl = returnUrl;
        if (first && !_setup.Accepts(model.SetupCode))
            ModelState.AddModelError(nameof(model.SetupCode), "Проверьте код в консоли запущенного приложения");
        var role = first ? "Admin" : model.Role;
        if (role is not ("Admin" or "Cashier")) return BadRequest();
        if (!ModelState.IsValid) return View(model);

        // SQLite начинает транзакцию записи до повторной проверки роли.
        // Аккаунт и назначение роли сохраняются только вместе.
        await using var tx = await _db.Database.BeginTransactionAsync();
        if (first && (!_setup.Accepts(model.SetupCode) ||
                      (await _userManager.GetUsersInRoleAsync("Admin")).Count > 0))
            return Forbid();

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
            FullName = model.FullName.Trim(),
        };

        var result = await _userManager.CreateAsync(user, model.Password);

        if (!result.Succeeded)
        {
            // Логин совпадает с e-mail, поэтому дубликат почты даёт сразу две
            // ошибки (DuplicateUserName и DuplicateEmail) — показываем одну
            var hasDuplicateEmail = result.Errors.Any(e => e.Code == "DuplicateEmail");
            foreach (var error in result.Errors)
            {
                if (hasDuplicateEmail && error.Code == "DuplicateUserName")
                {
                    continue;
                }

                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        var assigned = await _userManager.AddToRoleAsync(user, role);
        if (!assigned.Succeeded)
        {
            ModelState.AddModelError(string.Empty, "Не удалось назначить роль сотруднику");
            return View(model);
        }
        await tx.CommitAsync();
        if (first) _setup.Complete();
        if (IsManager)
        {
            TempData["Success"] = $"Сотрудник {user.FullName} зарегистрирован";
            return RedirectToAction("Index", "Home");
        }

        await _signInManager.SignInAsync(user, isPersistent: false);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction(nameof(HomeController.Index), "Home");
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
