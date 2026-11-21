using NovaTech.Application.DTOs;

namespace NovaTech.Application.Interfaces;

/// <summary>
/// Consultas de solo lectura que necesita la API REST y que las pantallas MVC no exponen con la misma forma
/// (por ejemplo, el producto sin costo o el cliente con su crédito disponible). Las escrituras de la API
/// reutilizan los servicios de siempre (<see cref="IEmisionService"/>) para no duplicar reglas de negocio.
/// </summary>
public interface IConsultaApiService
{
    Task<ResultadoPaginado<ProductoConsultaDto>> ListarProductosAsync(ConsultaProductosApi consulta);
    Task<ProductoConsultaDto?> ObtenerProductoAsync(int id);
    Task<ResultadoPaginado<ClienteConsultaDto>> ListarClientesAsync(string? busqueda, int pagina, int tamanoPagina);
    Task<ClienteConsultaDto?> ObtenerClienteAsync(int id);

    /// <summary>Cliente de una venta. Solo debe llamarse después de verificar el alcance de la factura.</summary>
    Task<int?> ObtenerClienteDeVentaAsync(int ventaId);
}
