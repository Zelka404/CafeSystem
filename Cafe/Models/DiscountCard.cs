using System.ComponentModel.DataAnnotations;

namespace Cafe.Models;

/// <summary>
/// Скидочная карта постоянного клиента (раздел 2.4):
/// номер карты, процент скидки, имя владельца.
/// </summary>
public class DiscountCard
{
    public int DiscountCardId { get; set; }

    [Required(ErrorMessage = "Укажите номер карты")]
    [Display(Name = "Номер карты")]
    public string Number { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите процент скидки")]
    [Range(1, 100, ErrorMessage = "Процент скидки — от 1 до 100")]
    [Display(Name = "Скидка, %")]
    public decimal DiscountPercent { get; set; }

    [Required(ErrorMessage = "Укажите имя владельца")]
    [Display(Name = "Владелец")]
    public string OwnerName { get; set; } = string.Empty;
}
