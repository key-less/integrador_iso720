using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Cryptography.KeyDerivation;
using NovaTech.Application.Interfaces;

namespace NovaTech.Application.Services;

public class PasswordHasher : IPasswordHasher
{
    private const string Version = "v1";
    private const char Separador = ':';
    private const int Iteraciones = 600_000;
    private const int IteracionesMaximas = 5_000_000;
    private const int LongitudSalt = 16;
    private const int LongitudHash = 32;
    private const KeyDerivationPrf Prf = KeyDerivationPrf.HMACSHA256;

    private static readonly string Senuelo = Formatear(
        RandomNumberGenerator.GetBytes(LongitudSalt),
        RandomNumberGenerator.GetBytes(LongitudHash));

    public string HashSenuelo => Senuelo;

    public string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(LongitudSalt);
        return Formatear(salt, KeyDerivation.Pbkdf2(password, salt, Prf, Iteraciones, LongitudHash));
    }

    private static string Formatear(byte[] salt, byte[] hash) =>
        string.Join(Separador,
            Version,
            Iteraciones.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(hash));

    public bool VerifyPassword(string hashedPassword, string providedPassword)
    {
        if (string.IsNullOrEmpty(hashedPassword)) return false;

        var partes = hashedPassword.Split(Separador);
        if (partes.Length != 4 || partes[0] != Version) return false;

        if (!int.TryParse(partes[1], NumberStyles.None, CultureInfo.InvariantCulture, out var iteraciones)
            || iteraciones is <= 0 or > IteracionesMaximas)
        {
            return false;
        }

        if (!TryDecodificar(partes[2], LongitudSalt, out var salt) || !TryDecodificar(partes[3], LongitudHash, out var hashEsperado))
        {
            return false;
        }

        var hashCalculado = KeyDerivation.Pbkdf2(providedPassword, salt, Prf, iteraciones, LongitudHash);
        return CryptographicOperations.FixedTimeEquals(hashEsperado, hashCalculado);
    }

    private static bool TryDecodificar(string base64, int longitudEsperada, out byte[] bytes)
    {
        bytes = new byte[longitudEsperada];
        return Convert.TryFromBase64String(base64, bytes, out var escritos) && escritos == longitudEsperada;
    }
}
