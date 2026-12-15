using System.ComponentModel.DataAnnotations;

namespace Cafe.Models;

/// <summary>
/// Заказ (раздел 2.4 записки): идентификатор, дата и время создания,
/// статус, итоговая стоимость; содержит элементы заказа.
/// </summary>
public class Order
{
    public int OrderId { get; set; }

    [Display(Name = "Дата и время создания")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    [Display(Name = "Состояние")]
    public OrderStatus Status { get; set; } = OrderStatus.New;

    /// <summary>Сумма без скидки (заполняется при расчёте).</summary>
    [Display(Name = "Сумма без скидки, ₽")]
    public decimal Subtotal { get; set; }

    /// <summary>Применённый процент скидки (0 — карта не применялась).</summary>
    [Display(Name = "Скидка, %")]
    public decimal DiscountPercent { get; set; }

    /// <summary>Итоговая стоимость с учётом скидки.</summary>
    [Display(Name = "Итоговая стоимость, ₽")]
    public decimal TotalAmount { get; set; }

    /// <summary>Кассир, оформивший заказ.</summary>
    public string CashierId { get; set; } = string.Empty;
    public ApplicationUser? Cashier { get; set; }

    /// <summary>Скидочная карта, применённая к заказу.</summary>
    public int? DiscountCardId { get; set; }
    public DiscountCard? Card { get; set; }

    /// <summary>Элементы заказа (композиция: при удалении заказа удаляются и его элементы).</summary>
    public List<OrderItem> Items { get; set; } = new();
}
