namespace NovaTech.Application.Validation;

public static class NormalizadorEmail
{
    public static string Normalizar(string email) => email.Trim().ToLowerInvariant();
}
