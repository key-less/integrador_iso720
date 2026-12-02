using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace NovaTech.Web.Security;

/// <summary>
/// Códigos de un solo uso del login único: la Web (sesión por cookie) emite uno para la SPA y la SPA lo canjea
/// en la API por su JWT. Cada código queda atado a un desafío PKCE (S256), vive <see cref="Vigencia"/> y se
/// borra en el primer intento de canje, acierte o no. Se guarda solo la huella SHA-256 del código.
/// El almacén vive en memoria: alcanza para una sola instancia de la Web.
/// </summary>
public sealed class CodigosAccesoSpa
{
    public static readonly TimeSpan Vigencia = TimeSpan.FromSeconds(60);
    public const int MaximoPendientes = 10_000;

    private const int LargoDesafio = 43;
    private const int LargoMinimoEstado = 16;
    private const int LargoMaximoEstado = 128;

    private readonly ConcurrentDictionary<string, Pendiente> _pendientes = new();
    private readonly TimeProvider _reloj;

    private sealed record Pendiente(int UsuarioId, string Desafio, DateTimeOffset Expira);

    public CodigosAccesoSpa(TimeProvider reloj)
    {
        _reloj = reloj;
    }

    /// <returns>El código, o <c>null</c> si hay demasiados códigos pendientes.</returns>
    public string? Emitir(int usuarioId, string desafio)
    {
        var ahora = _reloj.GetUtcNow();
        foreach (var (huella, pendiente) in _pendientes)
        {
            if (pendiente.Expira <= ahora) _pendientes.TryRemove(huella, out _);
        }

        if (_pendientes.Count >= MaximoPendientes) return null;

        var codigo = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        _pendientes[Huella(codigo)] = new Pendiente(usuarioId, desafio, ahora + Vigencia);
        return codigo;
    }

    /// <returns>El id del usuario si el código existe, no venció y el verificador corresponde al desafío.</returns>
    public int? Canjear(string codigo, string verificador)
    {
        if (!_pendientes.TryRemove(Huella(codigo), out var pendiente)) return null;
        if (pendiente.Expira <= _reloj.GetUtcNow()) return null;

        var calculado = WebEncoders.Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verificador)));
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(calculado), Encoding.ASCII.GetBytes(pendiente.Desafio))
            ? pendiente.UsuarioId
            : null;
    }

    /// <summary>SHA-256 en base64url sin relleno: exactamente 43 caracteres.</summary>
    public static bool EsDesafioValido(string? desafio) => desafio is { Length: LargoDesafio } && EsBase64Url(desafio);

    public static bool EsEstadoValido(string? estado) =>
        estado is { Length: >= LargoMinimoEstado and <= LargoMaximoEstado } && EsBase64Url(estado);

    private static bool EsBase64Url(string valor) => valor.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private static string Huella(string codigo) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(codigo)));
}
