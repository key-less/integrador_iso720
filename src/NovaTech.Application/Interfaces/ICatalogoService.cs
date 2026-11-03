namespace NovaTech.Application.Interfaces;

public record OpcionCatalogo(int Id, string Texto);

/// <summary>Listas desplegables para los filtros de ventas, facturas y reportes. Incluye inactivos: el historial los referencia.</summary>
public interface ICatalogoService
{
    Task<IReadOnlyList<OpcionCatalogo>> ClientesAsync();
    Task<IReadOnlyList<OpcionCatalogo>> ProductosAsync();
    Task<IReadOnlyList<OpcionCatalogo>> CategoriasAsync();
    Task<IReadOnlyList<OpcionCatalogo>> VendedoresAsync();
}
