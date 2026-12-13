using Microsoft.AspNetCore.Identity;

namespace QueuEase.Services.Identity;

// Identity's messages are in English; these are the ones our users can see.
public class BulgarianIdentityErrors : IdentityErrorDescriber
{
    public override IdentityError DuplicateUserName(string userName) =>
        Error(nameof(DuplicateUserName), "Вече има акаунт с този имейл.");

    public override IdentityError DuplicateEmail(string email) =>
        Error(nameof(DuplicateEmail), "Вече има акаунт с този имейл.");

    public override IdentityError InvalidUserName(string? userName) =>
        Error(nameof(InvalidUserName), "Имейлът може да съдържа само латински букви, цифри и символите - . _ @ +");

    public override IdentityError InvalidEmail(string? email) =>
        Error(nameof(InvalidEmail), "Невалиден имейл.");

    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"Паролата трябва да е поне {length} символа.");

    public override IdentityError PasswordRequiresDigit() =>
        Error(nameof(PasswordRequiresDigit), "Паролата трябва да съдържа цифра.");

    public override IdentityError PasswordRequiresLower() =>
        Error(nameof(PasswordRequiresLower), "Паролата трябва да съдържа малка латинска буква.");

    public override IdentityError PasswordRequiresUpper() =>
        Error(nameof(PasswordRequiresUpper), "Паролата трябва да съдържа главна латинска буква.");

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Error(nameof(PasswordRequiresNonAlphanumeric), "Паролата трябва да съдържа символ, например ! или #.");

    public override IdentityError PasswordMismatch() =>
        Error(nameof(PasswordMismatch), "Текущата парола не е вярна.");

    private static IdentityError Error(string code, string text) => new() { Code = code, Description = text };
}
