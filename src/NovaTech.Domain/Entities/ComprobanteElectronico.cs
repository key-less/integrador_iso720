using NovaTech.Domain.Enums;

namespace NovaTech.Domain.Entities;

/// <summary>
/// Un e-CF emitido: el XML firmado y su estado ante la DGII. Pertenece a una factura o a una nota de crédito.
/// Una factura puede tener más de uno si el primero fue rechazado y se reemitió; el vigente es el más reciente.
/// </summary>
public class ComprobanteElectronico : BaseEntity
{
    public const int LongitudENcf = 13;
    public const int LongitudCodigoSeguridad = 6;

    public int? FacturaId { get; set; }
    public int? NotaCreditoId { get; set; }
    public TipoEcf TipoEcf { get; set; }
    public required string ENcf { get; set; }
    public DateTime FechaVencimientoSecuencia { get; set; }
    public required string XmlFirmado { get; set; }
    public required string CodigoSeguridad { get; set; }
    public DateTime FechaFirma { get; set; }
    /// <summary>Factura de consumo bajo el umbral: a la DGII solo se le envía el resumen (RFCE).</summary>
    public bool EsResumen { get; set; }
    public EstadoDgii EstadoDgii { get; set; } = EstadoDgii.PendienteEnvio;
    public string? TrackId { get; set; }
    public string? MensajeDgii { get; set; }
    public DateTime? FechaRespuesta { get; set; }

    public Factura? Factura { get; set; }
    public NotaCredito? NotaCredito { get; set; }
}
