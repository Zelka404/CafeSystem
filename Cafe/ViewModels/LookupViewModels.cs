using Cafe.Models;

namespace Cafe.ViewModels;

/// <summary>
/// Строка списка недавних заказов на странице «Проверить заказ»:
/// номер, дата и время создания, состояние, итоговая стоимость.
/// </summary>
public class RecentOrderRow
{
    public int OrderId { get; set; }

    public DateTime CreatedAt { get; set; }

    public OrderStatus Status { get; set; }

    public decimal TotalAmount { get; set; }
}

/// <summary>Модель страницы «Проверить заказ»: форма поиска + недавние заказы.</summary>
public class LookupIndexViewModel
{
    /// <summary>Номер заказа, который посетитель искал, но не нашёл (для alert).</summary>
    public int? NotFoundOrder { get; set; }

    public List<RecentOrderRow> RecentOrders { get; set; } = new();
}
