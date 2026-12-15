namespace Cafe.Models;

/// <summary>Состояния заказа — по диаграмме состояний заказа (раздел 2.7 записки).</summary>
public enum OrderStatus
{
    /// <summary>Новый — заказ создан кассиром, выполняется выбор блюд.</summary>
    New = 0,

    /// <summary>Рассчитан — система вычислила итоговую стоимость.</summary>
    Calculated = 1,

    /// <summary>Оплачен — оплата произведена, сформирован чек.</summary>
    Paid = 2,

    /// <summary>В готовке — заказ передан на кухню.</summary>
    InCooking = 3,

    /// <summary>Готов к выдаче — повар подтвердил готовность.</summary>
    Ready = 4,

    /// <summary>Выдан и закрыт — заказ передан посетителю.</summary>
    IssuedAndClosed = 5,

    /// <summary>Отменён — посетитель отказался от заказа до оплаты.</summary>
    Cancelled = 6,
}

public static class OrderStatusNames
{
    public static readonly Dictionary<OrderStatus, string> Names = new()
    {
        { OrderStatus.New, "Новый" },
        { OrderStatus.Calculated, "Рассчитан" },
        { OrderStatus.Paid, "Оплачен" },
        { OrderStatus.InCooking, "В готовке" },
        { OrderStatus.Ready, "Готов к выдаче" },
        { OrderStatus.IssuedAndClosed, "Выдан и закрыт" },
        { OrderStatus.Cancelled, "Отменён" },
    };

    public static string Of(OrderStatus s) => Names.TryGetValue(s, out var n) ? n : s.ToString();
}
