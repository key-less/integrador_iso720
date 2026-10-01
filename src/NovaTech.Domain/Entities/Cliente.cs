using NovaTech.Domain.Enums;

namespace NovaTech.Domain.Entities;

public class Cliente : BaseEntity
{
    public required string NumeroDocumento { get; set; }
    public TipoDocumento TipoDocumento { get; set; }
    public required string NombreCompleto { get; set; }
    public string? RazonSocial { get; set; }
    public required string Email { get; set; }
    public required string Telefono { get; set; }
    public string? Direccion { get; set; }
    public decimal LimiteCredito { get; set; }
    public byte[] RowVersion { get; set; } = [];

    public ICollection<Venta> Ventas { get; set; } = new HashSet<Venta>();
    public ICollection<CuentaPorCobrar> CuentasPorCobrar { get; set; } = new HashSet<CuentaPorCobrar>();
}
