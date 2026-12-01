namespace NovaTech.Application.DTOs;

/// <summary>Por qué se rechazó el alta de un cliente o un producto. La API lo traduce a un código HTTP.</summary>
public enum MotivoRechazoCreacion
{
    Ninguno,

    /// <summary>Los datos no tienen el formato esperado (documento inválido, límite negativo...).</summary>
    Validacion,

    /// <summary>Ya existe un registro con el mismo documento, email o SKU (incluidos los inactivos).</summary>
    Duplicado,

    /// <summary>La categoría no existe o está inactiva.</summary>
    CategoriaNoDisponible,

    /// <summary>El precio de venta es menor que el costo.</summary>
    PrecioMenorQueCosto
}

/// <summary>Resultado de crear un registro: si se creó, su identificador; si no, el motivo.</summary>
public sealed record ResultadoCreacion(bool Exito, string Mensaje, int? Id = null, MotivoRechazoCreacion Motivo = MotivoRechazoCreacion.Ninguno)
{
    public static ResultadoCreacion Creado(int id, string mensaje) => new(true, mensaje, id);

    public static ResultadoCreacion Rechazado(MotivoRechazoCreacion motivo, string mensaje) => new(false, mensaje, Motivo: motivo);
}
