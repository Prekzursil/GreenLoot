using Microsoft.AspNetCore.Identity;

namespace GreenLoot.Infrastructure.Identity;

// Mesajele de eroare Identity în română (ajung în formularul de înregistrare)
// Codurile rămân cele standard, pentru ca ConturiService să poată deosebi erorile de parolă de cele de email
public class EroriIdentityRo : IdentityErrorDescriber
{
    public override IdentityError DefaultError() =>
        new() { Code = nameof(DefaultError), Description = "A apărut o eroare. Încearcă din nou." };

    public override IdentityError DuplicateEmail(string email) =>
        new() { Code = nameof(DuplicateEmail), Description = "Există deja un cont cu acest e-mail." };

    public override IdentityError DuplicateUserName(string userName) =>
        new() { Code = nameof(DuplicateUserName), Description = "Există deja un cont cu acest e-mail." };

    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "E-mailul nu este valid." };

    public override IdentityError InvalidUserName(string? userName) =>
        new() { Code = nameof(InvalidUserName), Description = "E-mailul conține caractere nepermise." };

    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Parola trebuie să aibă cel puțin {length} caractere." };

    public override IdentityError PasswordRequiresDigit() =>
        new() { Code = nameof(PasswordRequiresDigit), Description = "Parola trebuie să conțină cel puțin o cifră." };

    public override IdentityError PasswordRequiresLower() =>
        new() { Code = nameof(PasswordRequiresLower), Description = "Parola trebuie să conțină cel puțin o literă mică." };

    public override IdentityError PasswordRequiresUpper() =>
        new() { Code = nameof(PasswordRequiresUpper), Description = "Parola trebuie să conțină cel puțin o literă mare." };

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        new() { Code = nameof(PasswordRequiresNonAlphanumeric), Description = "Parola trebuie să conțină cel puțin un caracter special (ex. !, ?, #)." };

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        new() { Code = nameof(PasswordRequiresUniqueChars), Description = $"Parola trebuie să conțină cel puțin {uniqueChars} caractere diferite." };

    public override IdentityError PasswordMismatch() =>
        new() { Code = nameof(PasswordMismatch), Description = "Parola curentă nu este corectă." };

    public override IdentityError ConcurrencyFailure() =>
        new() { Code = nameof(ConcurrencyFailure), Description = "Datele contului au fost modificate între timp. Reîncarcă pagina." };
}
