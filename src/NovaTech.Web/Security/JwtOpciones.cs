using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace NovaTech.Web.Security;

/// <summary>
/// Configuración de los tokens JWT de la API REST (sección <c>Jwt</c>). La clave es un secreto: en Development y
/// Testing vive en appsettings.*.json (valores de prueba, sin valor real); en cualquier otro ambiente se entrega
/// por variable de entorno (<c>Jwt__Clave</c>) o user-secrets y la aplicación no arranca sin ella.
/// </summary>
public sealed class JwtOpciones
{
    public const string Seccion = "Jwt";

    /// <summary>HS256 exige al menos 256 bits de clave; con menos, la firma se podría forzar por fuerza bruta.</summary>
    public const int BytesMinimosClave = 32;

    public string Clave { get; set; } = string.Empty;
    public string Emisor { get; set; } = "NovaTech";
    public string Audiencia { get; set; } = "NovaTech.Api";

    /// <summary>Vida corta a propósito: un token robado deja de servir pronto aunque no se revoque.</summary>
    public int MinutosVigencia { get; set; } = 30;

    public SymmetricSecurityKey ClaveFirma() => new(Encoding.UTF8.GetBytes(Clave));

    /// <summary>Falla al arrancar si la clave falta o es débil: es preferible a descubrirlo con el primer login.</summary>
    public static JwtOpciones Cargar(IConfiguration configuracion)
    {
        var opciones = configuracion.GetSection(Seccion).Get<JwtOpciones>() ?? new JwtOpciones();
        if (Encoding.UTF8.GetByteCount(opciones.Clave) < BytesMinimosClave)
        {
            throw new InvalidOperationException(
                $"Falta la clave de firma de la API (Jwt:Clave) o tiene menos de {BytesMinimosClave} bytes. " +
                "Configúrela con la variable de entorno Jwt__Clave o con dotnet user-secrets.");
        }

        if (opciones.MinutosVigencia is < 1 or > 24 * 60)
        {
            throw new InvalidOperationException("Jwt:MinutosVigencia debe estar entre 1 y 1440 minutos.");
        }

        return opciones;
    }
}
