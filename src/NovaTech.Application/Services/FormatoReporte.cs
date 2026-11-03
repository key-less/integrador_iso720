using System.Globalization;
using NovaTech.Application.DTOs;

namespace NovaTech.Application.Services;

/// <summary>Formato de presentación compartido por la pantalla, el PDF y el Excel para que los tres muestren lo mismo.</summary>
public static class FormatoReporte
{
    private static readonly CultureInfo Cultura = CultureInfo.InvariantCulture;

    public const string Moneda = "RD$";

    public static string Formatear(object? valor, TipoColumna tipo) => valor switch
    {
        null => string.Empty,
        DateTime fecha => fecha.ToString("dd/MM/yyyy", Cultura),
        decimal d when tipo == TipoColumna.Porcentaje => d.ToString("P1", Cultura),
        decimal d => d.ToString("N2", Cultura),
        int i => i.ToString("N0", Cultura),
        long l => l.ToString("N0", Cultura),
        _ => valor.ToString() ?? string.Empty
    };

    public static string FechaGeneracion(DateTime utc) =>
        HoraDominicana.DesdeUtc(utc).ToString("dd/MM/yyyy hh:mm tt", Cultura);

    public static bool EsNumerica(TipoColumna tipo) => tipo is TipoColumna.Entero or TipoColumna.Moneda or TipoColumna.Porcentaje;

    /// <summary>Nombre de archivo generado por el servidor (nunca a partir de entrada del usuario).</summary>
    public static string NombreArchivo(string titulo, DateTime utc, string extension)
    {
        var limpio = new string(titulo.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Select(c => char.IsLetterOrDigit(c) ? c : '_')
            .ToArray());
        return $"NovaTech_{limpio}_{HoraDominicana.DesdeUtc(utc):yyyyMMdd_HHmm}.{extension}";
    }
}
