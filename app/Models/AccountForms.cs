using System.ComponentModel.DataAnnotations;
using System.Text;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace Amichiamoci.App.Models;

public class EmailForm
{
    [Display(Name = "Indirizzo email")]
    [Required(ErrorMessage = "Inserisci un indirizzo email.")]
    [EmailAddress(ErrorMessage = "Inserisci un indirizzo email valido.")]
    [StringLength(128, ErrorMessage = "L’indirizzo email è troppo lungo.")]
    public string? Email { get; set; }
}

public sealed class LoginForm : EmailForm
{
    [DataType(DataType.Password)]
    [Required(ErrorMessage = "Inserisci la password.")]
    public string? Password { get; set; }

    public string? ReturnUrl { get; set; }
    public string? Captcha { get; set; }
}

public sealed class RegisterForm : EmailForm
{
    [Required(ErrorMessage = "Inserisci la password.")]
    [NewPassword]
    public string? Password { get; set; }
}

public sealed class ResetPasswordForm
{
    [Required(ErrorMessage = "Collegamento non valido.")]
    public string? Token { get; set; }

    [Display(Name = "Nuova password")]
    [Required(ErrorMessage = "Inserisci la nuova password.")]
    [NewPassword]
    public string? Password { get; set; }
}

public sealed class ChangePasswordForm
{
    [Display(Name = "Password attuale")]
    [DataType(DataType.Password)]
    [Required(ErrorMessage = "Inserisci la password attuale.")]
    public string? OldPassword { get; set; }

    [Display(Name = "Nuova password")]
    [Required(ErrorMessage = "Inserisci la nuova password.")]
    [NewPassword]
    public string? Password { get; set; }
}

/// <summary>Applies the Staff API rule for new passwords, whose limits count bytes rather than characters.</summary>
public sealed class NewPasswordAttribute : DataTypeAttribute, IClientModelValidator
{
    private const int Minimum = 8;
    private const int Maximum = 72;

    public NewPasswordAttribute() : base(DataType.Password) =>
        ErrorMessage = "Scegli una password da 8 a 72 caratteri.";

    public override bool IsValid(object? value) =>
        value is null
        || value is string password
        && Encoding.UTF8.GetByteCount(password) is >= Minimum and <= Maximum
        && !password.Contains('\0');

    /// <summary>The browser checks the number of characters, which is enough for ordinary passwords.</summary>
    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes.TryAdd("data-val", "true");
        context.Attributes.TryAdd("data-val-length", ErrorMessage!);
        context.Attributes.TryAdd("data-val-length-min", $"{Minimum}");
        context.Attributes.TryAdd("data-val-length-max", $"{Maximum}");
    }
}
