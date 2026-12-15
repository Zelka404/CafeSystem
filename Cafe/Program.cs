using Microsoft.AspNetCore.DataProtection;
using Cafe.Data;
using Cafe.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var setup = new StaffSetup(Cafe.BuildFlags.IsDebug);
builder.Services.AddSingleton(setup);
var mode = setup.Demo ? "debug" : "release";
var connection = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
    {
        DataSource = Path.Combine(builder.Environment.ContentRootPath, $"cafe.{mode}.db")
    }.ToString();
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
builder.Services.AddDataProtection().SetApplicationName($"Cafe.{mode}");

// ASP.NET Core Identity: пользователи, роли, cookie-аутентификация
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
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

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = $"Cafe.{mode}.Identity";
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
});

builder.Services.AddControllersWithViews(options =>
{
    // Русские сообщения привязки модели (по умолчанию — английские,
    // например «The value 'x' is not valid for …»)
    var binding = options.ModelBindingMessageProvider;
    binding.SetAttemptedValueIsInvalidAccessor((value, field)
        => $"Значение «{value}» не подходит для поля «{field}»");
    binding.SetUnknownValueIsInvalidAccessor((field)
        => $"Значение поля «{field}» не распознано");
    binding.SetMissingBindRequiredValueAccessor((field)
        => $"Укажите значение поля «{field}»");
    binding.SetMissingKeyOrValueAccessor(()
        => "Укажите значение");
    binding.SetMissingRequestBodyRequiredValueAccessor(()
        => "Заполните обязательные поля формы");
    binding.SetValueMustNotBeNullAccessor((field)
        => $"Поле «{field}» не может быть пустым");
    binding.SetNonPropertyAttemptedValueIsInvalidAccessor((value)
        => $"Значение «{value}» не подходит для этого поля");
    binding.SetNonPropertyUnknownValueIsInvalidAccessor(()
        => "Значение не распознано");
});

if (builder.Environment.IsEnvironment("LocalTest"))
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();

var app = builder.Build();

// Русская культура: десятичная запятая в формах и выводе
var cultures = new[] { "ru-RU" };
app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("ru-RU")
    .AddSupportedCultures(cultures)
    .AddSupportedUICultures(cultures));

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

// Применение EF Core-миграций выполняется при любой сборке (создание схемы БД).
// Наполнение базы демо-данными — только в отладочной сборке (условная
// компиляция): в Release-конфигурации база создаётся пустой, без демо-записей.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    db.Database.Migrate();
    var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    foreach (var name in new[] { "Admin", "Cashier" })
        if (!await roles.RoleExistsAsync(name))
            if (!(await roles.CreateAsync(new IdentityRole(name))).Succeeded)
                throw new InvalidOperationException($"Не удалось создать роль {name}");
#if DEBUG
    // Отладочная сборка (F5 в Visual Studio): роли, демо-пользователи,
    // справочник блюд, сезонное меню, скидочные карты и демо-заказы.
    await DbInitializer.SeedAsync(scope.ServiceProvider);
#else
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    if ((await users.GetUsersInRoleAsync("Admin")).Count == 0)
        Console.WriteLine($"Код первого администратора: {setup.Begin()}");
#endif
}

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

