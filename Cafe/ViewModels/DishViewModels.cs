using System.ComponentModel.DataAnnotations;
using Cafe.Models;

namespace Cafe.ViewModels;

public class DishFormViewModel
{
    public int DishId { get; set; }

    [Required(ErrorMessage = "Укажите наименование")]
    [Display(Name = "Наименование")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите категорию")]
    [Display(Name = "Категория")]
    public string Category { get; set; } = "Кухня";

    [Required(ErrorMessage = "Укажите базовую цену")]
    [Range(0.01, 1000000, ErrorMessage = "Цена должна быть больше нуля")]
    [Display(Name = "Базовая цена, ₽")]
    public decimal BasePrice { get; set; }

    /// <summary>
    /// Состояние блюда выбирается администратором вручную при создании
    /// и изменении карточки (по замечанию рецензента); по умолчанию — «Новое».
    /// </summary>
    [Display(Name = "Состояние")]
    public DishStatus Status { get; set; } = DishStatus.New;

    public static readonly string[] Categories =
    {
        "Супы", "Кухня", "Салаты", "Десерты", "Напитки", "Выпечка",
    };
}
