using Microsoft.AspNetCore.DataProtection;
using System.Security.Claims;
using Cafe.Controllers;
using Cafe.Data;
using Cafe.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Cafe.Tests.Infrastructure;

/// <summary>
/// Мини-хост для юнит-тестов контроллеров: настоящие сервисы ASP.NET Core Identity
/// и настоящий EF Core + SQLite, но база живёт в памяти и создаётся заново
/// для каждого теста, поэтому тесты полностью изолированы друг от друга.
/// </summary>
public sealed class CafeTestHost : IAsyncDisposable
{
    public ServiceProvider Services { get; }
    public ApplicationDbContext Db { get; }
    public UserManager<ApplicationUser> Users { get; }
    public SignInManager<ApplicationUser> SignIn { get; }

    private readonly SqliteConnection _connection;

    private CafeTestHost(ServiceProvider services, ApplicationDbContext db,
        UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        SqliteConnection connection)
    {
        Services = services;
        Db = db;
        Users = users;
        SignIn = signIn;
        _connection = connection;
    }

    public static async Task<CafeTestHost> CreateAsync()
    {
        // SQLite в памяти: схема создаётся EnsureCreated, данные живут
        // в открытом соединении и исчезают при освобождении хоста
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDataProtection().UseEphemeralDataProtectionProvider();
        services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));

        // MVC-сервисы: RedirectToAction/View в контроллерах требуют
        // IUrlHelperFactory и ITempDataDictionaryFactory
        services.AddRouting();
        services.AddControllersWithViews();

        // Настройки Identity — точно такие же, как в Program.cs приложения
        services.AddIdentity<ApplicationUser, IdentityRole>(options =>
            {
                options.Password.RequiredLength = 6;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders()
            .AddErrorDescriber<RussianIdentityErrorDescriber>();

        // Аксессор с обычным свойством: AsyncLocal-значения HttpContextAccessor
        // не переживают переход между async-контекстами теста и хоста
        var accessor = new FixedContextAccessor();
        services.AddSingleton<IHttpContextAccessor>(accessor);

        var provider = services.BuildServiceProvider();

        // HttpContext по умолчанию: SignInManager ставит cookie,
        // а сервисы аутентификации берутся из RequestServices
        accessor.HttpContext = new DefaultHttpContext { RequestServices = provider };

        var db = provider.GetRequiredService<ApplicationDbContext>();
        await db.Database.EnsureCreatedAsync();

        // Роли, как в DbInitializer приложения: регистрация и тесты
        // назначают роль «Cashier»/«Admin»
        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { "Admin", "Cashier" })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var users = provider.GetRequiredService<UserManager<ApplicationUser>>();
        var signIn = provider.GetRequiredService<SignInManager<ApplicationUser>>();

        return new CafeTestHost(provider, db, users, signIn, connection);
    }

    /// <summary>Создать пользователя с паролем и ролью через настоящий UserManager.</summary>
    public async Task<ApplicationUser> CreateUserAsync(
        string email, string password, string? role = null, string fullName = "Тестовый пользователь")
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
        };
        var result = await Users.CreateAsync(user, password);
        Assert.True(result.Succeeded,
            string.Join("; ", result.Errors.Select(e => e.Description)));

        if (role != null)
        {
            await Users.AddToRoleAsync(user, role);
        }

        return user;
    }

    /// <summary>
    /// HttpContext с аутентификацией указанного пользователя —
    /// подставляется в ControllerContext тестируемого контроллера.
    /// </summary>
    public HttpContext ContextFor(ApplicationUser user)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? user.Email!),
        };
        var identity = new ClaimsIdentity(claims, "Test");
        return new DefaultHttpContext
        {
            RequestServices = Services,
            User = new ClaimsPrincipal(identity),
        };
    }

    /// <summary>
    /// ControllerContext с аутентификацией пользователя: со RouteData
    /// и ActionDescriptor, чтобы RedirectToAction корректно создавал UrlHelper.
    /// </summary>
    public ControllerContext ControllerContextFor(ApplicationUser user) => new()
    {
        HttpContext = ContextFor(user),
        RouteData = new RouteData(),
        ActionDescriptor = new ControllerActionDescriptor(),
    };

    /// <summary>Контроллер учётных записей с настоящими SignInManager/UserManager.</summary>
    public AccountController CreateAccountController(StaffSetup? setup = null) =>
        WithTempData(new AccountController(SignIn, Users, NullLogger<AccountController>.Instance, setup ?? new StaffSetup(true), Db));

    /// <summary>TempData для контроллера, созданного вручную (без MVC-конвейера).</summary>
    public static T WithTempData<T>(T controller) where T : Controller
    {
        controller.TempData = new TempDataDictionary(
            new DefaultHttpContext(), NullTempDataProvider.Instance);
        return controller;
    }

    /// <summary>Наполнение базы демо-данными (как при первом запуске приложения).</summary>
    public async Task SeedAsync()
    {
        using var scope = Services.CreateScope();
        await DbInitializer.SeedAsync(scope.ServiceProvider);
    }

    public async ValueTask DisposeAsync()
    {
        await Db.DisposeAsync();
        await Services.DisposeAsync();
        await _connection.DisposeAsync();
    }

    private sealed class FixedContextAccessor : IHttpContextAccessor
    {
        public HttpContext? HttpContext { get; set; }
    }

    private sealed class NullTempDataProvider : ITempDataProvider
    {
        public static readonly NullTempDataProvider Instance = new();

        public IDictionary<string, object?> LoadTempData(HttpContext context)
            => new Dictionary<string, object?>();

        public void SaveTempData(HttpContext context, IDictionary<string, object?> values)
        {
        }
    }
}

