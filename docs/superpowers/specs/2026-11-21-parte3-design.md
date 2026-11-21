# Diseño: Parte 3, servicios web, mensajería e integración final (NovaTech v3.0)

Fecha: 2026-11-21 · Rama base: `feature/parte3` (v2.5, 515 pruebas verdes) · Estado: aprobado por el usuario

Este documento es el **contrato compartido** entre los equipos de trabajo. Cada stream trabaja en su propia
rama (`parte3/<stream>`) y en su propio worktree. Lo que está aquí no se cambia sin avisar en el reporte final
del stream: la API, el evento, los nombres de permisos y la propiedad de cada archivo.

Requisitos del profesor (Parte 3, Unidades VII y VIII), del 1 al 13: API REST, JSON documentado, OpenAPI,
pruebas (válida, inválida, sin autenticar, sin autorizar, inexistente), JWT + HTTPS, cliente consumidor, broker
(RabbitMQ), evento `VentaRealizada {ventaId, clienteId, fecha, total}`, consumidor que hace algo, ACK/NACK,
reintentos, duplicados, idempotencia, DLQ, flujo integral, documentación y presentación final.
**El profesor está muy enfocado en facturación**: esa parte tiene que estar impecable y con funciones propias de un
software de facturación y contabilidad actual.

## 0. Reglas que siguen todos los streams

- Las reglas vinculantes de la Parte 1 se mantienen: LocalDB `(localdb)\mssqllocaldb`, la dependencia Application → Infrastructure
  (no se invierte), los enums se guardan como string, las credenciales semilla salen de la configuración, la documentación sigue al código y FluentAssertions es 7.x.
- El código, los nombres y los mensajes van en español, igual que el código actual (por ejemplo `ObtenerFacturaAsync`, `ResultadoPago`).
- **No se crean migraciones EF en los streams.** Solo se agregan entidades y configuraciones. Las pruebas usan SQLite con
  `EnsureCreated`. La migración única `V30_Parte3` la genera el integrador.
- SQLite no puede hacer `Sum` ni `OrderBy` sobre `decimal`, así que esas agregaciones se calculan en memoria después de materializar.
- Build y test comparten `obj`: se corren en serie, nunca en paralelo. Cada stream corre `dotnet build` y después
  `dotnet test --framework net8.0` desde `src/` y entrega en verde. net10.0 lo verifica el integrador.
- `Program.cs` registra `AutoValidateAntiforgeryTokenAttribute` como filtro global y tiene una FallbackPolicy que exige
  autenticación. No se rompe ninguna de las dos.
- Toda prueba nueva usa xUnit + FluentAssertions 7. Las pruebas de integración usan `NovaTechWebFactory`
  (ambiente `Testing`, usuarios `admin@test.com`, `supervisor@test.com`, `vendedor@test.com`, `inactivo@test.com`,
  contraseña `NovaPass2026*`).
- Al terminar, cada stream hace commit en su rama `parte3/<stream>` (Conventional Commits en español) y entrega un reporte
  con: archivos tocados, decisiones, pruebas nuevas, riesgos y los puntos donde el integrador tiene que conectar algo.

## 1. Arquitectura

```
 SPA React (https://localhost:5173) ──JWT──►  NovaTech.Web  /api/*   (https://localhost:7180)
 Navegador MVC ───────────────cookie──────►  NovaTech.Web  /*         (pantallas actuales)
                                                │  EmisionService (transacción)
                                                │     ├─ Venta/Factura/CxC/Inventario
                                                │     └─ MensajeSalida  (outbox, misma transacción)
                                                ▼
                                   PublicadorOutbox (BackgroundService en Web)
                                                │ publisher confirms
                                                ▼
                 RabbitMQ 4 (docker compose)  exchange novatech.ventas (topic)
                     ├─ cola novatech.auditoria.ventas ──► NovaTech.Worker (proceso aparte)
                     ├─ cola novatech.auditoria.ventas.reintento (TTL → vuelve a la principal)
                     └─ cola novatech.auditoria.ventas.dlq  (mensajes muertos)
```

## 2. Stream API (`parte3/api`)

### 2.1 Autenticación
- **Solo** `/api/*` usa JWT Bearer (HS256), con 30 minutos de vida, `iss` = `NovaTech`, `aud` = `NovaTech.Api`, y los claims `sub` (id), `name`,
  `email`, `role`, `jti`. La clave viene de `Jwt:Clave` (mínimo 32 bytes). En Development y Testing va en appsettings.*.json;
  fuera de Development la aplicación no arranca sin clave.
- El MVC sigue con su cookie. Los controladores de la API usan `[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Policy = ...)]`,
  así que sin token responden **401 en JSON**, no una redirección al login. Un token válido sin permiso responde **403**.
- **Revocación**: en `OnTokenValidated` se consulta `IUsuarioService.ObtenerSesionActivaAsync(id)`. Si el usuario está inactivo o no existe, el token se rechaza (401).
  Si el rol cambió, se usa el rol vigente de la base de datos, el mismo criterio que la cookie.
- Los controladores de la API llevan `[IgnoreAntiforgeryToken]`. Es seguro porque la API no acepta cookie, solo Bearer, y eso se documenta en el código.
- `IUsuarioActual` tiene que funcionar con ambos esquemas: claims `NameIdentifier`/`sub`, `Name`, `Role`.
- HTTPS: `UseHttpsRedirection` ya existe. Una solicitud a `/api` por HTTP responde **400** en JSON (no redirige, para no mandar el token en claro).
  HSTS queda activo fuera de Development.
- `POST /api/auth/token` es anónimo y tiene rate limiting (`Microsoft.AspNetCore.RateLimiting`, ventana fija de 5 por minuto por IP; si se excede, **429**).
  Reutiliza `IUsuarioService.AutenticarAsync` (bloqueo por intentos incluido) y `EstaBloqueadoAsync`.
- CORS: la política `Spa` permite solo los orígenes de `Cors:OrigenesPermitidos` (por defecto `https://localhost:5173`),
  con los métodos GET y POST y los encabezados `Authorization` y `Content-Type`. Se aplica solo a `/api`.
- La CSP de `EncabezadosSeguridadMiddleware` no debe bloquear Swagger UI. Si hace falta, se relaja **solo** para `/swagger`.

### 2.2 Endpoints (JSON camelCase; los enums viajan como string)

| Método y ruta | Permiso (política existente) | Respuestas |
|---|---|---|
| `POST /api/auth/token` `{email, password}` | anónimo | 200 `{accessToken, tokenType:"Bearer", expiraEn (segundos), usuario:{id,nombre,email,rol,permisos[]}}` · 400 · 401 · 429 |
| `GET /api/productos?q=&categoriaId=&soloConStock=&pagina=&tamanoPagina=` | Productos.Ver | 200 `{items:[ProductoApi], pagina, tamanoPagina, totalPaginas, totalRegistros}` |
| `GET /api/productos/{id}` | Productos.Ver | 200 `ProductoApi` · 404 |
| `GET /api/clientes?q=&pagina=` | Clientes.Ver | 200 paginado de `ClienteApi` |
| `GET /api/clientes/{id}` | Clientes.Ver | 200 `ClienteApi` (incluye `saldoPendiente`, `creditoDisponible`, `tieneCuentasVencidas`) · 404 |
| `POST /api/ventas` | Ventas.Crear **y** Facturacion.Emitir | **201** + `Location: /api/facturas/{facturaId}` · **200** si es un reintento con la misma `claveOperacion` · 400 `ValidationProblemDetails` · **409** concurrencia · **422** regla de negocio (`ProblemDetails` con `codigo`) |
| `GET /api/facturas/{id}` | Facturacion.Ver, más el alcance de `FacturasVisibles` (un vendedor solo ve las suyas: si es ajena, **404** para no revelar que existe) | 200 `FacturaApi` · 404 |
| `GET /api/facturas/{id}/pdf` | igual que la anterior | 200 `application/pdf` (`IExportadorFactura`) · 404 |

- `ProductoApi`: `{id, sku, nombre, descripcion, categoria, precio, stock, stockMinimo, activo}`.
  El costo **no** se expone (es dato interno).
- `ClienteApi`: `{id, tipoDocumento, numeroDocumento, nombre, razonSocial, email, telefono, direccion, limiteCredito, saldoPendiente, creditoDisponible, tieneCuentasVencidas, tipoComprobante}`.
- Solicitud de venta: `{claveOperacion (uuid, obligatorio), clienteId, metodoPago ("Efectivo"|"Tarjeta"|"Transferencia"|"Credito"), diasCredito?, lineas:[{productoId, cantidad, descuentoPorcentaje}]}`.
  Se mapea a `VentaCreateViewModel` y se llama a `IEmisionService.EmitirDirectoAsync`. **No** se duplica la lógica de negocio.
- Respuesta de venta: `{ventaId, numeroVenta, facturaId, numeroFactura, encf, total, estadoDgii, esReintento, mensaje}`.
- `FacturaApi`: `{id, numeroFactura, encf, tipoComprobante, fechaEmision, fechaVencimiento, estado, metodoPago, cliente:{id,nombre,documento}, vendedor,
  lineas:[{producto, cantidad, precioUnitario, descuento, itbis, total}], subTotal, descuentoTotal, itbis, total, saldoPendiente,
  comprobante:{encf, estadoDgii, trackId, codigoSeguridad, fechaFirma, urlConsulta}, pagos:[...], notasCredito:[...]}`.
- **Códigos de rechazo**: `ResultadoVenta` gana un campo `Motivo` (enum `MotivoRechazoVenta`: `Ninguno, Validacion, ClienteNoDisponible,
  ProductoNoDisponible, StockInsuficiente, CreditoNoPermitido, DescuentoNoPermitido, Concurrencia, SecuenciaAgotada, ErrorEmision`). EmisionService lo
  llena en cada `return` de rechazo, y es el único cambio que este stream le hace a EmisionService. La traducción
  Motivo → HTTP vive en **una sola función**, `MapeoErroresApi.CodigoHttp(MotivoRechazoVenta)`, marcada `// DECISIÓN DEL EQUIPO`
  para que el equipo la revise.
- Los errores salen siempre como `application/problem+json`, con `title`/`detail` en español, `traceId` y, en rechazos, `codigo`.
  Los 401 y 403 de la API también salen en ProblemDetails, nunca en HTML ni como redirección.
- Swagger: Swashbuckle en `/swagger` (Development y Testing), con comentarios XML (`GenerateDocumentationFile` en Web, sin romper el build por
  advertencias CS1591), esquema de seguridad Bearer (botón Authorize), ejemplos de solicitud y respuesta y descripción de cada código de estado.
  El `openapi.json` se exporta a `docs/api/openapi.json`, sea con una prueba que lo escribe o con un script.

### 2.3 Pruebas del stream API (TC-55 en adelante)
Por endpoint: válida (200/201), datos inválidos (400), sin token (401), token alterado, expirado o con firma de otra clave (401),
usuario desactivado después de emitir el token (401), rol sin permiso (403: por ejemplo el rol Almacén haciendo `POST /api/ventas`, o el rol Facturación también),
recurso inexistente (404), factura ajena para un vendedor (404), reintento idempotente (200 con `esReintento=true` y sin factura duplicada),
sin stock (422 `StockInsuficiente`), crédito excedido (422), CORS preflight desde origen permitido o no permitido, 429 en login, Swagger JSON disponible.
Además: colección Postman `docs/api/NovaTech.postman_collection.json` + entorno `docs/api/NovaTech.postman_environment.json`
con scripts de test (`pm.test`) para cada caso del Paso 4. El token se guarda automáticamente en una variable de colección.

### 2.4 Archivos del stream API
`src/NovaTech.Web/Api/**` (controladores, contratos `*Api`, mapeos, `MapeoErroresApi`), `src/NovaTech.Web/Security/Jwt*.cs`,
cambios en `Program.cs` (bloque marcado `// ── API REST (Parte 3) ──`), `UsuarioActual.cs`, `EncabezadosSeguridadMiddleware.cs` (solo /swagger),
`VentaDtos.cs` (Motivo), `EmisionService.cs` (solo asignar Motivo), `appsettings*.json` (secciones `Jwt`, `Cors`),
`Directory.Packages.props` (`Microsoft.AspNetCore.Authentication.JwtBearer` 8.0.x/10.0.x por TFM, `Swashbuckle.AspNetCore`),
`src/NovaTech.Tests/Api/**`, `docs/api/**`.

## 3. Stream Mensajería (`parte3/mensajeria`)

### 3.1 Proyectos
- `src/NovaTech.Mensajeria` (classlib net8.0;net10.0): contratos de eventos, topología, serialización y `RabbitMQ.Client` 7.x.
  Lo referencian Application y Worker. **No** depende de Web.
- `src/NovaTech.Worker` (Worker Service, `Microsoft.NET.Sdk.Worker`, net8.0;net10.0): referencia Mensajería e Infrastructure
  (usa el mismo `ApplicationDbContext` pero escribe **solo** en sus propias tablas). Se agrega a `NovaTech.sln` y a `src/NovaTech.slnx`.
- `docker-compose.yml` en la raíz: `rabbitmq:4-management`, puertos 5672 y 15672, usuario y clave `novatech`/`novatech` (solo para desarrollo, documentado),
  volumen persistente y healthcheck.

### 3.2 Evento
```json
{
  "eventoId": "uuid", "tipo": "VentaRealizada", "version": 1, "ocurridoEn": "2026-11-21T14:03:00Z",
  "ventaId": 42, "clienteId": 7, "fecha": "2026-11-21T14:03:00Z", "total": 11800.00,
  "numeroVenta": "VEN-000042", "numeroFactura": "FAC-000042", "encf": "E310000000042",
  "metodoPago": "Credito", "usuarioId": 3
}
```
- C#: `record VentaRealizada(...) : IEventoIntegracion` en `NovaTech.Mensajeria/Eventos`. La routing key es `venta.realizada`.
  El mensaje lleva `MessageId = eventoId`, `ContentType = application/json`, `DeliveryMode = Persistent` y el header `x-tipo`.

### 3.3 Productor (outbox transaccional)
- Entidad `MensajeSalida` (Domain): `Id (long), EventoId (Guid, único), Tipo, ClaveEnrutamiento, Contenido (json), CreadoEn, PublicadoEn?, Intentos, UltimoError?`.
- `IBandejaSalida.Agregar(IEventoIntegracion evento)` (Application) **solo agrega la fila al DbContext**. La graba el `SaveChanges` de la transacción que la llama.
- `EmisionService.EmitirEnTransaccionAsync` agrega `VentaRealizada` **dentro** de la transacción de emisión, de modo que las tres vías (emitir prefactura, emitir directo y API)
  quedan cubiertas. Es el único cambio de este stream en EmisionService.
- `PublicadorOutbox` (BackgroundService registrado en Web): revisa las filas pendientes cada `Mensajeria:IntervaloSegundos` (2 s) en lotes,
  publica con *publisher confirms* y marca `PublicadoEn`. Si falla, incrementa `Intentos`, guarda `UltimoError` y espera con backoff.
  No pierde eventos si el broker está caído. Se apaga con `Mensajeria:Habilitada=false`, que es el valor en Testing.
- La topología (exchanges y colas, con su DLX y TTL) la declaran **los dos lados** de forma idempotente al conectarse.

### 3.4 Consumidor (`NovaTech.Worker`)
- `BasicQos(prefetch 10)` y `autoAck=false`. Por cada mensaje hace tres cosas:
  1. **Idempotencia**: inserta `MensajeProcesado {EventoId único, Tipo, ProcesadoEn, Consumidor}`. Si el `EventoId` ya existe,
     hace **ACK sin repetir la acción** y deja un log con "duplicado ignorado".
  2. En la **misma transacción**:
     - (a) agrega un `RegistroAuditoria` con acción `VentaRealizadaRecibida`;
     - (b) hace upsert de `ResumenVentasDiario {Fecha, Cantidad, Total}` para la analítica;
     - (c) crea `NotificacionVenta {EventoId, VentaId, ClienteEmail, Asunto, RutaArchivo, CreadaEn}` y escribe un correo simulado `.eml`
       (HTML con el detalle de la factura leído de la base de datos) en `Worker:CarpetaCorreos` (por defecto `App_Data/correos`).
  3. ACK **después** del commit.
- Errores:
  - Si el JSON es inválido o le faltan campos (mensaje *poison*): `BasicNack(requeue:false)` y el mensaje va a la DLQ.
  - Si el error es transitorio (base de datos o E/S): se republica en la cola `.reintento` con el header `x-intento` +1, que tiene TTL de 5 s y luego vuelve a la principal, y se hace ACK del original.
    Con `x-intento` ≥ 3 se hace Nack sin requeue y el mensaje va a la DLQ.
  - La clasificación vive en **una sola función**, `PoliticaReintentos.Decidir(Exception, int intento) → DecisionMensaje {Ack, Reintentar, EnviarADlq}`,
    marcada `// DECISIÓN DEL EQUIPO`.
- Para la demo: `Worker:SimularFallo` = `ninguno|transitorio|poison` fuerza los escenarios. Además, la herramienta
  `scripts/publicar-mensaje.ps1` (o un comando del Worker `--publicar-duplicado <eventoId>` / `--publicar-poison`) inyecta un duplicado o un mensaje corrupto.
- Pantalla MVC **Mensajería** (`/Mensajeria`, solo para Administrador, política `AdminOnly`): muestra el outbox (pendientes, publicados, errores),
  los eventos procesados, las notificaciones con enlace al `.eml` y el resumen diario, y tiene un enlace a RabbitMQ UI (`http://localhost:15672`). Se agrega al menú.

### 3.5 Pruebas del stream Mensajería
Unitarias, con un broker simulado detrás de una interfaz (`IPublicadorMensajes` / `IConexionBroker`):
- la emisión crea exactamente un `MensajeSalida` en la misma transacción, y si la emisión falla no queda ninguno;
- el publicador marca publicado solo con confirmación; si el broker falla, la fila queda pendiente y con `Intentos` +1;
- un duplicado se procesa una sola vez;
- un poison va a la DLQ;
- un error transitorio pasa por la cola de reintento y, después de 3 intentos, termina en la DLQ;
- el ACK ocurre después del commit.
Hay además una prueba opcional contra RabbitMQ real (`[Trait("Categoria","RabbitMQ")]`) que se salta si no hay un broker en `localhost:5672`.

### 3.6 Archivos del stream Mensajería
`src/NovaTech.Mensajeria/**`, `src/NovaTech.Worker/**`, `docker-compose.yml`, `src/NovaTech.Domain/Entities/{MensajeSalida,MensajeProcesado,NotificacionVenta,ResumenVentasDiario}.cs`,
sus configuraciones en Infrastructure, sus `DbSet` en `ApplicationDbContext`, `src/NovaTech.Application/Mensajeria/**` (`IBandejaSalida`, `PublicadorOutbox` si va en Application),
`EmisionService.cs` (una línea de outbox), `Program.cs` (bloque `// ── Mensajería (Parte 3) ──`), `Controllers/MensajeriaController.cs`, `Views/Mensajeria/**`,
el menú en `_Layout.cshtml` (un ítem), `appsettings*.json` (secciones `Mensajeria`, `RabbitMQ`), `NovaTech.sln`, `src/NovaTech.slnx`, `Directory.Packages.props` (`RabbitMQ.Client`),
`src/NovaTech.Tests/Mensajeria/**`, `scripts/publicar-mensaje.ps1`.

## 4. Stream Facturación profesional (`parte3/facturacion`)

El profesor evalúa sobre todo esta parte. El objetivo tiene dos mitades: **(A)** comprobar que lo que existe es correcto, con pruebas de regresión,
y **(B)** sumar las funciones que tiene cualquier software de facturación o contabilidad actual (QuickBooks, Odoo, Alegra o los sistemas locales que reportan a la DGII).

### 4.A Auditoría de corrección (antes de agregar nada)
Se revisa con lectura crítica y con pruebas que lo demuestren:
- el cálculo de ITBIS y el redondeo (por línea y en total; descuento antes del impuesto; que `MidpointRounding` sea consistente entre el XML e-CF, el PDF y la base de datos);
- que el total de la factura sea igual al total de la venta e igual al monto de la CxC;
- e-CF 31 frente a 32 según el tipo de documento del cliente, y el umbral del RFCE;
- notas de crédito parciales y totales: que no se pueda acreditar más de lo facturado, el saldo a favor cuando la factura ya se pagó y la devolución de inventario;
- cobros: pagos parciales, que no se exceda el saldo, la concurrencia y el estado Saldada → factura Pagada;
- vencimientos (Al día → Vencida), la exclusión de los casos En litigio y el bloqueo de crédito cuando hay cuentas vencidas;
- secuencias sin huecos y sin duplicados bajo concurrencia;
- alcance: un vendedor no ve facturas ajenas.
Cada defecto que aparezca se corrige y lleva su prueba. La lista de hallazgos va en el reporte.

### 4.B Funciones nuevas
1. **Recibo de ingreso por cada cobro.** `Pago` gana `NumeroRecibo` (`REC-00000001`, vía `Secuencias.TomarInternoAsync`) y `ClaveOperacion` (Guid, índice único filtrado),
   lo que hace **idempotente** el registro de cobros: un doble clic no duplica el pago, igual que pasa con las ventas. El recibo sale en PDF (QuestPDF) con el emisor,
   el cliente, la factura que se abona, el saldo anterior, el monto abonado, el saldo nuevo, el método, la referencia y la persona que cobró. Se enlaza desde el detalle de la factura y desde la CxC.
2. **Estado de cuenta del cliente** (`/Facturacion/EstadoCuenta/{clienteId}?desde=&hasta=`): balance inicial; los movimientos en orden cronológico (factura como cargo,
   recibo y nota de crédito como abono) con saldo corrido; el balance final; y un resumen por antigüedad. Se exporta a PDF y a Excel.
   Permiso: `Facturacion.Ver` + `Clientes.Ver`.
3. **Antigüedad de saldos** (en Reportes): por cliente, con columnas Corriente, 1-30, 31-60, 61-90 y más de 90 días, más el total y el porcentaje. Filtro por fecha de corte.
   PDF y Excel con el `ExportadorReportes` existente. Permiso: `Reportes.CuentasPorCobrar`.
4. **Formato 607 de la DGII** (en Reportes, permiso nuevo `Reportes.Fiscal`, que se asigna a Administrador, Supervisor y Facturación): ventas del período AAAAMM
   según la Norma General 07-2018. Lleva el encabezado (RNC del emisor, período y cantidad de registros) y, por comprobante, estos campos:
   - RNC o cédula y tipo de identificación (1 RNC, 2 Cédula, 3 Pasaporte), NCF y NCF modificado (en notas de crédito);
   - tipo de ingreso `01`, fecha del comprobante y fecha de retención;
   - monto facturado, ITBIS facturado, ITBIS retenido, ITBIS percibido, retención de renta, ISR percibido, impuesto selectivo, otros impuestos y propina legal;
   - por forma de pago: efectivo, cheque/transferencia/depósito, tarjeta, a crédito, bonos, permuta y otras.

   Se exporta en **TXT delimitado por `|`**, el formato que acepta la Oficina Virtual, y en **Excel**. Las facturas anuladas por NC total aparecen con su NC.
5. **Cuadre de caja** (`/Facturacion/CuadreCaja?fecha=&usuarioId=`): los cobros del día (ventas de contado + cobros de CxC) agrupados por método de pago y por cajero,
   con totales, la cantidad de documentos, las notas de crédito del día y el neto. Se exporta a PDF. Permiso: `Facturacion.Cobrar`.
6. **Indicadores de facturación** en la cabecera de `/Facturacion`: facturado en el mes, cobrado en el mes, CxC abierta, CxC vencida, **DSO**
   (días promedio de cobro) y los cinco clientes con mayor saldo vencido.

Las pantallas siguen el estilo visual actual (Bootstrap, `_Reporte`, `_ReporteExportar`) y los textos van en español.
Los permisos nuevos se agregan a `Permisos.Todos` y a `MatrizPermisos`, y las pruebas de la matriz se actualizan.

### 4.C Archivos del stream Facturación
`FacturacionService.cs`, `NotaCreditoService.cs` (solo si hay defectos), `ReporteService.cs`, `ExportadorReportes.cs`, `ExportadorFactura.cs` (recibo),
servicios nuevos en `Application/Services/` (`EstadoCuentaService`, `Formato607Service`, `CuadreCajaService`, o los nombres equivalentes), DTOs nuevos,
`Pago.cs` (campos nuevos) y `PagoConfiguration.cs`, `Permisos.cs`, `MatrizPermisos.cs`, `FacturacionController.cs`, `ReportesController.cs`, `Views/Facturacion/**`,
`Views/Reportes/**`, el menú en `_Layout.cshtml` (ítems de reportes), `src/NovaTech.Tests/Facturacion/**`.
EmisionService solo se toca si se encuentra un defecto real, y en ese caso se documenta.

## 5. Stream Cliente SPA (`parte3/spa`)

- `clients/novatech-spa`: React 18 + Vite + TypeScript + React Router, sin librerías de UI pesadas (CSS propio sobrio, con los colores de NovaTech).
  Tiene su propio `package.json`. `C:\claude` tiene un `package.json` en un nivel superior, así que se instala **dentro** de `clients/novatech-spa`, con `npm install --prefix` si hace falta.
- Corre en HTTPS en el puerto 5173 con `@vitejs/plugin-basic-ssl` o con el certificado de `dotnet dev-certs https --export-path`. La API se configura en `VITE_API_URL` (por defecto `https://localhost:7180`).
- Pantallas:
  - Login;
  - Catálogo (búsqueda y filtro "solo con stock");
  - Detalle de producto con un botón para agregarlo al carrito;
  - Nueva venta: busca el cliente, muestra su crédito disponible, arma el carrito con cantidad y descuento, elige el método de pago, calcula totales con ITBIS del 18 % como referencia y envía `POST /api/ventas` con una `claveOperacion` generada una sola vez por intento (`crypto.randomUUID()`);
  - Factura: muestra la respuesta de `GET /api/facturas/{id}`, descarga el PDF y presenta el e-NCF y el estado ante la DGII.
- El token se guarda **en memoria** (contexto de React), nunca en `localStorage`. Cuando llega un 401, se cierra la sesión.
  Los errores (`problem+json`) se muestran con su `detail`, y un 422 se explica en lenguaje de negocio.
- Pruebas con Vitest + Testing Library (cliente HTTP, manejo de 401/422, cálculo del carrito, que se reutilice `claveOperacion` en un reintento).
  `npm run build` sin errores de TypeScript. Se incluye un README del cliente.
- Archivos: solo `clients/novatech-spa/**`. Se programa **contra este contrato**; la integración real se prueba después.

## 6. Integración (la hace el coordinador)
1. Mergear las ramas `parte3/api`, `parte3/mensajeria`, `parte3/facturacion` y `parte3/spa` en `feature/parte3`, resolviendo los conflictos en `Program.cs`, el DbContext, los permisos y el layout.
2. Generar la migración `V30_Parte3`.
3. Agregar el evento `PagoRegistrado`, que el Worker usa para enviar el recibo por correo, si el tiempo alcanza.
4. Correr el build y las pruebas en net8.0 y net10.0, `dotnet format --verify-no-changes` y `dotnet list package --vulnerable`.
5. Hacer una revisión adversarial con cuatro lentes: seguridad (JWT, CORS, IDOR), fallos de mensajería, corrección de la facturación y coherencia con el contrato.
6. Ejecución real (Docker, Web, Worker y SPA), con newman, el script `scripts/demo-flujo-integral.ps1` y capturas en `docs/evidencias/100+`.
7. Documentación final, presentación y guion de la demo.
