using NovaTech.Application.Interfaces;
using NovaTech.Domain.Abstractions;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class AuditoriaService : IAuditoriaService
{
    private readonly ApplicationDbContext _context;
    private readonly IUsuarioActual _usuario;

    public AuditoriaService(ApplicationDbContext context, IUsuarioActual usuario)
    {
        _context = context;
        _usuario = usuario;
    }

    public async Task RegistrarAsync(string accion, string entidad, string? entidadId, string? detalle)
    {
        _context.RegistrosAuditoria.Add(Crear(_usuario, accion, entidad, entidadId, detalle));
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Crea el registro sin guardarlo, para que el llamador lo incluya en su propia transacción
    /// (la auditoría de una venta debe confirmarse o revertirse junto con la venta).
    /// </summary>
    internal static RegistroAuditoria Crear(IUsuarioActual usuario, string accion, string entidad, string? entidadId, string? detalle) => new()
    {
        UsuarioId = usuario.Id,
        UsuarioNombre = usuario.Nombre,
        DireccionIp = usuario.DireccionIp,
        Accion = accion,
        Entidad = entidad,
        EntidadId = entidadId,
        Detalle = detalle is { Length: > 1000 } ? detalle[..1000] : detalle
    };
}
