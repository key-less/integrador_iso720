using System.ComponentModel.DataAnnotations;
using NovaTech.Application.Options;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.DTOs;

public record LineaDocumentoDto(string CodigoSKU, string Descripcion, int Cantidad, decimal PrecioUnitario, decimal Descuento, decimal Itbis, decimal Importe);

/// <summary>
/// Contenido de la representación impresa de un documento: prefactura, factura electrónica o nota de crédito.
/// La pantalla (Razor) y el PDF (QuestPDF) se dibujan a partir de este mismo objeto, así no pueden diferir.
/// </summary>
public record DocumentoFiscalDto
{
    public required string Titulo { get; init; }
    public bool EsPrefactura { get; init; }
    public required string NumeroInterno { get; init; }
    public string? ENcf { get; init; }
    public DateTime? VencimientoSecuencia { get; init; }
    /// <summary>Fecha y hora local dominicana.</summary>
    public DateTime FechaEmision { get; init; }
    public required EmisorOptions Emisor { get; init; }

    public required string Cliente { get; init; }
    public required string DocumentoCliente { get; init; }
    public string? DireccionCliente { get; init; }
    public required string Condicion { get; init; }
    public DateTime? FechaVencimientoPago { get; init; }
    public required string Vendedor { get; init; }

    public required IReadOnlyList<LineaDocumentoDto> Lineas { get; init; }
    public decimal SubTotal { get; init; }
    public decimal DescuentoTotal { get; init; }
    public decimal TasaItbis { get; init; }
    public decimal Itbis { get; init; }
    public decimal Total { get; init; }

    public string? CodigoSeguridad { get; init; }
    public DateTime? FechaFirma { get; init; }
    public EstadoDgii? EstadoDgii { get; init; }
    public string? UrlConsulta { get; init; }
    public byte[]? QrPng { get; init; }

    /// <summary>Solo en notas de crédito: comprobante que se modifica y por qué.</summary>
    public string? ENcfModificado { get; init; }
    public string? Motivo { get; init; }

    /// <summary>Factura anterior a la facturación electrónica (comprobante serie B).</summary>
    public bool EsHistorico { get; init; }
}

/// <param name="EsPropia">La vendió quien la consulta: puede editarla o borrarla, pero no autorizarla.</param>
public record PrefacturaVistaPreviaDto(int Id, DocumentoFiscalDto Documento, IReadOnlyList<string> Avisos, TipoEcf TipoQueSeEmitira, bool EsPropia);

public record PagoDto(DateTime Fecha, decimal Monto, MetodoPago MetodoPago, string? Referencia, string? Usuario, int Id = 0, string? NumeroRecibo = null);

public record ComprobanteDto(int Id, TipoEcf Tipo, string ENcf, EstadoDgii Estado, string? TrackId, string? Mensaje, DateTime FechaFirma, bool EsResumen);

public record NotaCreditoResumenDto(int Id, string NumeroNota, string? NCF, DateTime Fecha, decimal Monto, bool EsTotal, string Motivo);

public record NotaCreditoListItemDto(int Id, string NumeroNota, string? NCF, DateTime Fecha, int FacturaId, string NumeroFactura, string? NcfFactura, string Cliente, decimal Monto, bool EsTotal, EstadoDgii? EstadoDgii);

public record NotaCreditoDetalleDto(int Id, int FacturaId, string NumeroFactura, decimal SaldoAFavor, bool EsTotal, ComprobanteDto? Comprobante, DocumentoFiscalDto Documento);

/// <summary>Línea de factura que todavía admite devolución.</summary>
public record LineaAcreditableDto(int DetalleVentaId, string CodigoSKU, string Producto, int CantidadFacturada, int CantidadAcreditada, decimal ImporteUnitario)
{
    public int CantidadDisponible => CantidadFacturada - CantidadAcreditada;
}

public record FormularioNotaCreditoDto(int FacturaId, string NumeroFactura, string? NCF, string Cliente, decimal MontoFactura, decimal MontoAcreditado, IReadOnlyList<LineaAcreditableDto> Lineas);

public class LineaNotaCreditoViewModel
{
    public int DetalleVentaId { get; set; }

    [Range(0, 9999, ErrorMessage = "La cantidad a devolver debe estar entre 0 y 9999")]
    public int Cantidad { get; set; }
}

public class NotaCreditoViewModel
{
    public int FacturaId { get; set; }

    [Display(Name = "Motivo")]
    [Required(ErrorMessage = "El motivo de la nota de crédito es obligatorio")]
    [StringLength(200, ErrorMessage = "El motivo no puede exceder los 200 caracteres")]
    public string Motivo { get; set; } = string.Empty;

    /// <summary>Verdadero: revierte todo lo que quede de la factura. Falso: solo las cantidades indicadas en <see cref="Lineas"/>.</summary>
    [Display(Name = "Anular la factura completa")]
    public bool EsTotal { get; set; } = true;

    public List<LineaNotaCreditoViewModel> Lineas { get; set; } = [];
}

public record ResultadoNota(bool Exito, string Mensaje, int? NotaId = null, string? NumeroNota = null, decimal SaldoAFavor = 0m);

public record ResultadoEnvio(bool Exito, string Mensaje, EstadoDgii? Estado = null);
