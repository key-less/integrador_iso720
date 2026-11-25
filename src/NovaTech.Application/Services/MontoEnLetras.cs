using System.Globalization;
using System.Text;

namespace NovaTech.Application.Services;

/// <summary>
/// Escribe un monto en letras, como lo exigen los recibos de ingreso y los cheques en República Dominicana
/// ("MIL CIENTO OCHENTA PESOS DOMINICANOS CON 50/100"). Evita que un recibo se altere agregando cifras.
/// </summary>
public static class MontoEnLetras
{
    private static readonly string[] Unidades =
    [
        "", "UNO", "DOS", "TRES", "CUATRO", "CINCO", "SEIS", "SIETE", "OCHO", "NUEVE", "DIEZ",
        "ONCE", "DOCE", "TRECE", "CATORCE", "QUINCE", "DIECISÉIS", "DIECISIETE", "DIECIOCHO", "DIECINUEVE", "VEINTE",
        "VEINTIUNO", "VEINTIDÓS", "VEINTITRÉS", "VEINTICUATRO", "VEINTICINCO", "VEINTISÉIS", "VEINTISIETE", "VEINTIOCHO", "VEINTINUEVE"
    ];

    private static readonly string[] Decenas = ["", "", "", "TREINTA", "CUARENTA", "CINCUENTA", "SESENTA", "SETENTA", "OCHENTA", "NOVENTA"];

    private static readonly string[] Centenas =
        ["", "CIENTO", "DOSCIENTOS", "TRESCIENTOS", "CUATROCIENTOS", "QUINIENTOS", "SEISCIENTOS", "SETECIENTOS", "OCHOCIENTOS", "NOVECIENTOS"];

    public static string Convertir(decimal monto)
    {
        var redondeado = decimal.Round(Math.Abs(monto), 2, MidpointRounding.AwayFromZero);
        var entero = (long)decimal.Truncate(redondeado);
        var centavos = (int)((redondeado - entero) * 100m);

        var letras = entero == 0 ? "CERO" : Numero(entero);
        // "UN PESO", "VEINTIÚN PESOS": el numeral apocopa delante de un sustantivo masculino.
        if (letras.EndsWith("UNO", StringComparison.Ordinal)) letras = letras[..^1];
        if (letras.EndsWith("VEINTIUN", StringComparison.Ordinal)) letras = letras[..^8] + "VEINTIÚN";

        var moneda = entero == 1 ? "PESO DOMINICANO" : "PESOS DOMINICANOS";
        // "UN MILLÓN DE PESOS": tras millón/millones exactos se usa "DE".
        var de = entero >= 1_000_000 && entero % 1_000_000 == 0 ? "DE " : string.Empty;
        return $"{(monto < 0 ? "MENOS " : string.Empty)}{letras} {de}{moneda} CON {centavos.ToString("00", CultureInfo.InvariantCulture)}/100";
    }

    private static string Numero(long n)
    {
        if (n == 0) return string.Empty;

        var texto = new StringBuilder();
        var milesDeMillones = n / 1_000_000_000;
        var millones = n / 1_000_000 % 1000;
        var miles = n / 1000 % 1000;
        var resto = n % 1000;

        if (milesDeMillones > 0)
        {
            texto.Append(milesDeMillones == 1 ? "MIL" : Apocopar(Centena((int)milesDeMillones)) + " MIL");
            texto.Append(millones == 0 ? " MILLONES" : string.Empty);
        }

        if (millones > 0)
        {
            Separar(texto);
            texto.Append(millones == 1 && milesDeMillones == 0 ? "UN MILLÓN" : Apocopar(Centena((int)millones)) + " MILLONES");
        }

        if (miles > 0)
        {
            Separar(texto);
            texto.Append(miles == 1 ? "MIL" : Apocopar(Centena((int)miles)) + " MIL");
        }

        if (resto > 0)
        {
            Separar(texto);
            texto.Append(Centena((int)resto));
        }

        return texto.ToString();
    }

    private static void Separar(StringBuilder texto)
    {
        if (texto.Length > 0) texto.Append(' ');
    }

    /// <summary>"VEINTIUNO MIL" no existe: delante de "MIL" o "MILLONES" se dice "VEINTIÚN", "UN".</summary>
    private static string Apocopar(string grupo) =>
        grupo.EndsWith("VEINTIUNO", StringComparison.Ordinal) ? grupo[..^9] + "VEINTIÚN"
        : grupo.EndsWith("UNO", StringComparison.Ordinal) ? grupo[..^1]
        : grupo;

    private static string Centena(int n)
    {
        if (n == 100) return "CIEN";

        var centena = Centenas[n / 100];
        var decena = n % 100;
        var parteDecena = decena switch
        {
            0 => string.Empty,
            < 30 => Unidades[decena],
            _ => Decenas[decena / 10] + (decena % 10 == 0 ? string.Empty : " Y " + Unidades[decena % 10])
        };

        return string.Join(' ', new[] { centena, parteDecena }.Where(p => p.Length > 0));
    }
}
