using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
using NovaTech.Application.Options;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.Services;

/// <summary>
/// Aritmética de una venta y armado de sus documentos. La comparten la prefactura (que calcula al guardar y al
/// previsualizar) y la emisión (que recalcula con los precios vigentes), para que no puedan dar cifras distintas.
/// </summary>
internal static class CalculoVenta
{
    public static decimal Redondear(decimal valor) => decimal.Round(valor, 2, MidpointRounding.AwayFromZero);

    /// <summary>Aplica precio de catálogo y descuento a una línea. Devuelve verdadero si el importe cambió.</summary>
    public static bool AplicarPrecio(DetalleVenta linea, decimal precioCatalogo)
    {
        var anterior = linea.SubTotalLinea;
        var bruto = Redondear(linea.Cantidad * precioCatalogo);

        linea.PrecioUnitario = precioCatalogo;
        linea.Descuento = Redondear(bruto * linea.DescuentoPorcentaje / 100m);
        linea.SubTotalLinea = bruto - linea.Descuento;

        return linea.SubTotalLinea != anterior;
    }

    public static void AplicarTotales(Venta venta, IEnumerable<DetalleVenta> lineas, decimal tasaItbis)
    {
        var detalle = lineas.ToList();
        venta.SubTotal = detalle.Sum(d => d.SubTotalLinea);
        venta.DescuentoTotal = detalle.Sum(d => d.Descuento);
        venta.ImpuestoTotal = Redondear(venta.SubTotal * tasaItbis);
        venta.TotalGeneral = venta.SubTotal + venta.ImpuestoTotal;
    }

    public static TipoEcf TipoPara(TipoDocumento documentoCliente) =>
        documentoCliente == TipoDocumento.RNC ? TipoEcf.CreditoFiscal : TipoEcf.Consumo;

    public static string Condicion(MetodoPago metodo, int diasCredito) =>
        metodo == MetodoPago.Credito ? $"Crédito a {diasCredito} días" : $"Contado · {metodo.Texto()}";

    public static DatosEmisor Emisor(EmisorOptions e) => new(e.Rnc, e.RazonSocial, e.NombreComercial, e.Direccion);

    public static string NombreFiscal(Cliente c) => string.IsNullOrWhiteSpace(c.RazonSocial) ? c.NombreCompleto : c.RazonSocial;

    /// <summary>Líneas de la representación impresa. El ITBIS de cada línea es informativo; el total se calcula sobre el subtotal.</summary>
    public static List<LineaDocumentoDto> LineasDocumento(IEnumerable<DetalleVenta> detalles, decimal tasaItbis) =>
        detalles.OrderBy(d => d.Id)
            .Select(d => new LineaDocumentoDto(d.Producto.CodigoSKU, d.Producto.Nombre, d.Cantidad, d.PrecioUnitario, d.Descuento,
                Redondear(d.SubTotalLinea * tasaItbis), d.SubTotalLinea))
            .ToList();
}
