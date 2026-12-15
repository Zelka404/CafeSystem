using Cafe.Models;

namespace Cafe;

/// <summary>
/// Классы Bootstrap-бейджей (badge text-bg-*) для состояний блюда и заказа.
/// Используются представлениями при отрисовке списков и карточек.
/// </summary>
public static class BadgeStyles
{
    /// <summary>Бейдж для состояния блюда (диаграмма состояний блюда).</summary>
    public static string For(DishStatus status) => status switch
    {
        DishStatus.New => "text-bg-info",
        DishStatus.Available => "text-bg-success",
        DishStatus.InMenu => "text-bg-primary",
        DishStatus.OutOfStock => "text-bg-warning",
        _ => "text-bg-secondary",
    };

    /// <summary>Бейдж для состояния заказа (диаграмма состояний заказа).</summary>
    public static string For(OrderStatus status) => status switch
    {
        OrderStatus.New => "text-bg-info",
        OrderStatus.Calculated => "text-bg-primary",
        OrderStatus.Paid => "text-bg-success",
        OrderStatus.InCooking => "text-bg-warning",
        OrderStatus.Ready => "text-bg-warning",
        OrderStatus.Cancelled => "text-bg-danger",
        _ => "text-bg-secondary",
    };
}
