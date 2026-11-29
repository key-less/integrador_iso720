using ClosedXML.Excel;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace NovaTech.Application.Services;

public class ExportadorReportes : IExportadorReportes
{
    private const string ColorMarca = "#1F2A44";
    private const string ColorEncabezado = "#E8ECF4";
    private const string ColorGrupo = "#F3F4F6";

    static ExportadorReportes()
    {
        // Licencia Community de QuestPDF (gratuita para uso académico y organizaciones pequeñas).
        QuestPDF.Settings.License = LicenseType.Community;
    }

    // ------------------------------------------------------------------------------------------------------
    // PDF
    // ------------------------------------------------------------------------------------------------------
    public byte[] ExportarPdf(ReporteTabular reporte)
    {
        var pesos = reporte.Columnas.Select(PesoColumna).ToArray();

        return Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                pagina.Size(PageSizes.Letter.Landscape());
                pagina.Margin(28);
                pagina.DefaultTextStyle(x => x.FontSize(8.5f).FontFamily("Arial"));

                pagina.Header().Column(col =>
                {
                    col.Item().Row(fila =>
                    {
                        fila.RelativeItem().Text("NovaTech Solutions").FontSize(10).Bold().FontColor(ColorMarca);
                        fila.RelativeItem().AlignRight().Text($"Generado: {FormatoReporte.FechaGeneracion(reporte.GeneradoEnUtc)} por {reporte.GeneradoPor}").FontSize(8).FontColor(Colors.Grey.Darken1);
                    });
                    col.Item().PaddingTop(2).Text(reporte.Titulo).FontSize(16).Bold().FontColor(ColorMarca);
                    if (!string.IsNullOrWhiteSpace(reporte.Descripcion))
                    {
                        col.Item().Text(reporte.Descripcion).FontSize(8.5f).FontColor(Colors.Grey.Darken2);
                    }

                    col.Item().PaddingTop(4).Text(texto =>
                    {
                        texto.Span("Filtros aplicados: ").Bold();
                        texto.Span(string.Join("  |  ", reporte.Filtros.Select(f => $"{f.Etiqueta}: {f.Valor}")));
                    });
                    if (!string.IsNullOrWhiteSpace(reporte.Alcance))
                    {
                        col.Item().Text($"Alcance: {reporte.Alcance}").Italic().FontColor(Colors.Red.Darken2);
                    }

                    col.Item().PaddingTop(4).LineHorizontal(1).LineColor(ColorMarca);
                });

                pagina.Content().PaddingVertical(8).Column(col =>
                {
                    col.Spacing(8);

                    if (reporte.Resumen is { Count: > 0 } resumen)
                    {
                        col.Item().Element(c => ResumenPdf(c, resumen));
                    }

                    if (reporte.TotalFilas == 0)
                    {
                        col.Item().PaddingTop(20).AlignCenter().Text("No hay datos para los filtros seleccionados.").Italic().FontSize(11);
                    }

                    foreach (var grupo in reporte.Grupos)
                    {
                        col.Item().Element(c => TablaPdf(c, reporte, grupo, pesos));
                    }

                    if (reporte.TotalGeneral is not null && reporte.TotalFilas > 0)
                    {
                        col.Item().Element(c => TablaPdf(c, reporte, new GrupoReporte(null, [], reporte.TotalGeneral), pesos, esTotal: true));
                    }
                });

                pagina.Footer().AlignCenter().Text(texto =>
                {
                    texto.DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Darken1));
                    texto.Span("Página ");
                    texto.CurrentPageNumber();
                    texto.Span(" de ");
                    texto.TotalPages();
                });
            });
        }).GeneratePdf();
    }

    /// <summary>Recuadro de cifras clave en tres columnas (etiqueta arriba, valor en negrita).</summary>
    private static void ResumenPdf(IContainer contenedor, IReadOnlyList<FiltroAplicado> resumen) =>
        contenedor.Background(ColorGrupo).Padding(6).Table(tabla =>
        {
            tabla.ColumnsDefinition(def =>
            {
                def.RelativeColumn();
                def.RelativeColumn();
                def.RelativeColumn();
            });

            foreach (var dato in resumen)
            {
                tabla.Cell().Padding(3).Column(c =>
                {
                    c.Item().Text(dato.Etiqueta).FontSize(7.5f).FontColor(Colors.Grey.Darken2);
                    c.Item().Text(dato.Valor).Bold().FontColor(ColorMarca);
                });
            }
        });

    private static void TablaPdf(IContainer contenedor, ReporteTabular reporte, GrupoReporte grupo, float[] pesos, bool esTotal = false)
    {
        contenedor.Column(col =>
        {
            if (!string.IsNullOrWhiteSpace(grupo.Titulo))
            {
                col.Item().Background(ColorGrupo).Padding(3).Text(grupo.Titulo).Bold().FontSize(9.5f).FontColor(ColorMarca);
            }

            col.Item().Table(tabla =>
            {
                tabla.ColumnsDefinition(def =>
                {
                    foreach (var peso in pesos) def.RelativeColumn(peso);
                });

                if (!esTotal)
                {
                    tabla.Header(cabecera =>
                    {
                        for (var i = 0; i < reporte.Columnas.Count; i++)
                        {
                            var columna = reporte.Columnas[i];
                            var celda = cabecera.Cell().Background(ColorEncabezado).BorderBottom(1).BorderColor(ColorMarca).Padding(3);
                            (FormatoReporte.EsNumerica(columna.Tipo) ? celda.AlignRight() : celda).Text(columna.Titulo).Bold();
                        }
                    });
                }

                foreach (var fila in grupo.Filas)
                {
                    FilaPdf(tabla, reporte, fila, negrita: false);
                }

                if (grupo.Subtotales is not null)
                {
                    FilaPdf(tabla, reporte, grupo.Subtotales, negrita: true, fondo: esTotal ? ColorEncabezado : null);
                }
            });
        });
    }

    private static void FilaPdf(TableDescriptor tabla, ReporteTabular reporte, object?[] fila, bool negrita, string? fondo = null)
    {
        for (var i = 0; i < reporte.Columnas.Count; i++)
        {
            var columna = reporte.Columnas[i];
            var valor = i < fila.Length ? fila[i] : null;
            var celda = tabla.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2);
            if (fondo is not null) celda = celda.Background(fondo);
            if (negrita) celda = celda.BorderTop(0.5f).BorderColor(Colors.Grey.Darken1);

            var contenido = celda.Padding(3);
            if (FormatoReporte.EsNumerica(columna.Tipo)) contenido = contenido.AlignRight();
            var texto = contenido.Text(FormatoReporte.Formatear(valor, columna.Tipo));
            if (negrita) texto.Bold();
        }
    }

    private static float PesoColumna(ColumnaReporte columna) => columna.Tipo switch
    {
        TipoColumna.Moneda => 1.3f,
        TipoColumna.Entero => 0.9f,
        TipoColumna.Fecha => 1.1f,
        TipoColumna.Porcentaje => 0.9f,
        _ => columna.Titulo.Length > 8 ? 2f : 1.4f
    };

    // ------------------------------------------------------------------------------------------------------
    // Excel
    // ------------------------------------------------------------------------------------------------------
    public byte[] ExportarExcel(ReporteTabular reporte)
    {
        using var libro = new XLWorkbook();
        var hoja = libro.AddWorksheet("Reporte");
        var fila = 1;

        hoja.Cell(fila, 1).Value = "NovaTech Solutions";
        hoja.Cell(fila, 1).Style.Font.Bold = true;
        fila++;

        EscribirTexto(hoja.Cell(fila, 1), reporte.Titulo);
        hoja.Cell(fila, 1).Style.Font.Bold = true;
        hoja.Cell(fila, 1).Style.Font.FontSize = 14;
        fila++;

        if (!string.IsNullOrWhiteSpace(reporte.Descripcion))
        {
            EscribirTexto(hoja.Cell(fila++, 1), reporte.Descripcion);
        }

        EscribirTexto(hoja.Cell(fila++, 1), $"Generado: {FormatoReporte.FechaGeneracion(reporte.GeneradoEnUtc)} por {reporte.GeneradoPor}");
        if (!string.IsNullOrWhiteSpace(reporte.Alcance)) EscribirTexto(hoja.Cell(fila++, 1), $"Alcance: {reporte.Alcance}");

        foreach (var filtro in reporte.Filtros)
        {
            EscribirTexto(hoja.Cell(fila, 1), filtro.Etiqueta);
            hoja.Cell(fila, 1).Style.Font.Bold = true;
            EscribirTexto(hoja.Cell(fila, 2), filtro.Valor);
            fila++;
        }

        if (reporte.Resumen is { Count: > 0 } resumen)
        {
            fila++;
            EscribirTexto(hoja.Cell(fila, 1), "Resumen");
            hoja.Cell(fila, 1).Style.Font.Bold = true;
            fila++;
            foreach (var dato in resumen)
            {
                EscribirTexto(hoja.Cell(fila, 1), dato.Etiqueta);
                EscribirTexto(hoja.Cell(fila, 2), dato.Valor);
                hoja.Cell(fila, 2).Style.Font.Bold = true;
                fila++;
            }
        }

        fila++;
        var filaEncabezado = fila;
        for (var i = 0; i < reporte.Columnas.Count; i++)
        {
            var celda = hoja.Cell(fila, i + 1);
            EscribirTexto(celda, reporte.Columnas[i].Titulo);
            celda.Style.Font.Bold = true;
            celda.Style.Fill.BackgroundColor = XLColor.FromHtml(ColorEncabezado);
            celda.Style.Border.BottomBorder = XLBorderStyleValues.Thin;
            if (FormatoReporte.EsNumerica(reporte.Columnas[i].Tipo)) celda.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Right;
        }

        fila++;

        foreach (var grupo in reporte.Grupos)
        {
            if (!string.IsNullOrWhiteSpace(grupo.Titulo))
            {
                var tituloGrupo = hoja.Range(fila, 1, fila, reporte.Columnas.Count);
                tituloGrupo.Style.Fill.BackgroundColor = XLColor.FromHtml(ColorGrupo);
                EscribirTexto(hoja.Cell(fila, 1), grupo.Titulo);
                hoja.Cell(fila, 1).Style.Font.Bold = true;
                fila++;
            }

            foreach (var datos in grupo.Filas)
            {
                EscribirFila(hoja, fila++, reporte, datos, negrita: false);
            }

            if (grupo.Subtotales is not null) EscribirFila(hoja, fila++, reporte, grupo.Subtotales, negrita: true);
        }

        if (reporte.TotalGeneral is not null && reporte.TotalFilas > 0)
        {
            EscribirFila(hoja, fila++, reporte, reporte.TotalGeneral, negrita: true);
            hoja.Range(fila - 1, 1, fila - 1, reporte.Columnas.Count).Style.Fill.BackgroundColor = XLColor.FromHtml(ColorEncabezado);
        }

        hoja.SheetView.FreezeRows(filaEncabezado);
        hoja.Columns(1, reporte.Columnas.Count).AdjustToContents(filaEncabezado, Math.Max(filaEncabezado, fila), 8, 45);

        using var memoria = new MemoryStream();
        libro.SaveAs(memoria);
        return memoria.ToArray();
    }

    private static void EscribirFila(IXLWorksheet hoja, int fila, ReporteTabular reporte, object?[] datos, bool negrita)
    {
        for (var i = 0; i < reporte.Columnas.Count; i++)
        {
            var columna = reporte.Columnas[i];
            var celda = hoja.Cell(fila, i + 1);
            var valor = i < datos.Length ? datos[i] : null;

            switch (valor)
            {
                case null:
                    break;
                case decimal d:
                    celda.Value = d;
                    celda.Style.NumberFormat.Format = columna.Tipo == TipoColumna.Porcentaje ? "0.0%" : "#,##0.00";
                    break;
                case int n:
                    celda.Value = n;
                    celda.Style.NumberFormat.Format = "#,##0";
                    break;
                case long l:
                    celda.Value = l;
                    celda.Style.NumberFormat.Format = "#,##0";
                    break;
                case DateTime f:
                    celda.Value = f;
                    celda.Style.NumberFormat.Format = "dd/mm/yyyy";
                    break;
                default:
                    EscribirTexto(celda, valor.ToString() ?? string.Empty);
                    break;
            }

            if (negrita) celda.Style.Font.Bold = true;
        }
    }

    /// <summary>
    /// Escribe siempre como texto y marca con "quote prefix" las cadenas que una hoja de cálculo podría interpretar
    /// como fórmula (=, +, -, @, tab, retorno). Es la defensa contra CSV/Spreadsheet Injection: el dato original no
    /// se altera, solo se garantiza que Excel lo trate como texto.
    /// </summary>
    internal static void EscribirTexto(IXLCell celda, string texto)
    {
        celda.SetValue(texto);
        if (texto.Length > 0 && texto[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            celda.Style.IncludeQuotePrefix = true;
        }
    }
}
