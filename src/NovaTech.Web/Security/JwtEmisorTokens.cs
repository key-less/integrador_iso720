using System.Globalization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using NovaTech.Application.DTOs;

namespace NovaTech.Web.Security;

public sealed record TokenEmitido(string AccessToken, int ExpiraEnSegundos, DateTime ExpiraUtc);

/// <summary>
/// Emite los tokens de acceso de la API (JWT firmado con HS256). Solo lleva lo necesario para identificar a la
/// persona: el rol del token es informativo, porque en cada solicitud se reemplaza por el rol vigente en la base
/// de datos (ver <see cref="JwtEventosValidacion"/>). <c>jti</c> identifica cada token en los registros.
/// </summary>
public sealed class JwtEmisorTokens
{
    private readonly JwtOpciones _opciones;
    private readonly JsonWebTokenHandler _manejador = new();

    public JwtEmisorTokens(IOptions<JwtOpciones> opciones)
    {
        _opciones = opciones.Value;
    }

    /// <param name="usuario">Usuario ya autenticado.</param>
    /// <param name="ahoraUtc">Solo para pruebas: permite fabricar un token ya vencido.</param>
    public TokenEmitido Emitir(UsuarioAutenticadoDto usuario, DateTime? ahoraUtc = null)
    {
        var ahora = ahoraUtc ?? DateTime.UtcNow;
        var expira = ahora.AddMinutes(_opciones.MinutosVigencia);

        var token = _manejador.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _opciones.Emisor,
            Audience = _opciones.Audiencia,
            IssuedAt = ahora,
            NotBefore = ahora,
            Expires = expira,
            SigningCredentials = new SigningCredentials(_opciones.ClaveFirma(), SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                [JwtRegisteredClaimNames.Sub] = usuario.Id.ToString(CultureInfo.InvariantCulture),
                [JwtRegisteredClaimNames.Name] = usuario.NombreCompleto,
                [JwtRegisteredClaimNames.Email] = usuario.Email,
                [ClaimsJwt.Rol] = usuario.Rol,
                [JwtRegisteredClaimNames.Jti] = Guid.NewGuid().ToString("N")
            }
        });

        return new TokenEmitido(token, _opciones.MinutosVigencia * 60, expira);
    }
}

/// <summary>Nombres cortos de los claims dentro del JWT (sin el mapeo a las URI largas de WS-Federation).</summary>
public static class ClaimsJwt
{
    public const string Id = JwtRegisteredClaimNames.Sub;
    public const string Nombre = JwtRegisteredClaimNames.Name;
    public const string Rol = "role";
}
