using System.Globalization;
using NovaTech.Application.DTOs;
using NovaTech.Application.Ecf;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Enums;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NovaTech.Application.Services;

/// <summary>
/// PDF de la representación impresa. Dibuja el mismo <see cref="DocumentoFiscalDto"/> que la vista Razor
/// (<c>_DocumentoFiscal.cshtml</c>), con la misma distribución: emisor y comprobante arriba, comprador,
/// detalle, y abajo el código QR a la izquierda con los totales a la derecha.
/// </summary>
public class ExportadorFactura : IExportadorFactura
{
    private const string ColorMarca = "#1F2A44";
    private const string ColorSuave = "#F3F4F6";
    private const string ColorLinea = "#D1D5DB";
    private static readonly CultureInfo Cultura = CultureInfo.GetCultureInfo("es-DO");

    static ExportadorFactura()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] ExportarPdf(DocumentoFiscalDto d) =>
        Document.Create(documento => documento.Page(pagina =>
        {
            pagina.Size(PageSizes.Letter);
            pagina.Margin(36);
            pagina.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial"));

            if (d.EsPrefactura)
            {
                pagina.Background().AlignCenter().AlignMiddle().Rotate(-30)
                    .Text("PREFACTURA").FontSize(84).Bold().FontColor("#EEF0F4");
            }

            pagina.Content().Column(col =>
            {
                col.Spacing(10);
                col.Item().Element(c => Encabezado(c, d));
                col.Item().Element(c => Comprador(c, d));
                if (d.ENcfModificado is not null) col.Item().Element(c => Referencia(c, d));
                col.Item().Element(c => Detalle(c, d));
                col.Item().Element(c => Pie(c, d));
            });

            pagina.Footer().AlignCenter().Text(texto =>
            {
                texto.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(Colors.Grey.Darken1));
                texto.Span(d.EsPrefactura
                    ? "Documento sin valor fiscal. No constituye una factura ni un comprobante fiscal."
                    : $"{d.Emisor.RazonSocial} · RNC {d.Emisor.Rnc} · {EmisorEcfSimulado.Leyenda}");
                texto.Span("   ·   Página ");
                texto.CurrentPageNumber();
                texto.Span(" de ");
                texto.TotalPages();
            });
        })).GeneratePdf();

    public byte[] ExportarReciboPdf(ReciboDto r) =>
        Document.Create(documento => documento.Page(pagina =>
        {
            pagina.Size(PageSizes.Letter);
            pagina.Margin(36);
            pagina.DefaultTextStyle(x => x.FontSize(9).FontFamily("Arial"));

            pagina.Content().Column(col =>
            {
                col.Spacing(10);
                col.Item().Element(c => ReciboEncabezado(c, r));
                col.Item().Element(c => ReciboCliente(c, r));
                col.Item().Element(c => ReciboDetalle(c, r));
                col.Item().PaddingTop(28).Element(ReciboFirmas);
            });

            pagina.Footer().AlignCenter().Text(texto =>
            {
                texto.DefaultTextStyle(x => x.FontSize(7.5f).FontColor(Colors.Grey.Darken1));
                texto.Span($"{r.Emisor.RazonSocial} · RNC {r.Emisor.Rnc} · {EmisorEcfSimulado.Leyenda}");
                texto.Span("   ·   Página ");
                texto.CurrentPageNumber();
                texto.Span(" de ");
                texto.TotalPages();
            });
        })).GeneratePdf();

    private static void ReciboEncabezado(IContainer contenedor, ReciboDto r) => contenedor.Row(fila =>
    {
        fila.RelativeItem().Column(col =>
        {
            col.Item().Text(r.Emisor.RazonSocial).FontSize(15).Bold().FontColor(ColorMarca);
            col.Item().Text($"RNC {r.Emisor.Rnc}").Bold();
            col.Item().Text(r.Emisor.Direccion);
            col.Item().Text($"{r.Emisor.Telefono} · {r.Emisor.Correo}");
        });

        fila.ConstantItem(230).Border(1).BorderColor(ColorMarca).Padding(8).Column(col =>
        {
            col.Item().AlignCenter().Text("RECIBO DE INGRESO").FontSize(10.5f).Bold().FontColor(ColorMarca);
            col.Item().PaddingTop(4).Element(c => Dato(c, "No.", r.NumeroRecibo, destacado: true));
            col.Item().Element(c => Dato(c, "Fecha", r.Fecha.ToString("dd/MM/yyyy hh:mm tt", Cultura)));
            col.Item().Element(c => Dato(c, "Factura", r.NumeroFactura));
            col.Item().Element(c => Dato(c, "NCF", r.NcfFactura ?? "N/A"));
        });
    });

    private static void ReciboCliente(IContainer contenedor, ReciboDto r) => contenedor.Background(ColorSuave).Padding(8).Column(col =>
    {
        col.Item().Text(texto => { texto.Span("Recibimos de: ").FontColor(Colors.Grey.Darken2); texto.Span(r.Cliente).Bold(); });
        col.Item().Text(texto => { texto.Span("RNC / Cédula: ").FontColor(Colors.Grey.Darken2); texto.Span(r.DocumentoCliente); });
        col.Item().Text(texto => { texto.Span("Dirección: ").FontColor(Colors.Grey.Darken2); texto.Span(r.DireccionCliente ?? "N/A"); });
        col.Item().Text(texto => { texto.Span("Monto en letras: ").FontColor(Colors.Grey.Darken2); texto.Span(r.MontoEnLetras); });
    });

    private static void ReciboDetalle(IContainer contenedor, ReciboDto r) => contenedor.Column(col =>
    {
        col.Item().Text(texto =>
        {
            texto.Span("Por concepto del pago de la factura ");
            texto.Span(r.NumeroFactura).Bold();
            texto.Span(r.NcfFactura is null ? " (comprobante serie B)." : $" (NCF {r.NcfFactura}).");
        });

        col.Item().PaddingTop(6).Table(tabla =>
        {
            tabla.ColumnsDefinition(columnas =>
            {
                columnas.RelativeColumn(3);
                columnas.RelativeColumn(2);
            });

            FilaRecibo(tabla, "Monto original de la factura", Monto(r.MontoFactura));
            FilaRecibo(tabla, "Saldo anterior", Monto(r.SaldoAnterior));
            FilaRecibo(tabla, "Monto abonado", Monto(r.Monto), destacado: true);
            FilaRecibo(tabla, "Saldo nuevo", Monto(r.SaldoNuevo), destacado: true);
            FilaRecibo(tabla, "Método de pago", r.MetodoPago.Texto());
            FilaRecibo(tabla, "Referencia", string.IsNullOrWhiteSpace(r.Referencia) ? "N/A" : r.Referencia);
            FilaRecibo(tabla, "Cobrado por", r.Cajero);
        });
    });

    private static void FilaRecibo(TableDescriptor tabla, string etiqueta, string valor, bool destacado = false)
    {
        tabla.Cell().BorderBottom(0.5f).BorderColor(ColorLinea).PaddingVertical(4).PaddingHorizontal(6)
            .Text(etiqueta).FontColor(Colors.Grey.Darken2);
        var celda = tabla.Cell().BorderBottom(0.5f).BorderColor(ColorLinea).PaddingVertical(4).PaddingHorizontal(6).AlignRight().Text(valor);
        if (destacado) celda.Bold().FontSize(10.5f);
    }

    private static void ReciboFirmas(IContainer contenedor) => contenedor.Row(fila =>
    {
        fila.RelativeItem().PaddingRight(24).Column(col =>
        {
            col.Item().PaddingTop(24).BorderTop(0.8f).BorderColor(Colors.Grey.Darken1).PaddingTop(4)
                .Text("Firma del cliente").FontSize(8).FontColor(Colors.Grey.Darken2);
        });
        fila.RelativeItem().PaddingLeft(24).Column(col =>
        {
            col.Item().PaddingTop(24).BorderTop(0.8f).BorderColor(Colors.Grey.Darken1).PaddingTop(4)
                .Text("Firma del cajero").FontSize(8).FontColor(Colors.Grey.Darken2);
        });
    });

    private static void Encabezado(IContainer contenedor, DocumentoFiscalDto d) => contenedor.Row(fila =>
    {
        fila.RelativeItem().Column(col =>
        {
            col.Item().Text(d.Emisor.RazonSocial).FontSize(15).Bold().FontColor(ColorMarca);
            col.Item().Text($"RNC {d.Emisor.Rnc}").Bold();
            col.Item().Text(d.Emisor.Direccion);
            col.Item().Text($"{d.Emisor.Telefono} · {d.Emisor.Correo}");
        });

        fila.ConstantItem(230).Border(1).BorderColor(ColorMarca).Padding(8).Column(col =>
        {
            col.Item().AlignCenter().Text(d.Titulo.ToUpper(Cultura)).FontSize(10.5f).Bold().FontColor(ColorMarca);
            col.Item().PaddingTop(4).Element(c => Dato(c, d.EsPrefactura ? "No." : d.EsHistorico ? "NCF" : "e-NCF", d.EsPrefactura ? d.NumeroInterno : d.ENcf ?? "N/A", destacado: true));
            if (!d.EsPrefactura) col.Item().Element(c => Dato(c, "No. interno", d.NumeroInterno));
            if (d.VencimientoSecuencia is { } vence) col.Item().Element(c => Dato(c, "Vence secuencia", vence.ToString("dd/MM/yyyy", Cultura)));
            col.Item().Element(c => Dato(c, "Fecha de emisión", d.FechaEmision.ToString("dd/MM/yyyy", Cultura)));
        });
    });

    private static void Dato(IContainer contenedor, string etiqueta, string valor, bool destacado = false) => contenedor.Row(fila =>
    {
        fila.RelativeItem().Text(etiqueta + ":").FontColor(Colors.Grey.Darken2);
        var texto = fila.RelativeItem().AlignRight().Text(valor);
        if (destacado) texto.Bold().FontSize(10.5f);
    });

    private static void Comprador(IContainer contenedor, DocumentoFiscalDto d) => contenedor.Background(ColorSuave).Padding(8).Row(fila =>
    {
        fila.RelativeItem(3).Column(col =>
        {
            col.Item().Text(texto => { texto.Span("Cliente: ").FontColor(Colors.Grey.Darken2); texto.Span(d.Cliente).Bold(); });
            col.Item().Text(texto => { texto.Span("RNC / Cédula: ").FontColor(Colors.Grey.Darken2); texto.Span(d.DocumentoCliente); });
            col.Item().Text(texto => { texto.Span("Dirección: ").FontColor(Colors.Grey.Darken2); texto.Span(d.DireccionCliente ?? "N/A"); });
        });
        fila.RelativeItem(2).Column(col =>
        {
            col.Item().Text(texto => { texto.Span("Condición: ").FontColor(Colors.Grey.Darken2); texto.Span(d.Condicion); });
            if (d.FechaVencimientoPago is { } vence)
            {
                col.Item().Text(texto => { texto.Span("Vence: ").FontColor(Colors.Grey.Darken2); texto.Span(vence.ToString("dd/MM/yyyy", Cultura)); });
            }

            col.Item().Text(texto => { texto.Span("Vendedor: ").FontColor(Colors.Grey.Darken2); texto.Span(d.Vendedor); });
        });
    });

    private static void Referencia(IContainer contenedor, DocumentoFiscalDto d) => contenedor.BorderLeft(3).BorderColor(ColorMarca).PaddingLeft(8).Column(col =>
    {
        col.Item().Text(texto => { texto.Span("Modifica el comprobante: ").FontColor(Colors.Grey.Darken2); texto.Span(d.ENcfModificado!).Bold(); });
        col.Item().Text(texto => { texto.Span("Motivo: ").FontColor(Colors.Grey.Darken2); texto.Span(d.Motivo ?? string.Empty); });
    });

    private static void Detalle(IContainer contenedor, DocumentoFiscalDto d) => contenedor.Table(tabla =>
    {
        tabla.ColumnsDefinition(c =>
        {
            c.ConstantColumn(70);
            c.RelativeColumn();
            c.ConstantColumn(36);
            c.ConstantColumn(66);
            c.ConstantColumn(56);
            c.ConstantColumn(60);
            c.ConstantColumn(70);
        });

        tabla.Header(h =>
        {
            foreach (var (titulo, derecha) in new[] { ("Código", false), ("Descripción", false), ("Cant.", true), ("Precio", true), ("Desc.", true), ("ITBIS", true), ("Importe", true) })
            {
                var celda = h.Cell().Background(ColorMarca).PaddingVertical(4).PaddingHorizontal(4);
                (derecha ? celda.AlignRight() : celda).Text(titulo).FontColor(Colors.White).Bold().FontSize(8.5f);
            }
        });

        foreach (var l in d.Lineas)
        {
            Celda(tabla, l.CodigoSKU);
            Celda(tabla, l.Descripcion);
            Celda(tabla, l.Cantidad.ToString(Cultura), derecha: true);
            Celda(tabla, Monto(l.PrecioUnitario), derecha: true);
            Celda(tabla, Monto(l.Descuento), derecha: true);
            Celda(tabla, Monto(l.Itbis), derecha: true);
            Celda(tabla, Monto(l.Importe), derecha: true);
        }
    });

    private static void Celda(TableDescriptor tabla, string texto, bool derecha = false)
    {
        var celda = tabla.Cell().BorderBottom(0.5f).BorderColor(ColorLinea).PaddingVertical(3).PaddingHorizontal(4);
        (derecha ? celda.AlignRight() : celda).Text(texto);
    }

    private static void Pie(IContainer contenedor, DocumentoFiscalDto d) => contenedor.Row(fila =>
    {
        // La DGII ubica el código QR en la parte inferior izquierda de la representación impresa.
        fila.RelativeItem().Row(timbre =>
        {
            if (d.QrPng is null)
            {
                timbre.RelativeItem().Text(d.EsPrefactura
                    ? "Borrador pendiente de emisión. El e-NCF y el código QR se asignan al emitir."
                    : "Comprobante serie B, anterior a la facturación electrónica.").Italic().FontColor(Colors.Grey.Darken1);
                return;
            }

            timbre.ConstantItem(96).Image(d.QrPng);
            timbre.RelativeItem().PaddingLeft(8).Column(col =>
            {
                col.Item().Text(texto => { texto.Span("Código de seguridad: ").FontColor(Colors.Grey.Darken2); texto.Span(d.CodigoSeguridad ?? string.Empty).Bold(); });
                if (d.FechaFirma is { } firma)
                {
                    col.Item().Text(texto => { texto.Span("Fecha de firma digital: ").FontColor(Colors.Grey.Darken2); texto.Span(FormatoEcf.Texto(firma)); });
                }

                if (d.EstadoDgii is { } estado)
                {
                    col.Item().Text(texto => { texto.Span("Estado DGII: ").FontColor(Colors.Grey.Darken2); texto.Span(estado.Texto()); });
                }

                col.Item().PaddingTop(4).Text("Escanee el código para consultar el comprobante en la DGII.").FontSize(7.5f).FontColor(Colors.Grey.Darken1);
            });
        });

        fila.ConstantItem(210).Column(col =>
        {
            col.Item().Element(c => Total(c, "Subtotal gravado", d.SubTotal));
            if (d.DescuentoTotal > 0) col.Item().Element(c => Total(c, "Descuentos aplicados", d.DescuentoTotal));
            col.Item().Element(c => Total(c, $"ITBIS {(d.TasaItbis * 100m).ToString("0.##", Cultura)} %", d.Itbis));
            col.Item().PaddingTop(3).Background(ColorMarca).Padding(6).Row(total =>
            {
                total.RelativeItem().Text("TOTAL RD$").Bold().FontColor(Colors.White).FontSize(11);
                total.RelativeItem().AlignRight().Text(Monto(d.Total)).Bold().FontColor(Colors.White).FontSize(11);
            });
        });
    });

    private static void Total(IContainer contenedor, string etiqueta, decimal valor) => contenedor.PaddingVertical(2).PaddingHorizontal(6).Row(fila =>
    {
        fila.RelativeItem().Text(etiqueta);
        fila.RelativeItem().AlignRight().Text(Monto(valor));
    });

    private static string Monto(decimal valor) => valor.ToString("N2", CultureInfo.InvariantCulture);
}
