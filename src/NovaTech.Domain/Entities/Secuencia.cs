namespace NovaTech.Domain.Entities;

/// <summary>
/// Contador consecutivo. Las claves fiscales (E31, E32, E34) representan el rango de e-NCF autorizado por la DGII,
/// con tope y vencimiento; las internas (P, V, F, NC, REC) numeran documentos del sistema y no tienen límite.
/// </summary>
public class Secuencia
{
    public const string Prefactura = "P";
    public const string Venta = "V";
    public const string Factura = "F";
    public const string NotaCredito = "NC";
    /// <summary>Recibos de ingreso (cobros). Formato <c>REC-00000001</c>, sin año: la numeración no se reinicia.</summary>
    public const string Recibo = "REC";

    public int Id { get; set; }
    public required string Clave { get; set; }
    public long Siguiente { get; set; } = 1;
    public long? Hasta { get; set; }
    public DateTime? FechaVencimiento { get; set; }
}
