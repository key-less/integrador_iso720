namespace NovaTech.Worker.Correo;

/// <summary>Destino de los correos simulados. Separado para poder forzar un fallo de E/S en las pruebas.</summary>
public interface IEscritorCorreos
{
    /// <summary>Guarda el .eml y devuelve el nombre del archivo (relativo a la carpeta de correos).</summary>
    Task<string> GuardarAsync(string nombreArchivo, string contenidoEml, CancellationToken cancellationToken = default);
}

/// <summary>Escribe los .eml en una carpeta del disco.</summary>
public sealed class EscritorCorreosEml : IEscritorCorreos
{
    private readonly string _carpeta;

    public EscritorCorreosEml(string carpetaAbsoluta)
    {
        _carpeta = carpetaAbsoluta;
    }

    public string Carpeta => _carpeta;

    public async Task<string> GuardarAsync(string nombreArchivo, string contenidoEml, CancellationToken cancellationToken = default)
    {
        // Solo un nombre de archivo: nunca una ruta que pueda salirse de la carpeta.
        var nombre = Path.GetFileName(nombreArchivo);
        Directory.CreateDirectory(_carpeta);
        var destino = Path.Combine(_carpeta, nombre);

        // Primero a un temporal y luego se mueve: un lector nunca ve un .eml a medio escribir. El nombre es
        // determinista (depende del evento), así que un reintento sobrescribe el mismo archivo y no deja copias.
        var temporal = destino + ".tmp";
        await File.WriteAllTextAsync(temporal, contenidoEml, new System.Text.UTF8Encoding(false), cancellationToken);
        File.Move(temporal, destino, overwrite: true);
        return nombre;
    }
}
