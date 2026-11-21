using System.Globalization;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.Ecf;

public sealed record DatosEmisor(string Rnc, string RazonSocial, string NombreComercial, string Direccion);

/// <summary>
/// Comprador del e-CF. <paramref name="EsExtranjero"/>: el documento es un pasaporte, que el formato e-CF informa en
/// <c>IdentificadorExtranjero</c>; <c>RNCComprador</c> solo admite un RNC o una cédula dominicana.
/// </summary>
public sealed record DatosComprador(string Documento, string Nombre, string? Direccion, bool EsExtranjero = false);

/// <summary>Una línea del comprobante. <paramref name="Monto"/> es el importe neto de descuento y sin ITBIS.</summary>
public sealed record LineaEcf(int Numero, string Descripcion, int Cantidad, decimal PrecioUnitario, decimal DescuentoMonto, decimal Monto);

/// <summary>Comprobante que una nota de crédito modifica. Código 1 = anula el comprobante completo; 3 = corrige montos.</summary>
public sealed record ReferenciaEcf(string NcfModificado, DateOnly FechaNcfModificado, int CodigoModificacion, string Razon)
{
    public const int AnulaTotal = 1;
    public const int CorrigeMontos = 3;
}

/// <summary>
/// Todo lo que lleva un e-CF, ya calculado. Es un modelo plano a propósito: el generador de XML no consulta
/// la base de datos ni decide reglas de negocio, solo da forma.
/// </summary>
public sealed record DatosEcf(
    TipoEcf Tipo,
    string ENcf,
    DateOnly VencimientoSecuencia,
    DatosEmisor Emisor,
    DatosComprador Comprador,
    DateOnly FechaEmision,
    bool EsCredito,
    DateOnly? FechaLimitePago,
    IReadOnlyList<LineaEcf> Lineas,
    decimal MontoGravado,
    decimal TasaItbis,
    decimal TotalItbis,
    decimal MontoTotal,
    ReferenciaEcf? Referencia = null);

/// <summary>Formatos de texto que exige la DGII dentro del XML y del código QR.</summary>
public static class FormatoEcf
{
    public const string Fecha = "dd-MM-yyyy";
    public const string FechaHora = "dd-MM-yyyy HH:mm:ss";

    public static string Monto(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Texto(DateOnly fecha) => fecha.ToString(Fecha, CultureInfo.InvariantCulture);

    public static string Texto(DateTime fechaHora) => fechaHora.ToString(FechaHora, CultureInfo.InvariantCulture);

    /// <summary>e-NCF: la letra E, el tipo de comprobante (2 dígitos) y el secuencial (10 dígitos). Siempre 13 caracteres.</summary>
    public static string ENcf(TipoEcf tipo, long secuencial) =>
        $"E{(int)tipo:D2}{secuencial.ToString("D10", CultureInfo.InvariantCulture)}";

    public static string ClaveSecuencia(TipoEcf tipo) => $"E{(int)tipo:D2}";
}
