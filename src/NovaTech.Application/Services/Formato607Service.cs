using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Options;
using NovaTech.Domain.Enums;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

/// <summary>
/// Formato 607 de la DGII: "Envío de datos de ventas de bienes y servicios", según la Norma General 07-2018.
/// Se declara cada mes, a más tardar el día 15 del mes siguiente, desde la Oficina Virtual (archivo TXT) o con la
/// herramienta de Excel de la DGII. Se informa cada comprobante emitido en el período, incluidas las notas de crédito,
/// que llevan en el campo 4 el NCF de la factura que modifican.
/// <para>Archivo TXT delimitado por barra vertical (<c>|</c>):</para>
/// <para>Encabezado: <c>607|RNC o cédula del informante|Período AAAAMM|Cantidad de registros</c></para>
/// <para>Detalle, 23 campos en este orden:</para>
/// <list type="number">
/// <item>RNC o cédula del comprador (sin guiones).</item>
/// <item>Tipo de identificación: 1 = RNC, 2 = Cédula, 3 = Pasaporte.</item>
/// <item>Número de comprobante fiscal (NCF o e-NCF).</item>
/// <item>NCF o e-NCF modificado (solo notas de crédito o débito).</item>
/// <item>Tipo de ingreso: 01 operaciones (no financieros), 02 financieros, 03 extraordinarios, 04 arrendamientos,
/// 05 venta de activo depreciable, 06 otros ingresos.</item>
/// <item>Fecha del comprobante (AAAAMMDD).</item>
/// <item>Fecha de retención (AAAAMMDD), si un tercero retuvo.</item>
/// <item>Monto facturado (sin impuestos).</item>
/// <item>ITBIS facturado.</item>
/// <item>ITBIS retenido por terceros.</item>
/// <item>ITBIS percibido.</item>
/// <item>Retención de renta por terceros.</item>
/// <item>ISR percibido.</item>
/// <item>Impuesto selectivo al consumo.</item>
/// <item>Otros impuestos o tasas.</item>
/// <item>Monto de propina legal.</item>
/// <item>Efectivo.</item>
/// <item>Cheque, transferencia o depósito.</item>
/// <item>Tarjeta de débito o crédito.</item>
/// <item>Venta a crédito.</item>
/// <item>Bonos o certificados de regalo.</item>
/// <item>Permuta.</item>
/// <item>Otras formas de venta.</item>
/// </list>
/// <para>
/// Las formas de pago (campos 17 a 23) suman el total del comprobante (monto facturado más ITBIS). NovaTech no
/// opera retenciones, selectivo ni propina, así que esos campos van vacíos.
/// </para>
/// </summary>
public class Formato607Service : IFormato607Service
{
    public const string TipoIngresoOperaciones = "01";

    private readonly ApplicationDbContext _context;
    private readonly EcfOptions _ecf;

    /// <summary>El 607 es de la empresa entera: no se recorta por vendedor. Lo protege el permiso <c>Reportes.Fiscal</c>.</summary>
    public Formato607Service(ApplicationDbContext context, IOptions<EcfOptions> ecf)
    {
        _context = context;
        _ecf = ecf.Value;
    }

    public async Task<Formato607Dto> GenerarAsync(int anio, int mes)
    {
        var primerDia = new DateOnly(anio, mes, 1);
        var inicio = HoraDominicana.InicioUtc(primerDia);
        var fin = HoraDominicana.FinExclusivoUtc(primerDia.AddMonths(1).AddDays(-1));

        var facturas = await _context.Facturas.IgnoreQueryFilters().AsNoTracking()
            .Where(f => f.FechaEmision >= inicio && f.FechaEmision < fin && f.NCF != null)
            .Select(f => new
            {
                f.Id,
                f.NCF,
                f.FechaEmision,
                f.MetodoPago,
                f.Venta.SubTotal,
                f.Venta.ImpuestoTotal,
                f.MontoTotal,
                Cliente = f.Venta.Cliente.NombreCompleto,
                f.Venta.Cliente.RazonSocial,
                f.Venta.Cliente.NumeroDocumento,
                f.Venta.Cliente.TipoDocumento,
                Estado = f.Comprobantes.OrderByDescending(c => c.Id).Select(c => (EstadoDgii?)c.EstadoDgii).FirstOrDefault()
            })
            .ToListAsync();

        var notas = await _context.NotasCredito.IgnoreQueryFilters().AsNoTracking()
            .Where(n => n.Fecha >= inicio && n.Fecha < fin && n.NCF != null)
            .Select(n => new
            {
                n.Id,
                n.NCF,
                n.Fecha,
                n.Monto,
                n.MontoItbis,
                NcfFactura = n.Factura.NCF ?? n.Factura.NumeroFactura,
                n.Factura.MetodoPago,
                Cliente = n.Factura.Venta.Cliente.NombreCompleto,
                n.Factura.Venta.Cliente.RazonSocial,
                n.Factura.Venta.Cliente.NumeroDocumento,
                n.Factura.Venta.Cliente.TipoDocumento,
                Estado = n.Comprobantes.OrderByDescending(c => c.Id).Select(c => (EstadoDgii?)c.EstadoDgii).FirstOrDefault()
            })
            .ToListAsync();

        // Un e-NCF rechazado por la DGII no es un comprobante válido: no se declara. Si se reemitió, el nuevo
        // e-NCF es el que queda en la factura y ese sí se informa. Las facturas anuladas por nota de crédito
        // sí se declaran (fueron emitidas), y su nota aparece como un registro propio en el período en que se emitió.
        var registros = facturas
            .Where(f => f.Estado != EstadoDgii.Rechazado)
            .Select(f => Registro(f.NumeroDocumento, f.TipoDocumento, f.NCF!, null, f.FechaEmision, f.SubTotal, f.ImpuestoTotal, f.MetodoPago,
                string.IsNullOrWhiteSpace(f.RazonSocial) ? f.Cliente : f.RazonSocial))
            .Concat(notas
                .Where(n => n.Estado != EstadoDgii.Rechazado)
                .Select(n => Registro(n.NumeroDocumento, n.TipoDocumento, n.NCF!, n.NcfFactura, n.Fecha, n.Monto - n.MontoItbis, n.MontoItbis, n.MetodoPago,
                    string.IsNullOrWhiteSpace(n.RazonSocial) ? n.Cliente : n.RazonSocial)))
            .OrderBy(r => r.FechaComprobante).ThenBy(r => r.Ncf, StringComparer.Ordinal)
            .ToList();

        return new Formato607Dto
        {
            RncEmisor = SoloDigitos(_ecf.Emisor.Rnc),
            Periodo = primerDia.ToString("yyyyMM", CultureInfo.InvariantCulture),
            Registros = registros,
            Excluidos = facturas.Count(f => f.Estado == EstadoDgii.Rechazado) + notas.Count(n => n.Estado == EstadoDgii.Rechazado)
        };
    }

    private static Registro607 Registro(string documento, TipoDocumento tipo, string ncf, string? ncfModificado, DateTime fechaUtc,
        decimal monto, decimal itbis, MetodoPago metodo, string cliente)
    {
        var total = monto + itbis;
        return new Registro607
        {
            RncCedula = tipo == TipoDocumento.Pasaporte ? documento.Trim() : SoloDigitos(documento),
            TipoIdentificacion = tipo switch
            {
                TipoDocumento.RNC => TipoIdentificacion607.Rnc,
                TipoDocumento.Cedula => TipoIdentificacion607.Cedula,
                _ => TipoIdentificacion607.Pasaporte
            },
            Ncf = ncf,
            NcfModificado = ncfModificado,
            TipoIngreso = TipoIngresoOperaciones,
            FechaComprobante = DateOnly.FromDateTime(HoraDominicana.DesdeUtc(fechaUtc)),
            MontoFacturado = monto,
            ItbisFacturado = itbis,
            // Una nota de crédito se informa con la forma de pago de la factura que corrige.
            Efectivo = metodo == MetodoPago.Efectivo ? total : 0m,
            ChequeTransferencia = metodo == MetodoPago.Transferencia ? total : 0m,
            Tarjeta = metodo == MetodoPago.Tarjeta ? total : 0m,
            Credito = metodo == MetodoPago.Credito ? total : 0m,
            Cliente = cliente
        };
    }

    private static string SoloDigitos(string valor) => new(valor.Where(char.IsAsciiDigit).ToArray());

    // ----------------------------------------------------------------------------------------------------------
    // Archivo TXT
    // ----------------------------------------------------------------------------------------------------------

    /// <summary>Nombre que la DGII sugiere para el archivo: <c>DGII_F_607_RNC_AAAAMM.TXT</c>.</summary>
    public static string NombreArchivo(Formato607Dto f) => $"DGII_F_607_{f.RncEmisor}_{f.Periodo}.TXT";

    /// <summary>
    /// Archivo TXT delimitado por <c>|</c>, un registro por línea (CRLF, como lo produce la herramienta de la DGII),
    /// en ASCII/UTF-8 sin BOM. Los montos llevan punto decimal y dos decimales, sin separador de miles.
    /// <para>
    /// // DECISIÓN DEL EQUIPO: los campos de monto opcionales que valen cero (retenciones, otros impuestos y las formas
    /// de pago no usadas) van vacíos, como los deja la herramienta de Excel de la DGII; el monto facturado y el ITBIS
    /// facturado se escriben siempre, aunque sean 0.00.
    /// </para>
    /// </summary>
    public static string GenerarTxt(Formato607Dto f)
    {
        var texto = new StringBuilder();
        texto.Append("607|").Append(f.RncEmisor).Append('|').Append(f.Periodo).Append('|')
            .Append(f.CantidadRegistros.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        foreach (var r in f.Registros) texto.Append(Linea(r)).Append("\r\n");
        return texto.ToString();
    }

    public static byte[] GenerarTxtBytes(Formato607Dto f) => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(GenerarTxt(f));

    /// <summary>Los 23 campos de un registro, en el orden de la norma (ver el comentario de la clase).</summary>
    public static string Linea(Registro607 r) => string.Join('|',
        r.RncCedula,
        ((int)r.TipoIdentificacion).ToString(CultureInfo.InvariantCulture),
        r.Ncf,
        r.NcfModificado ?? string.Empty,
        r.TipoIngreso,
        r.FechaComprobante.ToString("yyyyMMdd", CultureInfo.InvariantCulture),
        r.FechaRetencion?.ToString("yyyyMMdd", CultureInfo.InvariantCulture) ?? string.Empty,
        Monto(r.MontoFacturado),
        Monto(r.ItbisFacturado),
        Opcional(r.ItbisRetenido),
        Opcional(r.ItbisPercibido),
        Opcional(r.RetencionRenta),
        Opcional(r.IsrPercibido),
        Opcional(r.ImpuestoSelectivo),
        Opcional(r.OtrosImpuestos),
        Opcional(r.PropinaLegal),
        Opcional(r.Efectivo),
        Opcional(r.ChequeTransferencia),
        Opcional(r.Tarjeta),
        Opcional(r.Credito),
        Opcional(r.Bonos),
        Opcional(r.Permuta),
        Opcional(r.OtrasFormas));

    private static string Monto(decimal valor) => valor.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Opcional(decimal valor) => valor == 0 ? string.Empty : Monto(valor);

    // ----------------------------------------------------------------------------------------------------------
    // Excel y pantalla
    // ----------------------------------------------------------------------------------------------------------

    public static readonly string[] Encabezados =
    [
        "RNC/Cédula", "Tipo Id.", "NCF", "NCF modificado", "Tipo ingreso", "Fecha comprobante", "Fecha retención",
        "Monto facturado", "ITBIS facturado", "ITBIS retenido", "ITBIS percibido", "Retención renta", "ISR percibido",
        "Imp. selectivo", "Otros impuestos", "Propina legal", "Efectivo", "Cheque/Transf./Depósito", "Tarjeta",
        "Venta a crédito", "Bonos/Certificados", "Permuta", "Otras formas"
    ];

    /// <summary>El 607 como reporte tabular (las 23 columnas de la norma), para el Excel y el PDF del exportador común.</summary>
    public static ReporteTabular ComoReporte(Formato607Dto f, string generadoPor)
    {
        // Igual que en el TXT, los montos opcionales en cero se dejan vacíos para que la hoja se lea como la de la DGII.
        static object? N(decimal valor) => valor == 0 ? null : valor;
        static object?[] Fila(Registro607 r) =>
        [
            r.RncCedula, ((int)r.TipoIdentificacion).ToString(CultureInfo.InvariantCulture), r.Ncf, r.NcfModificado, r.TipoIngreso,
            r.FechaComprobante.ToDateTime(TimeOnly.MinValue), r.FechaRetencion?.ToDateTime(TimeOnly.MinValue),
            r.MontoFacturado, r.ItbisFacturado, N(r.ItbisRetenido), N(r.ItbisPercibido), N(r.RetencionRenta), N(r.IsrPercibido),
            N(r.ImpuestoSelectivo), N(r.OtrosImpuestos), N(r.PropinaLegal), N(r.Efectivo), N(r.ChequeTransferencia), N(r.Tarjeta),
            N(r.Credito), N(r.Bonos), N(r.Permuta), N(r.OtrasFormas)
        ];

        static object?[] Totales(string etiqueta, IReadOnlyCollection<Registro607> filas) =>
        [
            $"{etiqueta} ({filas.Count})", null, null, null, null, null, null,
            filas.Sum(r => r.MontoFacturado), filas.Sum(r => r.ItbisFacturado), null, null, null, null, null, null, null,
            filas.Sum(r => r.Efectivo), filas.Sum(r => r.ChequeTransferencia), filas.Sum(r => r.Tarjeta), filas.Sum(r => r.Credito), null, null, null
        ];

        var facturas = f.Facturas.ToList();
        var notas = f.Notas.ToList();
        var columnas = Encabezados.Select((t, i) => new ColumnaReporte(t, i switch
        {
            5 or 6 => TipoColumna.Fecha,
            >= 7 => TipoColumna.Moneda,
            _ => TipoColumna.Texto
        })).ToList();

        return new ReporteTabular
        {
            Titulo = "Formato 607 - Ventas de bienes y servicios",
            Descripcion = $"Norma General 07-2018 de la DGII. Período {f.Periodo}; {f.CantidadRegistros} registro(s)."
                          + (f.Excluidos > 0 ? $" Se excluyeron {f.Excluidos} comprobante(s) rechazado(s) por la DGII." : string.Empty),
            GeneradoEnUtc = DateTime.UtcNow,
            GeneradoPor = generadoPor,
            Filtros = [new("RNC del informante", f.RncEmisor), new("Período", f.Periodo), new("Cantidad de registros", f.CantidadRegistros.ToString(CultureInfo.InvariantCulture))],
            Resumen =
            [
                new("Facturas", $"{facturas.Count} · {f.MontoFacturas:N2} + ITBIS {f.ItbisFacturas:N2}"),
                new("Notas de crédito", $"{notas.Count} · {f.MontoNotas:N2} + ITBIS {f.ItbisNotas:N2}"),
                new("Neto del período", $"{f.MontoFacturas - f.MontoNotas:N2} + ITBIS {f.ItbisFacturas - f.ItbisNotas:N2}")
            ],
            Columnas = columnas,
            Grupos =
            [
                new GrupoReporte("Facturas", facturas.Select(Fila).ToList(), Totales("Subtotal facturas", facturas)),
                new GrupoReporte("Notas de crédito", notas.Select(Fila).ToList(), Totales("Subtotal notas de crédito", notas))
            ]
        };
    }
}
