using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using NovaTech.Domain.Constants;

namespace NovaTech.Web.Security;

/// <summary>Requisito de autorización: el usuario debe tener, por alguno de sus roles, el permiso indicado.</summary>
public sealed class PermisoRequirement : IAuthorizationRequirement
{
    public PermisoRequirement(string permiso)
    {
        Permiso = permiso;
    }

    public string Permiso { get; }
}

/// <summary>
/// Evalúa el permiso contra <see cref="MatrizPermisos"/>. Si el usuario no está autenticado o su rol no
/// concede el permiso, el requisito simplemente no se satisface (denegar por defecto).
/// </summary>
public sealed class PermisoHandler : AuthorizationHandler<PermisoRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermisoRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated == true
            && MatrizPermisos.Tiene(context.User.FindAll(ClaimTypes.Role).Select(c => c.Value), requirement.Permiso))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

public static class AutorizacionExtensions
{
    /// <summary>Registra una política por cada permiso del catálogo; el nombre de la política es el del permiso.</summary>
    public static AuthorizationBuilder AddPoliticasDePermisos(this AuthorizationBuilder builder)
    {
        foreach (var permiso in Permisos.Todos)
        {
            builder.AddPolicy(permiso, policy => policy.AddRequirements(new PermisoRequirement(permiso)));
        }

        return builder;
    }

    /// <summary>Para mostrar u ocultar elementos de la interfaz. No sustituye a <c>[Authorize]</c> en el servidor.</summary>
    public static bool TienePermiso(this ClaimsPrincipal usuario, string permiso) =>
        usuario.Identity?.IsAuthenticated == true
        && MatrizPermisos.Tiene(usuario.FindAll(ClaimTypes.Role).Select(c => c.Value), permiso);
}
