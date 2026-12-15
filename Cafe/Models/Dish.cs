using System.ComponentModel.DataAnnotations;

namespace Cafe.Models;

/// <summary>Состояния блюда — по диаграмме состояний блюда (раздел 2.8 записки).</summary>
public enum DishStatus
{
    /// <summary>Новое — блюдо добавлено в справочник, заполняется карточка.</summary>
    New = 0,

    /// <summary>Доступно — позиция активирована, может быть включена в сезонное меню.</summary>
    Available = 1,

    /// <summary>В сезонном меню — блюдо доступно для выбора при формировании заказа.</summary>
    InMenu = 2,

    /// <summary>Недоступно — порции блюда исчерпаны.</summary>
    OutOfStock = 3,

    /// <summary>Архивировано — удалено из справочника или списано.</summary>
    Archived = 4,
}

public static class DishStatusNames
{
    public static readonly Dictionary<DishStatus, string> Names = new()
    {
        { DishStatus.New, "Новое" },
        { DishStatus.Available, "Доступно" },
        { DishStatus.InMenu, "В сезонном меню" },
        { DishStatus.OutOfStock, "Недоступно" },
        { DishStatus.Archived, "Архивировано" },
    };

    public static string Of(DishStatus s) => Names.TryGetValue(s, out var n) ? n : s.ToString();
}

/// <summary>
/// Блюдо/Напиток — элемент справочника продукции кафе (раздел 2.4 записки):
/// идентификатор, наименование, категория, базовая цена, статус.
/// </summary>
public class Dish
{
    public int DishId { get; set; }

    [Required(ErrorMessage = "Укажите наименование блюда")]
    [Display(Name = "Наименование")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите категорию")]
    [Display(Name = "Категория")]
    public string Category { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите базовую цену")]
    [Range(0.01, 1000000, ErrorMessage = "Цена должна быть больше нуля")]
    [Display(Name = "Базовая цена, ₽")]
    public decimal BasePrice { get; set; }

    [Display(Name = "Состояние")]
    public DishStatus Status { get; set; } = DishStatus.New;

    [Display(Name = "Добавлено в справочник")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<SeasonalMenuItem> SeasonalMenuItems { get; set; } = new();
    public List<OrderItem> OrderItems { get; set; } = new();

    /// <summary>Блюдо доступно для заказа в сезонном меню или в постоянном меню (состояние «Доступно»).</summary>
    public bool IsOrderable => Status is DishStatus.InMenu or DishStatus.Available;
}
