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

    public static DatosComprador Comprador(Cliente c) =>
        new(c.NumeroDocumento, NombreFiscal(c), c.Direccion, EsExtranjero: c.TipoDocumento == TipoDocumento.Pasaporte);

    public static string NombreFiscal(Cliente c) => string.IsNullOrWhiteSpace(c.RazonSocial) ? c.NombreCompleto : c.RazonSocial;

    /// <summary>
    /// Líneas de la representación impresa. El ITBIS legal se calcula una sola vez sobre el total gravado
    /// (así lo pide el e-CF: <c>MontoGravadoI1 × ITBIS1</c>); el de cada línea es informativo y se reparte con
    /// <see cref="RepartirItbis"/> para que la columna sume exactamente el total impreso.
    /// </summary>
    public static List<LineaDocumentoDto> LineasDocumento(IEnumerable<DetalleVenta> detalles, decimal tasaItbis, decimal itbisTotal)
    {
        var ordenadas = detalles.OrderBy(d => d.Id).ToList();
        var itbis = RepartirItbis(ordenadas.Select(d => d.SubTotalLinea).ToList(), tasaItbis, itbisTotal);
        return ordenadas
            .Select((d, i) => new LineaDocumentoDto(d.Producto.CodigoSKU, d.Producto.Nombre, d.Cantidad, d.PrecioUnitario, d.Descuento, itbis[i], d.SubTotalLinea))
            .ToList();
    }

    /// <summary>
    /// Reparte un ITBIS total entre líneas. Cada línea recibe su ITBIS redondeado y la diferencia de centavos
    /// que deja el redondeo por línea (por ejemplo 1.845 + 1.845 = 3.70 frente a 3.69 sobre el total) se ajusta en
    /// la línea de mayor importe, que es donde un centavo pesa menos. Defecto encontrado en la auditoría de la
    /// Parte 3: antes las líneas podían sumar un centavo más o menos que el total impreso.
    /// </summary>
    public static decimal[] RepartirItbis(IReadOnlyList<decimal> importes, decimal tasaItbis, decimal itbisTotal)
    {
        var itbis = importes.Select(i => Redondear(i * tasaItbis)).ToArray();
        if (itbis.Length == 0) return itbis;

        var diferencia = itbisTotal - itbis.Sum();
        if (diferencia != 0)
        {
            var mayor = Enumerable.Range(0, importes.Count).MaxBy(i => importes[i]);
            itbis[mayor] = Math.Max(0m, itbis[mayor] + diferencia);
        }

        return itbis;
    }
}
