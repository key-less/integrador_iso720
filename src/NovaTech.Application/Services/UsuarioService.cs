using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class UsuarioService : IUsuarioService
{
    private readonly ApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;

    public UsuarioService(ApplicationDbContext context, IPasswordHasher passwordHasher)
    {
        _context = context;
        _passwordHasher = passwordHasher;
    }

    private IQueryable<Usuario> TodosLosUsuarios => _context.Usuarios.IgnoreQueryFilters();

    private IQueryable<Usuario> UsuariosConAcceso => _context.Usuarios.AsNoTracking().Where(u => u.IsActive && u.Rol.IsActive);

    public async Task<ResultadoPaginado<UsuarioListItemDto>> ListarAsync(ConsultaListado consulta)
    {
        var query = TodosLosUsuarios.AsNoTracking();

        if (consulta.TerminoNormalizado is { } termino)
        {
            query = query.Where(u => u.NombreCompleto.ToLower().Contains(termino)
                                     || u.Email.ToLower().Contains(termino)
                                     || u.Rol.Nombre.ToLower().Contains(termino));
        }

        return await query
            .FiltrarPorEstado(consulta.Estado)
            .OrderBy(u => u.NombreCompleto)
            .ThenBy(u => u.Id)
            .Select(u => new UsuarioListItemDto(
                u.Id,
                u.NombreCompleto,
                u.Email,
                u.Telefono,
                u.Rol != null ? u.Rol.Nombre : "Sin Rol",
                u.IsActive
            ))
            .PaginarAsync(consulta.Pagina, consulta.TamanoPagina);
    }

    public async Task<UsuarioDetalleDto?> GetDetalleAsync(int id)
    {
        return await TodosLosUsuarios
            .AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new UsuarioDetalleDto(
                u.Id,
                u.NombreCompleto,
                u.Email,
                u.Telefono,
                u.Rol.Nombre,
                u.IsActive,
                u.CreatedAt,
                u.ModifiedAt
            ))
            .FirstOrDefaultAsync();
    }

    public async Task<UsuarioEditViewModel?> GetByIdAsync(int id)
    {
        var usuario = await TodosLosUsuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (usuario == null) return null;

        return new UsuarioEditViewModel
        {
            Id = usuario.Id,
            RowVersion = usuario.RowVersion,
            NombreCompleto = usuario.NombreCompleto,
            Email = usuario.Email,
            Telefono = usuario.Telefono,
            RolId = usuario.RolId
        };
    }

    public async Task<(bool Success, string Message)> CreateAsync(UsuarioCreateViewModel model)
    {
        if (!PasswordPolicy.Cumple(model.Password))
        {
            return (false, PasswordPolicy.Mensaje);
        }

        var email = NormalizadorEmail.Normalizar(model.Email);
        if (await TodosLosUsuarios.AnyAsync(u => u.Email == email))
        {
            return (false, "Ya existe un usuario con este email.");
        }

        var usuario = new Usuario
        {
            NombreCompleto = model.NombreCompleto,
            Email = email,
            Telefono = model.Telefono,
            RolId = model.RolId,
            PasswordHash = _passwordHasher.HashPassword(model.Password),
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "System"
        };

        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();

        return (true, "Usuario creado exitosamente.");
    }

    public async Task<(bool Success, string Message)> UpdateAsync(int id, UsuarioEditViewModel model)
    {
        var usuario = await TodosLosUsuarios.Include(u => u.Rol).FirstOrDefaultAsync(u => u.Id == id);
        if (usuario == null) return (false, "Usuario no encontrado.");

        var email = NormalizadorEmail.Normalizar(model.Email);
        if (await TodosLosUsuarios.AnyAsync(u => u.Email == email && u.Id != id))
        {
            return (false, "Ya existe otro usuario con este email.");
        }

        if (usuario.RolId != model.RolId && await EsUltimoAdministradorActivoAsync(usuario))
        {
            return (false, MensajesNegocio.UltimoAdministradorCambioRol);
        }

        usuario.NombreCompleto = model.NombreCompleto;
        usuario.Email = email;
        usuario.Telefono = model.Telefono;
        usuario.RolId = model.RolId;
        usuario.ModifiedAt = DateTime.UtcNow;
        usuario.ModifiedBy = "System";

        if (!await _context.GuardarSiVersionCoincideAsync(usuario, x => x.RowVersion, model.RowVersion))
        {
            return (false, MensajesNegocio.ConflictoConcurrencia);
        }

        return (true, "Usuario actualizado exitosamente.");
    }

    public async Task<(bool Success, string Message)> ToggleStatusAsync(int id)
    {
        var usuario = await TodosLosUsuarios.Include(u => u.Rol).FirstOrDefaultAsync(u => u.Id == id);
        if (usuario == null) return (false, "Usuario no encontrado.");

        if (await EsUltimoAdministradorActivoAsync(usuario))
        {
            return (false, MensajesNegocio.UltimoAdministradorDesactivacion);
        }

        usuario.IsActive = !usuario.IsActive;
        usuario.ModifiedAt = DateTime.UtcNow;
        usuario.ModifiedBy = "System";

        await _context.SaveChangesAsync();

        var status = usuario.IsActive ? "activado" : "desactivado";
        return (true, $"Usuario {status} exitosamente.");
    }

    public async Task<UsuarioAutenticadoDto?> AutenticarAsync(string email, string password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password)) return null;

        var emailNormalizado = NormalizadorEmail.Normalizar(email);
        var candidato = await UsuariosConAcceso
            .Where(u => u.Email == emailNormalizado)
            .Select(u => new { u.PasswordHash, Usuario = new UsuarioAutenticadoDto(u.Id, u.NombreCompleto, u.Email, u.Rol.Nombre) })
            .FirstOrDefaultAsync();

        if (candidato is null)
        {
            _passwordHasher.VerifyPassword(_passwordHasher.HashSenuelo, password);
            return null;
        }

        return _passwordHasher.VerifyPassword(candidato.PasswordHash, password) ? candidato.Usuario : null;
    }

    public async Task<UsuarioAutenticadoDto?> ObtenerSesionActivaAsync(int id) =>
        await UsuariosConAcceso
            .Where(u => u.Id == id)
            .Select(u => new UsuarioAutenticadoDto(u.Id, u.NombreCompleto, u.Email, u.Rol.Nombre))
            .FirstOrDefaultAsync();

    private async Task<bool> EsUltimoAdministradorActivoAsync(Usuario usuario)
    {
        if (!usuario.IsActive || usuario.Rol.Nombre != RolesSistema.Administrador) return false;

        return !await TodosLosUsuarios.AnyAsync(u => u.Id != usuario.Id && u.IsActive && u.RolId == usuario.RolId);
    }
}
