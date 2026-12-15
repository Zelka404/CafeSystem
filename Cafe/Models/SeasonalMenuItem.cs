using System.ComponentModel.DataAnnotations;

namespace Cafe.Models;

/// <summary>
/// Позиция сезонного меню: блюдо и его цена на текущий сезон
/// (прецедент «Сформировать меню на сезон», шаг 4 — актуальные цены).
/// </summary>
public class SeasonalMenuItem
{
    public int SeasonalMenuItemId { get; set; }

    public int MenuId { get; set; }
    public SeasonalMenu? Menu { get; set; }

    public int DishId { get; set; }
    public Dish? Dish { get; set; }

    [Required(ErrorMessage = "Укажите цену на сезон")]
    [Range(0.01, 1000000, ErrorMessage = "Цена должна быть больше нуля")]
    [Display(Name = "Цена на сезон, ₽")]
    public decimal Price { get; set; }
}
