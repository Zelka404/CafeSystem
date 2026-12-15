using System.ComponentModel.DataAnnotations;

namespace Cafe.Models;

/// <summary>
/// Элемент заказа — связующая сущность между заказом и блюдом (раздел 2.4):
/// количество и цена за единицу.
/// </summary>
public class OrderItem
{
    public int OrderItemId { get; set; }

    public int OrderId { get; set; }
    public Order? Order { get; set; }

    public int DishId { get; set; }
    public Dish? Dish { get; set; }

    [Range(1, 1000, ErrorMessage = "Количество — от 1 до 1000 порций")]
    [Display(Name = "Количество")]
    public int Quantity { get; set; }

    [Display(Name = "Цена за единицу, ₽")]
    public decimal PricePerUnit { get; set; }

    /// <summary>Стоимость позиции: количество × цена за единицу.</summary>
    public decimal GetSubtotal() => PricePerUnit * Quantity;
}
