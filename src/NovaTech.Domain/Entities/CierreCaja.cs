using NovaTech.Domain.Enums;

namespace NovaTech.Domain.Entities;

/// <summary>
/// Cuadre de caja de un día que el cajero envía para aprobación. Guarda lo que el sistema registró al enviarlo y lo
/// que el cajero contó, para que quien lo aprueba vea la diferencia. Lo aprueba o lo rechaza otra persona.
/// </summary>
public class CierreCaja : BaseEntity
{
    public DateOnly Fecha { get; set; }
    public int CajeroId { get; set; }
    public Usuario Cajero { get; set; } = null!;

    public decimal SistemaEfectivo { get; set; }
    public decimal SistemaTarjeta { get; set; }
    public decimal SistemaTransferencia { get; set; }
    /// <summary>Lo devuelto al cliente con notas de crédito del día: sale de la caja.</summary>
    public decimal SistemaDevoluciones { get; set; }

    public decimal EfectivoDeclarado { get; set; }
    public decimal TarjetaDeclarado { get; set; }
    public decimal TransferenciaDeclarado { get; set; }
    public string? Observacion { get; set; }

    public EstadoCierreCaja Estado { get; set; } = EstadoCierreCaja.Pendiente;
    public DateTime FechaEnvio { get; set; } = DateTime.UtcNow;
    public int? RevisadoPorId { get; set; }
    public Usuario? RevisadoPor { get; set; }
    public DateTime? FechaRevision { get; set; }
    public string? MotivoRechazo { get; set; }
}
