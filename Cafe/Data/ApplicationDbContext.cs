using Cafe.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Cafe.Data;

/// <summary>
/// Контекст данных ИС «Кафе»: сущности предметной области + таблицы Identity.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<SeasonalMenu> SeasonalMenus => Set<SeasonalMenu>();
    public DbSet<SeasonalMenuItem> SeasonalMenuItems => Set<SeasonalMenuItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<DiscountCard> DiscountCards => Set<DiscountCard>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // Денежные величины — с точностью 2 знака
        builder.Entity<SeasonalMenu>().HasKey(m => m.MenuId);
        builder.Entity<Dish>().Property(d => d.BasePrice).HasPrecision(18, 2);
        builder.Entity<SeasonalMenuItem>().Property(i => i.Price).HasPrecision(18, 2);
        builder.Entity<OrderItem>().Property(i => i.PricePerUnit).HasPrecision(18, 2);
        builder.Entity<Order>().Property(o => o.Subtotal).HasPrecision(18, 2);
        builder.Entity<Order>().Property(o => o.DiscountPercent).HasPrecision(5, 2);
        builder.Entity<Order>().Property(o => o.TotalAmount).HasPrecision(18, 2);
        builder.Entity<DiscountCard>().Property(c => c.DiscountPercent).HasPrecision(5, 2);

        // В одной позиции меню блюдо встречается один раз
        builder.Entity<SeasonalMenuItem>()
            .HasIndex(i => new { i.MenuId, i.DishId })
            .IsUnique();

        // Номер скидочной карты уникален
        builder.Entity<DiscountCard>()
            .HasIndex(c => c.Number)
            .IsUnique();

        // Композиция: заказ удалён — элементы удаляются вместе с ним
        builder.Entity<Order>()
            .HasMany(o => o.Items)
            .WithOne(i => i.Order!)
            .HasForeignKey(i => i.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        // Историю заказов от блюд не отрываем
        builder.Entity<OrderItem>()
            .HasOne(i => i.Dish!)
            .WithMany(d => d.OrderItems)
            .HasForeignKey(i => i.DishId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<SeasonalMenuItem>()
            .HasOne(i => i.Menu!)
            .WithMany(m => m.Items)
            .HasForeignKey(i => i.MenuId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<SeasonalMenuItem>()
            .HasOne(i => i.Dish!)
            .WithMany(d => d.SeasonalMenuItems)
            .HasForeignKey(i => i.DishId)
            .OnDelete(DeleteBehavior.Restrict);

        // Скидочная карта хранится и после применения к заказам
        builder.Entity<Order>()
            .HasOne(o => o.Card!)
            .WithMany()
            .HasForeignKey(o => o.DiscountCardId)
            .OnDelete(DeleteBehavior.Restrict);

        // Кассир не удаляется при наличии оформленных им заказов
        builder.Entity<Order>()
            .HasOne(o => o.Cashier!)
            .WithMany()
            .HasForeignKey(o => o.CashierId)
            .OnDelete(DeleteBehavior.Restrict);

        // Статусы хранятся строками — читаемо в БД
        builder.Entity<Dish>().Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        builder.Entity<Order>().Property(o => o.Status).HasConversion<string>().HasMaxLength(20);
    }
}
