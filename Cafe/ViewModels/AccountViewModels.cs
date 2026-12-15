using System.ComponentModel.DataAnnotations;

namespace Cafe.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Укажите e-mail")]
    [EmailAddress(ErrorMessage = "Некорректный e-mail")]
    [Display(Name = "Логин")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите пароль")]
    [DataType(DataType.Password)]
    [Display(Name = "Пароль")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Запомнить меня")]
    public bool RememberMe { get; set; }
}

/// <summary>
/// Форма регистрации нового пользователя (кассира) в системе.
/// </summary>
public class RegisterViewModel
{
    [Required(ErrorMessage = "Укажите полное имя")]
    [StringLength(100, ErrorMessage = "Полное имя — до 100 символов")]
    [Display(Name = "Полное имя")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите e-mail")]
    [EmailAddress(ErrorMessage = "Некорректный e-mail")]
    [Display(Name = "Логин")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Укажите пароль")]
    [StringLength(100, ErrorMessage = "Пароль — от 6 до 100 символов", MinimumLength = 6)]
    [DataType(DataType.Password)]
    [Display(Name = "Пароль")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Повторите пароль")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Пароли не совпадают")]
    [Display(Name = "Повторите пароль")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Display(Name = "Роль сотрудника")]
    public string Role { get; set; } = "Cashier";

    [Display(Name = "Код первого администратора из консоли")]
    public string? SetupCode { get; set; }
}
