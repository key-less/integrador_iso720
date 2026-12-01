using Microsoft.EntityFrameworkCore;
using NovaTech.Application.DTOs;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Services;

public class ClienteService : IClienteService
{
    private const string TipoDocumentoObligatorio = "El tipo de documento es obligatorio.";

    private readonly ApplicationDbContext _context;

    public ClienteService(ApplicationDbContext context)
    {
        _context = context;
    }

    private IQueryable<Cliente> TodosLosClientes => _context.Clientes.IgnoreQueryFilters();

    public async Task<ResultadoPaginado<ClienteListItemDto>> ListarAsync(ConsultaListado consulta)
    {
        var query = TodosLosClientes.AsNoTracking();

        if (consulta.TerminoNormalizado is { } termino)
        {
            query = query.Where(c => c.NumeroDocumento.ToLower().Contains(termino)
                                     || c.NombreCompleto.ToLower().Contains(termino)
                                     || (c.RazonSocial != null && c.RazonSocial.ToLower().Contains(termino))
                                     || c.Email.ToLower().Contains(termino));
        }

        return await query
            .FiltrarPorEstado(consulta.Estado)
            .OrderBy(c => c.NombreCompleto)
            .ThenBy(c => c.Id)
            .Select(c => new ClienteListItemDto(
                c.Id,
                c.NumeroDocumento,
                c.TipoDocumento,
                c.NombreCompleto,
                c.RazonSocial,
                c.Email,
                c.Telefono,
                c.LimiteCredito,
                c.IsActive
            ))
            .PaginarAsync(consulta.Pagina, consulta.TamanoPagina);
    }

    public async Task<ClienteEditViewModel?> GetByIdAsync(int id)
    {
        var cliente = await TodosLosClientes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id);
        if (cliente == null) return null;

        return new ClienteEditViewModel
        {
            Id = cliente.Id,
            RowVersion = cliente.RowVersion,
            TipoDocumento = cliente.TipoDocumento,
            NumeroDocumento = cliente.NumeroDocumento,
            NombreCompleto = cliente.NombreCompleto,
            RazonSocial = cliente.RazonSocial,
            Email = cliente.Email,
            Telefono = cliente.Telefono,
            Direccion = cliente.Direccion,
            LimiteCredito = cliente.LimiteCredito
        };
    }

    public async Task<(bool Success, string Message)> CreateAsync(ClienteCreateViewModel model)
    {
        var resultado = await CrearAsync(model);
        return (resultado.Exito, resultado.Mensaje);
    }

    public async Task<ResultadoCreacion> CrearAsync(ClienteCreateViewModel model)
    {
        if (model.TipoDocumento is not { } tipoDocumento)
        {
            return ResultadoCreacion.Rechazado(MotivoRechazoCreacion.Validacion, TipoDocumentoObligatorio);
        }

        var errorDocumento = DocumentoIdentidadValidator.Validar(tipoDocumento, model.NumeroDocumento);
        if (errorDocumento is not null)
        {
            return ResultadoCreacion.Rechazado(MotivoRechazoCreacion.Validacion, errorDocumento);
        }

        if (model.LimiteCredito < 0)
        {
            return ResultadoCreacion.Rechazado(MotivoRechazoCreacion.Validacion, MensajesNegocio.LimiteCreditoNegativo);
        }

        if (await TodosLosClientes.AnyAsync(c => c.NumeroDocumento == model.NumeroDocumento))
        {
            return ResultadoCreacion.Rechazado(MotivoRechazoCreacion.Duplicado, MensajesNegocio.DocumentoDuplicado);
        }

        if (await TodosLosClientes.AnyAsync(c => c.Email == model.Email))
        {
            return ResultadoCreacion.Rechazado(MotivoRechazoCreacion.Duplicado, "Ya existe un cliente con este email.");
        }

        var cliente = new Cliente
        {
            TipoDocumento = tipoDocumento,
            NumeroDocumento = model.NumeroDocumento,
            NombreCompleto = model.NombreCompleto,
            RazonSocial = model.RazonSocial,
            Email = model.Email,
            Telefono = model.Telefono,
            Direccion = model.Direccion,
            LimiteCredito = model.LimiteCredito,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = "System"
        };

        _context.Clientes.Add(cliente);
        await _context.SaveChangesAsync();

        return ResultadoCreacion.Creado(cliente.Id, "Cliente creado exitosamente.");
    }

    public async Task<(bool Success, string Message)> UpdateAsync(int id, ClienteEditViewModel model)
    {
        if (model.TipoDocumento is not { } tipoDocumento)
        {
            return (false, TipoDocumentoObligatorio);
        }

        if (model.LimiteCredito < 0)
        {
            return (false, MensajesNegocio.LimiteCreditoNegativo);
        }

        var cliente = await TodosLosClientes.FirstOrDefaultAsync(c => c.Id == id);
        if (cliente == null) return (false, "Cliente no encontrado.");

        if (cliente.NumeroDocumento != model.NumeroDocumento)
        {
            return (false, "No se permite cambiar el número de documento.");
        }

        var errorDocumento = DocumentoIdentidadValidator.Validar(tipoDocumento, model.NumeroDocumento);
        if (errorDocumento is not null)
        {
            return (false, errorDocumento);
        }

        if (await TodosLosClientes.AnyAsync(c => c.Email == model.Email && c.Id != id))
        {
            return (false, "Ya existe otro cliente con este email.");
        }

        cliente.TipoDocumento = tipoDocumento;
        cliente.NombreCompleto = model.NombreCompleto;
        cliente.RazonSocial = model.RazonSocial;
        cliente.Email = model.Email;
        cliente.Telefono = model.Telefono;
        cliente.Direccion = model.Direccion;
        cliente.LimiteCredito = model.LimiteCredito;
        cliente.ModifiedAt = DateTime.UtcNow;
        cliente.ModifiedBy = "System";

        if (!await _context.GuardarSiVersionCoincideAsync(cliente, x => x.RowVersion, model.RowVersion))
        {
            return (false, MensajesNegocio.ConflictoConcurrencia);
        }

        return (true, "Cliente actualizado exitosamente.");
    }

    public async Task<(bool Success, string Message)> ToggleStatusAsync(int id)
    {
        var cliente = await TodosLosClientes.FirstOrDefaultAsync(c => c.Id == id);
        if (cliente == null) return (false, "Cliente no encontrado.");

        cliente.IsActive = !cliente.IsActive;
        cliente.ModifiedAt = DateTime.UtcNow;
        cliente.ModifiedBy = "System";

        await _context.SaveChangesAsync();

        var status = cliente.IsActive ? "activado" : "desactivado";
        return (true, $"Cliente {status} exitosamente.");
    }
}
