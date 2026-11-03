namespace NovaTech.Domain.Abstractions;

/// <summary>
/// Identidad del usuario que ejecuta la operación en curso. La implementa la capa Web a partir de la
/// sesión; el DbContext la usa para completar CreatedBy/ModifiedBy sin que cada servicio lo repita.
/// </summary>
public interface IUsuarioActual
{
    int? Id { get; }
    string? Nombre { get; }
    string? Rol { get; }
    string? DireccionIp { get; }
}
