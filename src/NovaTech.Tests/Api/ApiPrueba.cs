using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using NovaTech.Application.Interfaces;
using NovaTech.Domain.Entities;
using NovaTech.Domain.Enums;
using NovaTech.Tests.Integracion;
using NovaTech.Web.Security;

namespace NovaTech.Tests.Api;

/// <summary>
/// Ayudas para las pruebas de la API REST. Los tokens de las pruebas que no son de login se emiten con el mismo
/// <see cref="JwtEmisorTokens"/> que usa el endpoint (tras autenticar con <see cref="IUsuarioService"/>), porque
/// <c>POST /api/auth/token</c> tiene un límite de 5 solicitudes por minuto que compartirían todas las pruebas de la clase.
/// El login HTTP real se prueba aparte, en <see cref="AutenticacionApiTests"/>.
/// </summary>
public static class ApiPrueba
{
    public const string RolAlmacen = "Almacen";
    public const string RolFacturacion = "Facturacion";
    public const string TipoProblema = "application/problem+json";

    public static async Task<string> TokenAsync(this NovaTechWebFactory factory, string email, DateTime? ahoraUtc = null)
    {
        using var scope = factory.Services.CreateScope();
        var usuario = await scope.ServiceProvider.GetRequiredService<IUsuarioService>().AutenticarAsync(email, NovaTechWebFactory.Password);
        usuario.Should().NotBeNull($"el usuario {email} debe poder autenticarse");
        return scope.ServiceProvider.GetRequiredService<JwtEmisorTokens>().Emitir(usuario!, ahoraUtc).AccessToken;
    }

    /// <summary>Cliente HTTPS sin cookies de sesión que envía el token en el encabezado Authorization.</summary>
    public static async Task<HttpClient> ClienteApiAsync(this NovaTechWebFactory factory, string email)
    {
        var cliente = factory.CrearCliente();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await factory.TokenAsync(email));
        return cliente;
    }

    public static HttpClient ConToken(this NovaTechWebFactory factory, string token)
    {
        var cliente = factory.CrearCliente();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    public static async Task<int> IdUsuarioAsync(this NovaTechWebFactory factory, string email) =>
        await factory.EnContextoAsync(ctx => Task.FromResult(ctx.Usuarios.Single(u => u.Email == email).Id));

    /// <summary>Crea (una sola vez por fábrica) un rol con un usuario. Devuelve el email.</summary>
    public static async Task<string> UsuarioConRolAsync(this NovaTechWebFactory factory, string rol)
    {
        var email = $"{rol.ToLowerInvariant()}.api@test.com";
        var existe = await factory.EnContextoAsync(ctx => Task.FromResult(ctx.Usuarios.Any(u => u.Email == email)));
        if (!existe) await factory.AgregarRolConUsuarioAsync(rol, email);
        return email;
    }

    public sealed record Datos(int ClienteId, int ProductoId, int ProductoSinStockId, int ClienteSinCreditoId, decimal Precio);

    /// <summary>Cliente con RNC (recibe E31) y crédito, otro sin crédito, un producto con existencia y otro sin ella.</summary>
    public static Task<Datos> SembrarAsync(this NovaTechWebFactory factory, string sufijo, int stock = 20, decimal limiteCredito = 50_000m, decimal precio = 1_000m) =>
        factory.EnContextoAsync(async ctx =>
        {
            var categoria = new Categoria { Nombre = "Cat API " + sufijo };
            var producto = new Producto
            {
                Categoria = categoria,
                CodigoSKU = "API-" + sufijo,
                Nombre = "Producto API " + sufijo,
                Descripcion = "Descripción " + sufijo,
                PrecioUnitario = precio,
                CostoUnitario = precio * 0.6m,
                StockMinimo = 2,
                Inventario = new Inventario { CantidadStock = stock }
            };
            var agotado = new Producto
            {
                Categoria = categoria,
                CodigoSKU = "AGO-" + sufijo,
                Nombre = "Agotado API " + sufijo,
                PrecioUnitario = precio,
                CostoUnitario = precio * 0.6m,
                Inventario = new Inventario { CantidadStock = 0 }
            };
            var empresa = new Cliente
            {
                NumeroDocumento = RncDePrueba(),
                TipoDocumento = TipoDocumento.RNC,
                NombreCompleto = "Empresa API " + sufijo,
                RazonSocial = "Empresa API " + sufijo + ", SRL",
                Email = sufijo + "@empresa-api.com",
                Telefono = "809-555-0100",
                LimiteCredito = limiteCredito
            };
            var sinCredito = new Cliente
            {
                NumeroDocumento = "PA" + sufijo,
                TipoDocumento = TipoDocumento.Pasaporte,
                NombreCompleto = "Consumidor API " + sufijo,
                Email = sufijo + "@consumidor-api.com",
                Telefono = "809-555-0101",
                LimiteCredito = 0m
            };
            ctx.AddRange(producto, agotado, empresa, sinCredito);
            await ctx.SaveChangesAsync();
            return new Datos(empresa.Id, producto.Id, agotado.Id, sinCredito.Id, precio);
        });

    private static int _consecutivo;

    /// <summary>RNC de 9 dígitos distinto en cada siembra (el documento del cliente es único).</summary>
    private static string RncDePrueba() => "1" + Interlocked.Increment(ref _consecutivo).ToString("D8", System.Globalization.CultureInfo.InvariantCulture);

    public static object Venta(Guid clave, int clienteId, string metodoPago, params (int ProductoId, int Cantidad, decimal Descuento)[] lineas) => new
    {
        claveOperacion = clave,
        clienteId,
        metodoPago,
        diasCredito = 30,
        lineas = lineas.Select(l => new { productoId = l.ProductoId, cantidad = l.Cantidad, descuentoPorcentaje = l.Descuento }).ToArray()
    };

    public static Task<HttpResponseMessage> PostVentaAsync(this HttpClient cliente, object venta) => cliente.PostAsJsonAsync("/api/ventas", venta);

    public static async Task<JsonNode> JsonAsync(this HttpResponseMessage respuesta) =>
        JsonNode.Parse(await respuesta.Content.ReadAsStringAsync())!;

    /// <summary>Verifica que la respuesta sea un ProblemDetails en español con el estado indicado; devuelve el cuerpo.</summary>
    public static async Task<JsonNode> DebeSerProblemaAsync(this HttpResponseMessage respuesta, HttpStatusCode status, string? codigo = null)
    {
        var cuerpo = await respuesta.Content.ReadAsStringAsync();
        respuesta.StatusCode.Should().Be(status, cuerpo);
        respuesta.Content.Headers.ContentType?.MediaType.Should().Be(TipoProblema);

        var json = JsonNode.Parse(cuerpo)!;
        json["status"]!.GetValue<int>().Should().Be((int)status);
        json["title"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();
        json["traceId"]!.GetValue<string>().Should().NotBeNullOrWhiteSpace();
        if (codigo is not null) json["codigo"]!.GetValue<string>().Should().Be(codigo);
        return json;
    }

    public static Task<int> ContarVentasAsync(this NovaTechWebFactory factory, Guid clave) =>
        factory.EnContextoAsync(ctx => Task.FromResult(ctx.Ventas.Count(v => v.ClaveOperacion == clave)));

    public static Task<int> ContarFacturasDeClienteAsync(this NovaTechWebFactory factory, int clienteId) =>
        factory.EnContextoAsync(ctx => Task.FromResult(ctx.Facturas.Count(f => f.Venta.ClienteId == clienteId)));

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Envía la venta (queda pendiente de autorización). Devuelve su id.</summary>
    public static async Task<int> SolicitarAsync(this HttpClient cliente, object venta)
    {
        var respuesta = await cliente.PostVentaAsync(venta);
        respuesta.StatusCode.Should().Be(HttpStatusCode.Accepted, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.JsonAsync())["ventaId"]!.GetValue<int>();
    }

    /// <summary>Autoriza la venta en nombre de <paramref name="autorizador"/>. Devuelve el id de la factura emitida.</summary>
    public static async Task<int> AutorizarAsync(this HttpClient autorizador, int ventaId)
    {
        var respuesta = await autorizador.PostAsync($"/api/ventas/{ventaId}/autorizar", null);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.JsonAsync())["facturaId"]!.GetValue<int>();
    }

    /// <summary>
    /// Venta completa por la API: <paramref name="cliente"/> la envía y otra persona la autoriza (el Supervisor, o el
    /// Administrador cuando quien vende es el Supervisor). Devuelve el id de la factura.
    /// </summary>
    public static async Task<int> VenderAsync(this HttpClient cliente, NovaTechWebFactory factory, Datos datos, int cantidad = 1,
        string metodoPago = nameof(MetodoPago.Efectivo), string autorizaEmail = NovaTechWebFactory.SupervisorEmail)
    {
        var ventaId = await cliente.SolicitarAsync(Venta(Guid.NewGuid(), datos.ClienteId, metodoPago, (datos.ProductoId, cantidad, 0m)));
        return await (await factory.ClienteApiAsync(autorizaEmail)).AutorizarAsync(ventaId);
    }
}
