using Microsoft.AspNetCore.Identity;

namespace Cafe.Models;

/// <summary>
/// Пользователь ИС «Кафе» (по записке: идентификатор, логин, хэш пароля,
/// полное имя, роль). Логин/хэш пароля наследуются от IdentityUser.
/// </summary>
public class ApplicationUser : IdentityUser
{
    /// <summary>Полное имя пользователя.</summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>Номер кассы — атрибут кассира (у администратора не заполняется).</summary>
    public string? CashRegisterNumber { get; set; }
}
