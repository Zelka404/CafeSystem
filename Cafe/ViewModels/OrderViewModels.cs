using System.ComponentModel.DataAnnotations;

namespace Cafe.ViewModels;

/// <summary>
/// Строка формы оформления заказа: пункт меню или блюдо постоянного меню,
/// количество, выбран ли.
/// SeasonalMenuItemId заполнен для позиций сезонного меню; для блюд
/// постоянного меню (состояние «Доступно») он равен null.
/// </summary>
public class OrderPositionRow
{
    public int? SeasonalMenuItemId { get; set; }
    public int DishId { get; set; }
    public string DishName { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Price { get; set; }

    public bool Selected { get; set; }

    [Range(0, 1000)]
    public int Quantity { get; set; }
}

/// <summary>Форма оформления заказа кассиром (прецедент «Оформить заказ»).</summary>
public class OrderCreateViewModel
{
    public List<OrderPositionRow> Positions { get; set; } = new();

    [Display(Name = "Номер скидочной карты")]
    public string? CardNumber { get; set; }

    /// <summary>Есть ли в форме хотя бы одна доступная для заказа позиция.</summary>
    public bool HasPositions => Positions.Count > 0;
}

/// <summary>Применение скидочной карты к заказу.</summary>
public class ApplyCardViewModel
{
    [Required(ErrorMessage = "Укажите номер карты")]
    [Display(Name = "Номер скидочной карты")]
    public string CardNumber { get; set; } = string.Empty;
}
