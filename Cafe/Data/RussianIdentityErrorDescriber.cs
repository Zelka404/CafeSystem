using Microsoft.AspNetCore.Identity;

namespace Cafe.Data;

/// <summary>
/// Русскоязычные сообщения об ошибках ASP.NET Core Identity
/// (по умолчанию Identity выдаёт их на английском: «Username ... is
/// already taken», «Passwords must have at least one uppercase...» и т.п.).
/// </summary>
public class RussianIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DuplicateEmail(string email)
        => new() { Code = nameof(DuplicateEmail), Description = $"E-mail «{email}» уже зарегистрирован" };

    public override IdentityError DuplicateUserName(string userName)
        => new() { Code = nameof(DuplicateUserName), Description = $"Логин «{userName}» уже занят" };

    public override IdentityError InvalidUserName(string? userName)
        => new() { Code = nameof(InvalidUserName), Description = "Логин может содержать только буквы, цифры и знаки -._" };

    public override IdentityError InvalidEmail(string? email)
        => new() { Code = nameof(InvalidEmail), Description = "Некорректный e-mail адрес" };

    public override IdentityError PasswordTooShort(int length)
        => new() { Code = nameof(PasswordTooShort), Description = $"Пароль должен содержать не менее {length} символов" };

    public override IdentityError PasswordRequiresUpper()
        => new() { Code = nameof(PasswordRequiresUpper), Description = "Пароль должен содержать хотя бы одну заглавную букву (A-Z)" };

    public override IdentityError PasswordRequiresLower()
        => new() { Code = nameof(PasswordRequiresLower), Description = "Пароль должен содержать хотя бы одну строчную букву (a-z)" };

    public override IdentityError PasswordRequiresDigit()
        => new() { Code = nameof(PasswordRequiresDigit), Description = "Пароль должен содержать хотя бы одну цифру" };

    public override IdentityError PasswordRequiresNonAlphanumeric()
        => new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = "Пароль должен содержать хотя бы один спецсимвол" };

    public override IdentityError PasswordMismatch()
        => new() { Code = nameof(PasswordMismatch), Description = "Неверный текущий пароль" };

    public override IdentityError UserAlreadyHasPassword()
        => new() { Code = nameof(UserAlreadyHasPassword), Description = "У пользователя уже задан пароль" };

    public override IdentityError DefaultError()
        => new() { Code = nameof(DefaultError), Description = "Произошла неизвестная ошибка" };
}
