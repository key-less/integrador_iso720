using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NovaTech.Worker;
using NovaTech.Worker.Consumo;
using NovaTech.Worker.Herramientas;

// NovaTech.Worker: proceso aparte de la Web que consume VentaRealizada desde RabbitMQ (ver README.md).
var comando = ComandoWorker.Interpretar(args);
if (comando.Error is not null)
{
    Console.Error.WriteLine(comando.Error);
    Console.Error.WriteLine(ComandoWorker.TextoAyuda);
    return 2;
}
if (comando.Tipo == TipoComando.Ayuda)
{
    Console.WriteLine(ComandoWorker.TextoAyuda);
    return 0;
}

var builder = Host.CreateApplicationBuilder(comando.ArgumentosHost);
builder.Services.AgregarWorkerNovaTech(builder.Configuration, builder.Environment.ContentRootPath);

if (comando.Tipo == TipoComando.Consumir)
{
    builder.Services.AddHostedService<ConsumidorVentasRabbitMq>();
    using var host = builder.Build();
    await host.RunAsync();
    return 0;
}

// Herramientas de demostración: publican un mensaje y terminan, sin consumir.
using (var herramientas = builder.Build())
{
    await using var scope = herramientas.Services.CreateAsyncScope();
    try
    {
        var resultado = await scope.ServiceProvider.GetRequiredService<HerramientaDemo>().EjecutarAsync(comando);
        (resultado.CodigoSalida == 0 ? Console.Out : Console.Error).WriteLine(resultado.Mensaje);
        return resultado.CodigoSalida;
    }
    catch (Exception e)
    {
        Console.Error.WriteLine($"No se pudo publicar: {e.GetType().Name}: {e.Message}");
        Console.Error.WriteLine("¿Está arriba RabbitMQ? Ejecute 'docker compose up -d' en la raíz del repositorio.");
        return 1;
    }
}
