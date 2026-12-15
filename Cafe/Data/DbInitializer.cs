using Cafe.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Data;

/// <summary>
/// Первоначальное наполнение базы: роли, пользователи, справочник блюд,
/// действующее сезонное меню, скидочные карты и демо-заказы.
/// Выполняется при каждом запуске, но добавляет только то, чего ещё нет.
/// </summary>
public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var db = services.GetRequiredService<ApplicationDbContext>();

        // 1. Роли: Администратор и Кассир
        foreach (var role in new[] { "Admin", "Cashier" })
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // 2. Пользователи
        if (await userManager.FindByEmailAsync("admin@cafe.ru") == null)
        {
            var admin = new ApplicationUser
            {
                UserName = "admin@cafe.ru",
                Email = "admin@cafe.ru",
                EmailConfirmed = true,
                FullName = "Системный администратор",
            };
            await userManager.CreateAsync(admin, "Admin_123");
            await userManager.AddToRoleAsync(admin, "Admin");
        }

        if (await userManager.FindByEmailAsync("cashier@cafe.ru") == null)
        {
            var cashier = new ApplicationUser
            {
                UserName = "cashier@cafe.ru",
                Email = "cashier@cafe.ru",
                EmailConfirmed = true,
                FullName = "Анна Кассирова",
                CashRegisterNumber = "2",
            };
            await userManager.CreateAsync(cashier, "Cashier_123");
            await userManager.AddToRoleAsync(cashier, "Cashier");
        }

        // 3. Справочник блюд (статусы — по диаграмме состояний блюда)
        if (!db.Dishes.Any())
        {
            db.Dishes.AddRange(
                new Dish { Name = "Борщ деревенский", Category = "Супы", BasePrice = 280m, Status = DishStatus.Available, CreatedAt = DateTime.Now.AddDays(-40) },
                new Dish { Name = "Суп-крем грибной", Category = "Супы", BasePrice = 320m, Status = DishStatus.InMenu, CreatedAt = DateTime.Now.AddDays(-38) },
                new Dish { Name = "Стейк из индейки", Category = "Кухня", BasePrice = 590m, Status = DishStatus.InMenu, CreatedAt = DateTime.Now.AddDays(-37) },
                new Dish { Name = "Паста Карбонара", Category = "Кухня", BasePrice = 480m, Status = DishStatus.InMenu, CreatedAt = DateTime.Now.AddDays(-36) },
                new Dish { Name = "Салат «Цезарь»", Category = "Салаты", BasePrice = 350m, Status = DishStatus.InMenu, CreatedAt = DateTime.Now.AddDays(-35) },
                new Dish { Name = "Чизкейк «Нью-Йорк»", Category = "Десерты", BasePrice = 290m, Status = DishStatus.Available, CreatedAt = DateTime.Now.AddDays(-34) },
                new Dish { Name = "Лимонад «Летний бриз»", Category = "Напитки", BasePrice = 180m, Status = DishStatus.OutOfStock, CreatedAt = DateTime.Now.AddDays(-30) },
                new Dish { Name = "Круассан с миндалём", Category = "Выпечка", BasePrice = 150m, Status = DishStatus.New, CreatedAt = DateTime.Now.AddDays(-1) },
                new Dish { Name = "Глинтвейн домашний", Category = "Напитки", BasePrice = 350m, Status = DishStatus.Archived, CreatedAt = DateTime.Now.AddDays(-90) });
            await db.SaveChangesAsync();
        }

        // 4. Сезонное меню (активное)
        if (!db.SeasonalMenus.Any())
        {
            var menu = new SeasonalMenu
            {
                SeasonName = "Зимнее меню 2026–2027",
                StartDate = new DateTime(2026, 12, 1),
                EndDate = new DateTime(2027, 2, 28),
                IsActive = true,
            };
            db.SeasonalMenus.Add(menu);
            await db.SaveChangesAsync();

            var dishes = await db.Dishes.ToListAsync();
            Dish By(string name) => dishes.First(d => d.Name == name);

            db.SeasonalMenuItems.AddRange(
                new SeasonalMenuItem { MenuId = menu.MenuId, DishId = By("Суп-крем грибной").DishId, Price = 330m },
                new SeasonalMenuItem { MenuId = menu.MenuId, DishId = By("Стейк из индейки").DishId, Price = 620m },
                new SeasonalMenuItem { MenuId = menu.MenuId, DishId = By("Паста Карбонара").DishId, Price = 500m },
                new SeasonalMenuItem { MenuId = menu.MenuId, DishId = By("Салат «Цезарь»").DishId, Price = 370m });
            await db.SaveChangesAsync();
        }

        // 5. Скидочные карты
        if (!db.DiscountCards.Any())
        {
            db.DiscountCards.AddRange(
                new DiscountCard { Number = "1001", DiscountPercent = 5m, OwnerName = "Иван Иванов" },
                new DiscountCard { Number = "1002", DiscountPercent = 10m, OwnerName = "Пётр Смирнов" },
                new DiscountCard { Number = "1003", DiscountPercent = 15m, OwnerName = "Мария Кузнецова" });
            await db.SaveChangesAsync();
        }

        // 6. Демо-заказы в разных состояниях
        if (!db.Orders.Any())
        {
            var cashier = await userManager.FindByEmailAsync("cashier@cafe.ru");
            var menu = await db.SeasonalMenus.FirstAsync(m => m.IsActive);
            var items = await db.SeasonalMenuItems
                .Include(i => i.Dish)
                .Where(i => i.MenuId == menu.MenuId)
                .ToListAsync();
            var cards = await db.DiscountCards.ToListAsync();

            // Заказ 1: оплачен, с картой 10 %
            var paid = new Order
            {
                CreatedAt = DateTime.Now.AddHours(-3),
                Status = OrderStatus.Paid,
                CashierId = cashier!.Id,
                Card = cards.First(c => c.Number == "1002"),
                DiscountPercent = 10m,
            };
            paid.Items.Add(new OrderItem { DishId = items.First(i => i.Dish!.Name == "Паста Карбонара").DishId, Quantity = 2, PricePerUnit = 500m });
            paid.Items.Add(new OrderItem { DishId = items.First(i => i.Dish!.Name == "Салат «Цезарь»").DishId, Quantity = 1, PricePerUnit = 370m });
            paid.Subtotal = paid.Items.Sum(i => i.GetSubtotal());
            paid.TotalAmount = paid.Subtotal * (1 - paid.DiscountPercent / 100m);

            // Заказ 2: рассчитан, без карты
            var calc = new Order
            {
                CreatedAt = DateTime.Now.AddHours(-1),
                Status = OrderStatus.Calculated,
                CashierId = cashier!.Id,
            };
            calc.Items.Add(new OrderItem { DishId = items.First(i => i.Dish!.Name == "Стейк из индейки").DishId, Quantity = 1, PricePerUnit = 620m });
            calc.Items.Add(new OrderItem { DishId = items.First(i => i.Dish!.Name == "Суп-крем грибной").DishId, Quantity = 1, PricePerUnit = 330m });
            calc.Subtotal = calc.Items.Sum(i => i.GetSubtotal());
            calc.TotalAmount = calc.Subtotal;

            // Заказ 3: новый — выполняется выбор блюд
            var fresh = new Order
            {
                CreatedAt = DateTime.Now.AddMinutes(-10),
                Status = OrderStatus.New,
                CashierId = cashier!.Id,
            };
            fresh.Items.Add(new OrderItem { DishId = items.First(i => i.Dish!.Name == "Салат «Цезарь»").DishId, Quantity = 2, PricePerUnit = 370m });

            db.Orders.AddRange(paid, calc, fresh);
            await db.SaveChangesAsync();
        }
    }
}
