using System.ComponentModel.DataAnnotations;
using System.Globalization;
using NovaTech.Application.Options;
using NovaTech.Domain.Enums;

namespace NovaTech.Application.DTOs;

// ------------------------------------------------------------------------------------------------------------
// Recibo de ingreso
// ------------------------------------------------------------------------------------------------------------

/// <summary>
/// Recibo de ingreso de un cobro. Es un documento histórico: el saldo anterior y el nuevo son los del momento
/// del cobro, no los de hoy, para que el recibo diga siempre lo mismo que se le entregó al cliente.
/// </summary>
public record ReciboDto
{
    public required int PagoId { get; init; }
    public required string NumeroRecibo { get; init; }
    /// <summary>Fecha y hora local dominicana del cobro.</summary>
    public required DateTime Fecha { get; init; }
    public required EmisorOptions Emisor { get; init; }

    public required int ClienteId { get; init; }
    public required string Cliente { get; init; }
    public required string DocumentoCliente { get; init; }
    public string? DireccionCliente { get; init; }

    public required int FacturaId { get; init; }
    public required string NumeroFactura { get; init; }
    public string? NcfFactura { get; init; }
    public required decimal MontoFactura { get; init; }

    public required decimal SaldoAnterior { get; init; }
    public required decimal Monto { get; init; }
    public decimal SaldoNuevo => SaldoAnterior - Monto;
    public required MetodoPago MetodoPago { get; init; }
    public string? Referencia { get; init; }
    public required string Cajero { get; init; }
    public required string MontoEnLetras { get; init; }
}

// ------------------------------------------------------------------------------------------------------------
// Estado de cuenta del cliente
// ------------------------------------------------------------------------------------------------------------

public enum TipoMovimientoCuenta
{
    [Display(Name = "Factura")]
    Factura,
    [Display(Name = "Pago de contado")]
    PagoContado,
    [Display(Name = "Recibo de ingreso")]
    Recibo,
    [Display(Name = "Nota de crédito")]
    NotaCredito
}

/// <summary>Una línea del estado de cuenta. <see cref="Saldo"/> es el saldo corrido después del movimiento.</summary>
public record MovimientoCuentaDto(
    DateTime Fecha,
    TipoMovimientoCuenta Tipo,
    string Documento,
    string? Ncf,
    string Concepto,
    decimal Cargo,
    decimal Abono,
    decimal Saldo,
    int FacturaId,
    int? PagoId = null,
    int? NotaId = null);

/// <summary>Saldo pendiente repartido por días de atraso. Lo en litigio va aparte: no es mora, es una disputa.</summary>
public record AntiguedadDto(decimal Corriente, decimal De1A30, decimal De31A60, decimal De61A90, decimal MasDe90, decimal EnLitigio)
{
    public static readonly AntiguedadDto Vacia = new(0m, 0m, 0m, 0m, 0m, 0m);

    public decimal Vencido => De1A30 + De31A60 + De61A90 + MasDe90;
    public decimal Total => Corriente + Vencido + EnLitigio;
}

public record EstadoCuentaDto
{
    public required int ClienteId { get; init; }
    public required string Cliente { get; init; }
    public required string Documento { get; init; }
    public required TipoDocumento TipoDocumento { get; init; }
    public string? Direccion { get; init; }
    public string? Email { get; init; }
    public string? Telefono { get; init; }
    public decimal LimiteCredito { get; init; }
    public required EmisorOptions Emisor { get; init; }

    public required DateOnly Desde { get; init; }
    public required DateOnly Hasta { get; init; }
    public required decimal BalanceInicial { get; init; }
    public required IReadOnlyList<MovimientoCuentaDto> Movimientos { get; init; }
    public decimal TotalCargos => Movimientos.Sum(m => m.Cargo);
    public decimal TotalAbonos => Movimientos.Sum(m => m.Abono);
    public decimal BalanceFinal => BalanceInicial + TotalCargos - TotalAbonos;

    /// <summary>Lo que el cliente adeuda en facturas a crédito al cierre del período, por antigüedad.</summary>
    public required AntiguedadDto Antiguedad { get; init; }

    /// <summary>Notas de crédito que no se pudieron aplicar a una deuda: dinero que el cliente tiene a su favor.</summary>
    public required decimal SaldoAFavor { get; init; }

    public string? Alcance { get; init; }
    public required DateTime GeneradoEnUtc { get; init; }
    public required string GeneradoPor { get; init; }
}

// ------------------------------------------------------------------------------------------------------------
// Antigüedad de saldos
// ------------------------------------------------------------------------------------------------------------

public class ReporteAntiguedadFiltro
{
    [Display(Name = "Fecha de corte")]
    public DateOnly? FechaCorte { get; set; }

    [Display(Name = "Cliente")]
    public int? ClienteId { get; set; }
}

// ------------------------------------------------------------------------------------------------------------
// Formato 607 de la DGII
// ------------------------------------------------------------------------------------------------------------

public class Reporte607Filtro
{
    /// <summary>Período fiscal en formato <c>AAAA-MM</c> (lo que envía un <c>input type="month"</c>).</summary>
    [Display(Name = "Período")]
    [RegularExpression(@"^\d{4}-(0[1-9]|1[0-2])$", ErrorMessage = "El período debe tener el formato AAAA-MM")]
    public string? Periodo { get; set; }

    public bool TryObtenerPeriodo(out int anio, out int mes)
    {
        anio = 0;
        mes = 0;
        if (Periodo is not { Length: 7 } p) return false;
        return int.TryParse(p[..4], NumberStyles.None, CultureInfo.InvariantCulture, out anio)
               && int.TryParse(p[5..], NumberStyles.None, CultureInfo.InvariantCulture, out mes)
               && anio is >= 2000 and <= 2100 && mes is >= 1 and <= 12;
    }
}

/// <summary>Tipo de identificación del comprador en el 607 (campo 2).</summary>
public enum TipoIdentificacion607
{
    Rnc = 1,
    Cedula = 2,
    Pasaporte = 3
}

/// <summary>
/// Un registro (línea) del Formato 607. Los nombres siguen el orden de la Norma General 07-2018; ver
/// <c>Formato607Service</c> para la lista numerada de los 23 campos.
/// </summary>
public record Registro607
{
    public required string RncCedula { get; init; }
    public required TipoIdentificacion607 TipoIdentificacion { get; init; }
    public required string Ncf { get; init; }
    public string? NcfModificado { get; init; }
    public string TipoIngreso { get; init; } = "01";
    public required DateOnly FechaComprobante { get; init; }
    public DateOnly? FechaRetencion { get; init; }
    public required decimal MontoFacturado { get; init; }
    public required decimal ItbisFacturado { get; init; }
    public decimal ItbisRetenido { get; init; }
    public decimal ItbisPercibido { get; init; }
    public decimal RetencionRenta { get; init; }
    public decimal IsrPercibido { get; init; }
    public decimal ImpuestoSelectivo { get; init; }
    public decimal OtrosImpuestos { get; init; }
    public decimal PropinaLegal { get; init; }
    public decimal Efectivo { get; init; }
    public decimal ChequeTransferencia { get; init; }
    public decimal Tarjeta { get; init; }
    public decimal Credito { get; init; }
    public decimal Bonos { get; init; }
    public decimal Permuta { get; init; }
    public decimal OtrasFormas { get; init; }

    /// <summary>Solo para la pantalla y el Excel: no viaja en el TXT.</summary>
    public string? Cliente { get; init; }
    public bool EsNotaCredito => NcfModificado is not null;
    public decimal FormasDePago => Efectivo + ChequeTransferencia + Tarjeta + Credito + Bonos + Permuta + OtrasFormas;
}

public record Formato607Dto
{
    public required string RncEmisor { get; init; }
    /// <summary>Período en formato <c>AAAAMM</c>, como lo pide el encabezado del archivo.</summary>
    public required string Periodo { get; init; }
    public required IReadOnlyList<Registro607> Registros { get; init; }
    /// <summary>Comprobantes del período que no se declaran (por ejemplo, rechazados por la DGII y luego reemitidos).</summary>
    public int Excluidos { get; init; }

    public int CantidadRegistros => Registros.Count;
    public IEnumerable<Registro607> Facturas => Registros.Where(r => !r.EsNotaCredito);
    public IEnumerable<Registro607> Notas => Registros.Where(r => r.EsNotaCredito);
    public decimal MontoFacturas => Facturas.Sum(r => r.MontoFacturado);
    public decimal ItbisFacturas => Facturas.Sum(r => r.ItbisFacturado);
    public decimal MontoNotas => Notas.Sum(r => r.MontoFacturado);
    public decimal ItbisNotas => Notas.Sum(r => r.ItbisFacturado);
}

// ------------------------------------------------------------------------------------------------------------
// Cuadre de caja
// ------------------------------------------------------------------------------------------------------------

public enum TipoIngresoCaja
{
    [Display(Name = "Venta de contado")]
    VentaContado,
    [Display(Name = "Cobro de CxC")]
    CobroCuenta
}

public record IngresoCajaDto(DateTime Hora, TipoIngresoCaja Tipo, string Documento, string? Referencia, string Cliente, int CajeroId, string Cajero, MetodoPago Metodo, decimal Monto, int FacturaId, int? PagoId);

public record NotaCajaDto(DateTime Hora, int NotaId, string NumeroNota, string? Ncf, string NumeroFactura, string Cliente, string Cajero, decimal Monto, decimal AplicadoACuenta, decimal Devolucion);

public record TotalCajaDto(string Concepto, int Cantidad, decimal Monto);

public record CuadreCajaDto
{
    public required DateOnly Fecha { get; init; }
    public int? UsuarioId { get; init; }
    public string? Cajero { get; init; }
    public required IReadOnlyList<IngresoCajaDto> Ingresos { get; init; }
    public required IReadOnlyList<NotaCajaDto> Notas { get; init; }
    public required IReadOnlyList<TotalCajaDto> PorMetodo { get; init; }
    public required IReadOnlyList<TotalCajaDto> PorCajero { get; init; }
    public required IReadOnlyList<OpcionCajero> Cajeros { get; init; }
    public required DateTime GeneradoEnUtc { get; init; }
    public required string GeneradoPor { get; init; }

    public int CantidadDocumentos => Ingresos.Count;
    public decimal TotalCobrado => Ingresos.Sum(i => i.Monto);
    public decimal TotalVentasContado => Ingresos.Where(i => i.Tipo == TipoIngresoCaja.VentaContado).Sum(i => i.Monto);
    public decimal TotalCobrosCuenta => Ingresos.Where(i => i.Tipo == TipoIngresoCaja.CobroCuenta).Sum(i => i.Monto);
    public decimal TotalNotas => Notas.Sum(n => n.Monto);
    public decimal TotalDevoluciones => Notas.Sum(n => n.Devolucion);
    /// <summary>Lo que debe quedar en caja: lo cobrado menos lo que se le devolvió al cliente.</summary>
    public decimal Neto => TotalCobrado - TotalDevoluciones;
}

public record OpcionCajero(int Id, string Nombre);

/// <summary>Lo que el cajero contó al cerrar el día y envía para aprobación.</summary>
public class CierreCajaViewModel
{
    [Required(ErrorMessage = "Indique el día que cuadra.")]
    [Display(Name = "Día")]
    public DateOnly Fecha { get; set; }

    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "El efectivo contado no puede ser negativo.")]
    [Display(Name = "Efectivo contado")]
    public decimal EfectivoDeclarado { get; set; }

    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "El total de vouchers no puede ser negativo.")]
    [Display(Name = "Vouchers de tarjeta")]
    public decimal TarjetaDeclarado { get; set; }

    [Range(typeof(decimal), "0", "999999999", ErrorMessage = "El total de transferencias no puede ser negativo.")]
    [Display(Name = "Transferencias")]
    public decimal TransferenciaDeclarado { get; set; }

    [StringLength(500, ErrorMessage = "La observación no puede exceder los 500 caracteres.")]
    [Display(Name = "Observación")]
    public string? Observacion { get; set; }
}

public record ResultadoCierreCaja(bool Exito, string Mensaje, int? CierreId = null);

public record CierreCajaDto
{
    public required int Id { get; init; }
    public required DateOnly Fecha { get; init; }
    public required int CajeroId { get; init; }
    public required string Cajero { get; init; }
    public required EstadoCierreCaja Estado { get; init; }
    public required decimal SistemaEfectivo { get; init; }
    public required decimal SistemaTarjeta { get; init; }
    public required decimal SistemaTransferencia { get; init; }
    public required decimal SistemaDevoluciones { get; init; }
    public required decimal EfectivoDeclarado { get; init; }
    public required decimal TarjetaDeclarado { get; init; }
    public required decimal TransferenciaDeclarado { get; init; }
    public string? Observacion { get; init; }
    public required DateTime FechaEnvio { get; init; }
    public int? RevisadoPorId { get; init; }
    public string? RevisadoPor { get; init; }
    public DateTime? FechaRevision { get; init; }
    public string? MotivoRechazo { get; init; }
    public bool PuedeAprobar { get; init; }

    /// <summary>Lo que debía quedar en caja según el sistema: lo cobrado menos lo devuelto al cliente.</summary>
    public decimal NetoSistema => SistemaEfectivo + SistemaTarjeta + SistemaTransferencia - SistemaDevoluciones;
    public decimal TotalDeclarado => EfectivoDeclarado + TarjetaDeclarado + TransferenciaDeclarado;
    /// <summary>Negativa si falta dinero; positiva si sobra.</summary>
    public decimal Diferencia => TotalDeclarado - NetoSistema;
}

// ------------------------------------------------------------------------------------------------------------
// Indicadores de facturación
// ------------------------------------------------------------------------------------------------------------

public record ClienteMorosoDto(int ClienteId, string Cliente, decimal SaldoVencido, int DiasMaximoAtraso, int Facturas);

public record IndicadoresFacturacionDto
{
    public required DateOnly InicioMes { get; init; }
    public required decimal FacturadoMes { get; init; }
    public required decimal NotasCreditoMes { get; init; }
    public decimal FacturadoNetoMes => FacturadoMes - NotasCreditoMes;
    public required int FacturasMes { get; init; }
    public required decimal CobradoMes { get; init; }
    public required decimal CxcAbierta { get; init; }
    public required decimal CxcVencida { get; init; }
    public decimal PorcentajeVencido => CxcAbierta == 0 ? 0m : CxcVencida / CxcAbierta;
    /// <summary>Días promedio de cobro (Days Sales Outstanding). Nulo si no hubo ventas a crédito en la ventana.</summary>
    public required decimal? Dso { get; init; }
    public required int DiasVentanaDso { get; init; }
    public required IReadOnlyList<ClienteMorosoDto> Morosos { get; init; }
}
