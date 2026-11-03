namespace NovaTech.Application.Validation;

/// <summary>Política de bloqueo de cuenta ante intentos de inicio de sesión fallidos (defensa contra fuerza bruta).</summary>
public static class PoliticaBloqueo
{
    public const int MaximoIntentos = 5;

    public static readonly TimeSpan Duracion = TimeSpan.FromMinutes(15);
}
