using NovaTech.Domain.Enums;

namespace NovaTech.Application.DTOs;

/// <summary>
/// Producto tal como lo ve un cliente externo de la API. No incluye el costo: es un dato interno
/// de la empresa (margen) que no debe salir por un canal pensado para terceros.
/// </summary>
public record ProductoConsultaDto(
    int Id,
    string CodigoSKU,
    string Nombre,
    string? Descripcion,
    string Categoria,
    decimal PrecioUnitario,
    int Stock,
    int StockMinimo,
    bool Activo);

/// <summary>Cliente con su situación de crédito calculada al momento de la consulta.</summary>
public record ClienteConsultaDto(
    int Id,
    TipoDocumento TipoDocumento,
    string NumeroDocumento,
    string NombreCompleto,
    string? RazonSocial,
    string Email,
    string Telefono,
    string? Direccion,
    decimal LimiteCredito,
    decimal SaldoPendiente,
    bool TieneCuentasVencidas,
    TipoEcf TipoComprobante)
{
    public decimal CreditoDisponible => Math.Max(0, LimiteCredito - SaldoPendiente);
}

public class ConsultaProductosApi
{
    public string? Busqueda { get; set; }
    public int? CategoriaId { get; set; }
    public FiltroExistencia Existencia { get; set; } = FiltroExistencia.Todas;
    public FiltroEstado Estado { get; set; } = FiltroEstado.Activos;
    public int Pagina { get; set; } = 1;
    public int TamanoPagina { get; set; } = ConsultaListado.TamanoPaginaPorDefecto;
}
