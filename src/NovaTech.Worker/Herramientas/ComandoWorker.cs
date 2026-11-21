namespace NovaTech.Worker.Herramientas;

public enum TipoComando
{
    /// <summary>Modo normal: el Worker se queda escuchando la cola.</summary>
    Consumir,
    /// <summary>Vuelve a publicar un evento ya publicado, con el mismo <c>MessageId</c>, para demostrar la idempotencia.</summary>
    PublicarDuplicado,
    /// <summary>Publica un mensaje corrupto para demostrar la DLQ.</summary>
    PublicarPoison,
    Ayuda
}

/// <summary>Comando de línea de órdenes ya interpretado y los argumentos que quedan para el host.</summary>
public sealed record ComandoWorker(TipoComando Tipo, Guid? EventoId, string[] ArgumentosHost, string? Error = null)
{
    public const string OpcionDuplicado = "--publicar-duplicado";
    public const string OpcionPoison = "--publicar-poison";
    public const string OpcionAyuda = "--ayuda";

    public const string TextoAyuda = """
        NovaTech.Worker: consumidor del evento VentaRealizada.

          dotnet run                                  escucha novatech.auditoria.ventas (modo normal)
          dotnet run -- --publicar-duplicado [id]     republica el evento <id> (o el último publicado) con el mismo MessageId
          dotnet run -- --publicar-poison             publica un mensaje con JSON roto (termina en la DLQ)
          dotnet run -- --Worker:SimularFallo=transitorio   fuerza errores transitorios (reintentos y luego DLQ)
          dotnet run -- --Worker:SimularFallo=poison        trata todo mensaje como ilegible (DLQ directa)
        """;

    /// <summary>
    /// Separa los comandos propios de los argumentos de configuración (<c>--Seccion:Clave=valor</c>), que siguen
    /// llegando al host. Así un comando de demostración no se confunde con una clave de configuración.
    /// </summary>
    public static ComandoWorker Interpretar(string[] args)
    {
        var restantes = new List<string>();
        var tipo = TipoComando.Consumir;
        Guid? eventoId = null;

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            if (Es(arg, OpcionDuplicado))
            {
                tipo = TipoComando.PublicarDuplicado;
                if (i + 1 < args.Length && !args[i + 1].StartsWith('-'))
                {
                    if (!Guid.TryParse(args[i + 1], out var id))
                    {
                        return new ComandoWorker(TipoComando.Ayuda, null, [], $"'{args[i + 1]}' no es un identificador de evento (Guid) válido.");
                    }
                    eventoId = id;
                    i++;
                }
            }
            else if (Es(arg, OpcionPoison))
            {
                tipo = TipoComando.PublicarPoison;
            }
            else if (Es(arg, OpcionAyuda) || Es(arg, "--help") || Es(arg, "-h"))
            {
                tipo = TipoComando.Ayuda;
            }
            else
            {
                restantes.Add(arg);
            }
        }

        return new ComandoWorker(tipo, eventoId, restantes.ToArray());
    }

    private static bool Es(string arg, string opcion) => string.Equals(arg, opcion, StringComparison.OrdinalIgnoreCase);
}
