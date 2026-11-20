using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NovaTech.Application.Interfaces;
using NovaTech.Application.Validation;
using NovaTech.Domain.Constants;
using NovaTech.Domain.Entities;
using NovaTech.Infrastructure.Data;

namespace NovaTech.Application.Seed;

public sealed class AdminSeeder
{
    private const string NombreAdministrador = "Administrador del Sistema";

    private readonly ApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ILogger<AdminSeeder> _logger;

    public AdminSeeder(ApplicationDbContext context, IPasswordHasher passwordHasher, ILogger<AdminSeeder> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _logger = logger;
    }

    public async Task SeedAsync(AdminSeedOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.AdminEmail) || string.IsNullOrWhiteSpace(options.AdminPassword))
        {
            _logger.LogWarning(
                "Usuario administrador inicial no creado: configure {EmailKey} y {PasswordKey} (appsettings.Development.json o dotnet user-secrets en NovaTech.Web).",
                $"{AdminSeedOptions.Seccion}:{nameof(AdminSeedOptions.AdminEmail)}",
                $"{AdminSeedOptions.Seccion}:{nameof(AdminSeedOptions.AdminPassword)}");
            return;
        }

        var email = NormalizadorEmail.Normalizar(options.AdminEmail);

        if (!new EmailAddressAttribute().IsValid(email))
        {
            throw new InvalidOperationException($"{AdminSeedOptions.Seccion}:{nameof(AdminSeedOptions.AdminEmail)} no es un email válido.");
        }

        if (!PasswordPolicy.Cumple(options.AdminPassword))
        {
            throw new InvalidOperationException($"{AdminSeedOptions.Seccion}:{nameof(AdminSeedOptions.AdminPassword)} no cumple la política de contraseñas. {PasswordPolicy.Mensaje}.");
        }

        if (await _context.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Email == email))
        {
            return;
        }

        var rolAdministrador = await _context.Roles.IgnoreQueryFilters().SingleAsync(r => r.Nombre == RolesSistema.Administrador);

        _context.Usuarios.Add(new Usuario
        {
            RolId = rolAdministrador.Id,
            NombreCompleto = NombreAdministrador,
            Email = email,
            PasswordHash = _passwordHasher.HashPassword(options.AdminPassword),
            CreatedBy = "Seed"
        });
        await _context.SaveChangesAsync();

        _logger.LogInformation("Usuario administrador inicial creado: {Email}", email);
    }
}
