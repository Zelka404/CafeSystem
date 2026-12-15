using System.ComponentModel.DataAnnotations;

namespace Cafe.ViewModels;

public class MenuFormViewModel
{
    [Required(ErrorMessage = "Укажите название сезона")]
    [Display(Name = "Название сезона")]
    public string SeasonName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите дату начала")]
    [Display(Name = "Дата начала")]
    public DateTime StartDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Укажите дату окончания")]
    [Display(Name = "Дата окончания")]
    public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(3);
}

public class MenuItemFormViewModel
{
    [Required(ErrorMessage = "Выберите блюдо")]
    [Display(Name = "Блюдо")]
    public int DishId { get; set; }

    [Required(ErrorMessage = "Укажите цену на сезон")]
    [Range(0.01, 1000000, ErrorMessage = "Цена должна быть больше нуля")]
    [Display(Name = "Цена на сезон, ₽")]
    public decimal Price { get; set; }
}
