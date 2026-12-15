using System.ComponentModel.DataAnnotations;

namespace Cafe.Models;

/// <summary>
/// Сезонное меню (раздел 2.4 записки): идентификатор, название сезона,
/// даты начала/окончания действия, статус активности.
/// </summary>
public class SeasonalMenu
{
    public int MenuId { get; set; }

    [Required(ErrorMessage = "Укажите название сезона")]
    [Display(Name = "Название сезона")]
    public string SeasonName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите дату начала действия")]
    [Display(Name = "Дата начала")]
    public DateTime StartDate { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Укажите дату окончания действия")]
    [Display(Name = "Дата окончания")]
    public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(3);

    [Display(Name = "Активно")]
    public bool IsActive { get; set; }

    public List<SeasonalMenuItem> Items { get; set; } = new();
}
