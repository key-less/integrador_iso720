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
            .Select(u => new
            {
                u.PasswordHash,
                u.IntentosFallidos,
                u.BloqueadoHastaUtc,
                Usuario = new UsuarioAutenticadoDto(u.Id, u.NombreCompleto, u.Email, u.Rol.Nombre)
            })
            .FirstOrDefaultAsync();

        if (candidato is null)
        {
            _passwordHasher.VerifyPassword(_passwordHasher.HashSenuelo, password);
            return null;
        }

        var ahora = DateTime.UtcNow;
        if (candidato.BloqueadoHastaUtc is { } hasta && hasta > ahora)
        {
            // Cuenta bloqueada: se gasta el mismo tiempo de PBKDF2 y se responde igual que ante una clave
            // incorrecta, para que el bloqueo no sirva para descubrir qué cuentas existen.
            _passwordHasher.VerifyPassword(_passwordHasher.HashSenuelo, password);
            return null;
        }

        var id = candidato.Usuario.Id;
        if (!_passwordHasher.VerifyPassword(candidato.PasswordHash, password))
        {
            await RegistrarIntentoFallidoAsync(id, candidato.IntentosFallidos, ahora);
            return null;
        }

        if (candidato.IntentosFallidos > 0 || candidato.BloqueadoHastaUtc is not null)
        {
            await _context.Usuarios.Where(u => u.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IntentosFallidos, 0).SetProperty(u => u.BloqueadoHastaUtc, (DateTime?)null));
        }

        return candidato.Usuario;
    }

    private async Task RegistrarIntentoFallidoAsync(int id, int intentosPrevios, DateTime ahora)
    {
        if (intentosPrevios + 1 >= PoliticaBloqueo.MaximoIntentos)
        {
            var hasta = ahora + PoliticaBloqueo.Duracion;
            await _context.Usuarios.Where(u => u.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.IntentosFallidos, 0).SetProperty(u => u.BloqueadoHastaUtc, (DateTime?)hasta));
            return;
        }

        await _context.Usuarios.Where(u => u.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IntentosFallidos, u => u.IntentosFallidos + 1));
    }

    public async Task<bool> EstaBloqueadoAsync(string email)
    {
        var emailNormalizado = NormalizadorEmail.Normalizar(email);
        var ahora = DateTime.UtcNow;
        return await TodosLosUsuarios.AsNoTracking().AnyAsync(u => u.Email == emailNormalizado && u.BloqueadoHastaUtc > ahora);
    }

    public async Task<(bool Success, string Message)> DesbloquearAsync(int id)
    {
        var filas = await TodosLosUsuarios.Where(u => u.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IntentosFallidos, 0).SetProperty(u => u.BloqueadoHastaUtc, (DateTime?)null));

        return filas == 0 ? (false, "Usuario no encontrado.") : (true, "Cuenta desbloqueada.");
    }

    public async Task<(bool Success, string Message)> CambiarPasswordAsync(int id, string actual, string nueva)
    {
        if (!PasswordPolicy.Cumple(nueva)) return (false, PasswordPolicy.Mensaje);
        if (actual == nueva) return (false, "La contraseña nueva debe ser distinta de la actual.");

        var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == id);
        if (usuario == null) return (false, "Usuario no encontrado.");

        var ahora = DateTime.UtcNow;
        if (usuario.BloqueadoHastaUtc > ahora) return (false, "La cuenta está bloqueada temporalmente por intentos fallidos.");

        if (!_passwordHasher.VerifyPassword(usuario.PasswordHash, actual))
        {
            // Cuenta como intento fallido: una sesión robada no debe poder probar claves sin límite.
            await RegistrarIntentoFallidoAsync(id, usuario.IntentosFallidos, ahora);
            return (false, "La contraseña actual es incorrecta.");
        }

        AsignarPassword(usuario, nueva, ahora);
        await _context.SaveChangesAsync();
        return (true, "Contraseña actualizada.");
    }

    public async Task<(bool Success, string Message)> RestablecerPasswordAsync(int id, string nueva)
    {
        if (!PasswordPolicy.Cumple(nueva)) return (false, PasswordPolicy.Mensaje);

        var usuario = await TodosLosUsuarios.FirstOrDefaultAsync(u => u.Id == id);
        if (usuario == null) return (false, "Usuario no encontrado.");

        AsignarPassword(usuario, nueva, DateTime.UtcNow);
        await _context.SaveChangesAsync();
        return (true, "Contraseña restablecida. El usuario ya puede entrar con la clave nueva.");
    }

    private void AsignarPassword(Usuario usuario, string nueva, DateTime ahora)
    {
        usuario.PasswordHash = _passwordHasher.HashPassword(nueva);
        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHastaUtc = null;
        usuario.ModifiedAt = ahora;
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
