using System.ComponentModel.DataAnnotations;

namespace NovaTech.Application.Validation;

public static class PasswordPolicy
{
    public const int LongitudMinima = 8;
    public const string Mensaje = "La contraseña debe tener al menos 8 caracteres e incluir mayúsculas, minúsculas, números y caracteres especiales";

    public static bool Cumple(string? password) =>
        password is not null
        && password.Length >= LongitudMinima
        && password.Any(char.IsUpper)
        && password.Any(char.IsLower)
        && password.Any(char.IsDigit)
        && password.Any(c => !char.IsLetterOrDigit(c) && !char.IsWhiteSpace(c));
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class PasswordPolicyAttribute : ValidationAttribute
{
    public PasswordPolicyAttribute() : base(PasswordPolicy.Mensaje) { }

    public override bool IsValid(object? value) => value is null || PasswordPolicy.Cumple(value as string);
}
