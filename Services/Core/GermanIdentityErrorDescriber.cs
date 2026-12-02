using Microsoft.AspNetCore.Identity;

namespace ClubGear.Services.Core;

/// <summary>
/// German texts for the Identity errors a member can run into (password rules, taken address,
/// invalid reset link). Identity's defaults are English and would show up unchanged on the forms.
/// </summary>
public sealed class GermanIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Es ist ein unbekannter Fehler aufgetreten.");

    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Das aktuelle Passwort ist falsch.");

    public override IdentityError PasswordTooShort(int length) => Error(nameof(PasswordTooShort), $"Das Passwort muss mindestens {length} Zeichen lang sein.");

    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "Das Passwort muss mindestens eine Ziffer enthalten.");

    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "Das Passwort muss mindestens einen Kleinbuchstaben enthalten.");

    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "Das Passwort muss mindestens einen Großbuchstaben enthalten.");

    public override IdentityError PasswordRequiresNonAlphanumeric() => Error(nameof(PasswordRequiresNonAlphanumeric), "Das Passwort muss mindestens ein Sonderzeichen enthalten.");

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) => Error(nameof(PasswordRequiresUniqueChars), $"Das Passwort muss mindestens {uniqueChars} verschiedene Zeichen enthalten.");

    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Der Link ist ungültig oder abgelaufen.");

    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), "Diese E-Mail-Adresse ist bereits registriert.");

    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), "Diese E-Mail-Adresse ist bereits registriert.");

    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), "Die E-Mail-Adresse ist ungültig.");

    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), "Die E-Mail-Adresse ist ungültig.");

    public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), "Für dieses Konto ist schon ein Passwort gesetzt.");

    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };
}
