# Parte 3 — API REST, mensajería, Worker y SPA

## Alcance y arquitectura

La Parte 3 agrega cuatro piezas conectadas: la API REST en `src/NovaTech.Web/Api`, la publicación durable del outbox en `src/NovaTech.Application/Mensajeria`, el consumidor RabbitMQ en `src/NovaTech.Worker` y el cliente React en `clients/novatech-spa`. La API conserva los servicios de Application como autoridad para ventas y facturación; el navegador no persiste datos directamente.

El mapa de rutas verificado en `docs/api/openapi.json` tiene ocho operaciones: autenticación, consulta de clientes y productos, registro de ventas y lectura/descarga de facturas. No hay endpoints de escritura de catálogo ni un endpoint que liste todas las facturas; el detalle se consulta por identificador.

## API REST y JWT

### Implementación

`AuthApiController` expone `POST /api/auth/token` (correo y contraseña, para Swagger, Postman y clientes sin navegador) y `POST /api/auth/intercambio` (el login único de la SPA, ver más abajo). `JwtEmisorTokens` firma los JWT con HS256 y `JwtEventosValidacion` valida que el usuario siga activo y que su rol/permisos sigan vigentes en la base. La duración configurable por defecto es de 30 minutos (`JwtOpciones.MinutosVigencia`). La clave de firma debe venir de configuración segura; no se incluye ninguna credencial en este documento.

`ConfiguracionApi` registra el esquema Bearer, enums JSON como texto, validación en español, el límite de solicitudes de token y la política CORS nombrada `Spa`. La política permite el origen configurado para la SPA, `GET`/`POST`, los encabezados `Authorization`/`Content-Type` y expone `Location` para que el cliente pueda abrir la factura devuelta por una venta.

Los controladores y rutas son:

| Ruta | Controlador | Responsabilidad |
|---|---|---|
| `POST /api/auth/token` | `AuthApiController` | Emitir token para un usuario autenticado. |
| `POST /api/auth/intercambio` | `AuthApiController` | Canjear el código del login único y su verificador PKCE por un token: 200, 400 datos inválidos, 401 código vencido, usado, con otro verificador o de un usuario desactivado. Límite de 10 canjes por minuto por IP. |
| `GET /api/clientes`, `GET /api/clientes/{id}` | `ClientesApiController` | Consultar clientes y crédito disponible. |
| `GET /api/productos`, `GET /api/productos/{id}` | `ProductosApiController` | Consultar catálogo, existencia y filtros: `q`, `categoriaId`, `estado` (`Activos` por defecto, `Inactivos`, `Todos`) y `existencia` (`Todas`, `ConStock`, `Agotados`, `BajoMinimo`; `soloConStock=true` se mantiene como equivalente de `ConStock`). `BajoMinimo` exige `Inventario.Ver` (403 al Vendedor), porque revela el nivel de existencia. |
| `POST /api/clientes` | `ClientesApiController` | Registrar un cliente (permiso `Clientes.Crear`): 201, 400 datos inválidos, 409 documento o email repetido. |
| `POST /api/productos` | `ProductosApiController` | Registrar un producto con existencia 0 (permiso `Productos.Crear`): 201, 400, 409 SKU repetido, 422 categoría no disponible o precio menor que costo. |
| `GET /api/categorias` | `CategoriasApiController` | Listar las categorías activas, ordenadas por nombre (permiso `Categorias.Ver`); alimenta el formulario de alta de productos. |
| `POST /api/ventas` | `VentasApiController` | Registrar la venta y emitir la factura en la misma transacción. |
| `GET /api/facturas/{id}`, `GET /api/facturas/{id}/pdf` | `FacturasApiController` | Consultar detalle y descargar su PDF. |

`VentasApiController` exige simultáneamente `Ventas.Crear` y `Facturacion.Emitir`, y delega en `IEmisionService.EmitirDirectoAsync`. La clave `claveOperacion` hace idempotente el reintento: la primera operación devuelve `201 Created`; repetirla devuelve `200` con la factura ya creada. `MapeoErroresApi` traduce motivos de negocio a estados HTTP, mientras que `ProblemasApi` conserva errores de la API como `application/problem+json`.

### Decisiones y límites

- Se usa un esquema JWT separado de la autenticación por cookie del sitio MVC. Las políticas se validan en el servidor; los permisos que muestra la SPA no sustituyen autorización.
- El middleware de `ConfiguracionApi` responde JSON ante errores y rechaza HTTP sin redirigir al login. El middleware posterior de API sustituye el fallback MVC para que una ruta inexistente dé `404`, un método no permitido dé `405` y un tipo de contenido no soportado dé `415`, todos con `ProblemDetails`.
- Cualquier preflight `OPTIONS` de `/api` obtiene `204` y no requiere token. `DocumentacionApiTests` verifica origen permitido/ajeno, métodos y formato de error.
- **Límite:** la API consulta y registra clientes y productos (el alta usa los mismos servicios que los formularios MVC) y registra ventas; editar, desactivar y administrar sigue en la aplicación MVC. Las facturas se consultan por ID, no mediante un listado paginado en esta API.
- **Límite:** la emisión depende de que el rango fiscal esté disponible y de que la firma del e-CF esté configurada. La API devuelve `503 SecuenciaAgotada` o `500 ErrorEmision`; no convierte esos fallos en una venta exitosa.

Archivos de referencia: `src/NovaTech.Web/Api/Controllers/{AuthApiController,ClientesApiController,ProductosApiController,VentasApiController,FacturasApiController}.cs`, `ConfiguracionApi.cs`, `MapeoErroresApi.cs`, `ProblemasApi.cs`, `DocumentacionApi.cs`, `Security/JwtEmisorTokens.cs` y `Security/JwtEventosValidacion.cs`.

## Mensajería durable y RabbitMQ

### Outbox

`EmisionService` agrega `VentaRealizada` a través de `BandejaSalida` dentro de la transacción que guarda la venta y la factura. `FacturacionService.RegistrarPagoAsync` agrega `PagoRegistrado` dentro de la transacción del cobro. Así, un rollback de base de datos no deja un evento huérfano y un fallo de RabbitMQ no elimina la operación confirmada.

`PublicadorOutbox` procesa filas pendientes en segundo plano; `ProcesadorOutbox` publica en `Topologia.ExchangeVentas`, conserva la fila si el broker falla y marca `PublicadoEn` después del publisher confirm. La entrega es **al menos una vez**: si el proceso cae después del confirm y antes de guardar `PublicadoEn`, la fila puede publicarse de nuevo.

Una fila fallida no bloquea automáticamente las filas posteriores. Si una fila posterior se publica, el orden global puede cambiar; por eso los consumidores identifican cada mensaje por `EventoId` y deben ser idempotentes. Para evitar esperar por todo un lote cuando RabbitMQ está caído, `ProcesadorOutbox.MaximoFallosSeguidos` detiene el pase después de **tres fallos consecutivos**. Un éxito restablece el contador; las filas no publicadas permanecen pendientes para otro pase.

`TopologiaRabbitMq` declara colas principales, de reintento y DLQ. `docker-compose.yml` configura las credenciales locales `novatech/novatech` y liga AMQP y Management UI a `127.0.0.1`, no a interfaces externas.

### Decisiones y límites

- El outbox evita una transacción distribuida entre SQL Server y RabbitMQ. A cambio, se admite duplicación y se conserva la idempotencia como requisito del consumidor.
- El corte de tres fallos es por racha, no por lote completo: una publicación exitosa permite seguir procesando; tres fallos seguidos hacen que el siguiente pase reintente las filas pendientes con el backoff del `PublicadorOutbox`.
- El publicador usa el exchange de ventas para los eventos actuales. El código deja indicado que un dominio futuro deberá agregar/configurar su exchange, en vez de asumir que todos los eventos pertenecen a ventas.
- **Límite:** no hay orden total de negocio entre eventos independientes después de un fallo. Los consumidores no deben inferir causalidad sólo por el orden de llegada.

Archivos de referencia: `src/NovaTech.Application/Mensajeria/{BandejaSalida,ProcesadorOutbox,PublicadorOutbox}.cs`, `src/NovaTech.Mensajeria/Eventos/{VentaRealizada,PagoRegistrado}.cs`, `src/NovaTech.Mensajeria/{Topologia,SerializadorEventos}.cs` y `src/NovaTech.Mensajeria/RabbitMq/TopologiaRabbitMq.cs`.

## Worker y procesamiento de eventos

`ConsumidorVentasRabbitMq` escucha las colas de ventas y recibos. `ManejadorEntregas` procesa una entrega y ejecuta ACK/NACK manualmente después de la decisión del procesador; el apagado no confirma un mensaje a medio procesar. `PoliticaReintentos` clasifica mensajes inválidos como permanentes y envía errores transitorios a la cola de reintento. La política permite tres reintentos con TTL de cinco segundos; al agotarlos, el mensaje termina en la DLQ.

`ProcesadorVentaRealizada` actualiza el resumen diario y registra auditoría. `ProcesadorPagoRegistrado` registra el evento procesado y la notificación del recibo; usa `MensajeProcesado.EventoId` para no repetir efectos cuando RabbitMQ entrega un duplicado. Para el cobro, vuelve a leer el recibo guardado en la base en vez de confiar en los datos del mensaje.

El correo de recibo se genera como `.eml` con `ConstructorCorreoRecibo` y se guarda mediante `IEscritorCorreos` en almacenamiento local. El nombre es determinista; un reintento reemplaza el mismo archivo y evita dejar copias huérfanas.

### Decisiones y límites

- ACK ocurre después del commit del procesamiento; ante error transitorio se copia primero a reintento y luego se confirma la entrega original. Un error permanente o reintentos agotados van a DLQ.
- El registro único de `EventoId` en mensajes procesados protege tanto contra duplicados normales como contra dos entregas concurrentes.
- **Límite:** el Worker no envía correo por SMTP; deja un `.eml` para revisión/descarga local. La entrega a un proveedor de correo no forma parte de este flujo.
- **Límite:** borrar o alterar colas reales durante las pruebas interfiere con consumidores activos. Los casos `RabbitMqRealTests` requieren broker, pero deben correrse con la Web y el Worker detenidos.

Archivos de referencia: `src/NovaTech.Worker/Consumo/{ConsumidorVentasRabbitMq,ManejadorEntregas}.cs`, `src/NovaTech.Worker/Procesamiento/{ProcesadorVentaRealizada,ProcesadorPagoRegistrado,PoliticaReintentos}.cs` y `src/NovaTech.Worker/Correo/{ConstructorCorreoRecibo,IEscritorCorreos}.cs`.

## SPA React

NovaTech.Web compila la SPA en `clients/novatech-spa` y la sirve en `/punto-de-venta/` con la API en el mismo origen. En desarrollo independiente, Vite escucha en `https://localhost:5173` y consulta la API configurada en `VITE_API_URL` (por defecto `https://localhost:7180`). La SPA no tiene formulario de contraseña: entra por el login único de la Web (sección siguiente). `AuthContext` conserva el JWT sólo en memoria: no lo escribe en `localStorage` ni `sessionStorage`; al recargar, pide otro código a la Web, que lo emite sin volver a pedir la contraseña mientras su sesión siga abierta. `RutaProtegida` y los permisos del menú guían la interfaz, mientras el servidor valida cada solicitud.

`Catalogo` lista/busca productos y administra el carrito. Filtra por categoría, estado y existencia; por defecto muestra también los descontinuados (insignia «Inactivo») y los agotados, con el botón Agregar deshabilitado, para que el vendedor sepa qué no puede vender. `NuevaVenta` envía `POST /api/ventas` con una clave de operación estable para poder reintentar sin duplicar una venta. `carrito.ts` calcula en centavos un total referencial; `CalculoVenta` del servidor decide el precio, descuento e impuesto oficiales. `Facturas` permite abrir por ID y `Factura` muestra el detalle, cobros/recibos, notas de crédito, estado DGII y descarga del PDF como Blob.

`NuevoCliente` (`/clientes/nuevo`) y `NuevoProducto` (`/productos/nuevo`) registran clientes y productos con `POST /api/clientes` y `POST /api/productos`. Solo aparecen para los roles con `Clientes.Crear` o con `Productos.Crear` y `Categorias.Ver`. `altas/validacion.ts` repite en el navegador las reglas de forma de la API (obligatorios, largos, RNC de 9 dígitos, cédula de 11, precio no menor que el costo); el dígito verificador y los duplicados los decide el servidor. Un 400 se muestra junto a cada campo, un 409 `Duplicado` o un 422 se explica en lenguaje de negocio y, si no hubo respuesta, se avisa que reintentar es seguro porque la API rechaza el registro repetido. Capturas `111` a `114`.

`resumenCobro` reconoce que una venta de contado puede estar pagada y tener saldo cero aunque no tenga pagos de CxC; la venta de contado se contabiliza en la venta, mientras `pagos` representa cobros aplicados a cuentas por cobrar. Una nota de crédito posterior se presenta aparte y no reduce el efectivo bruto de la venta.

### Decisiones y límites

- El token en memoria reduce su exposición a scripts que lean almacenamiento del navegador. Una recarga lo pierde, pero el login único lo recupera con un ida y vuelta a la Web. La vigencia y el rol siguen gobernados por la API.
- El total local es informativo. El cliente vuelve a consultar precios/existencia y el servidor aplica crédito, permisos y límites; los valores enviados por el navegador no son autoridad contable.
- La SPA cubre catálogo, producto, alta de clientes y productos, nueva venta, factura y PDF. **Límite:** no edita ni desactiva registros, ni incluye administración o reportes: eso sigue en la aplicación MVC.
- La CORS nombrada permite el origen HTTPS configurado; en desarrollo se usa el certificado de .NET si existe en `clients/novatech-spa/certs`, o un certificado local de Vite. No se debe probar contra una URL HTTP externa.

Archivos de referencia: `clients/novatech-spa/src/{App.tsx,auth/AuthContext.tsx,auth/inicioSesionUnico.ts,auth/RutaProtegida.tsx}`, `paginas/{Login,Sso,Catalogo,ProductoDetalle,NuevaVenta,Facturas,Factura}.tsx`, `api/{cliente,endpoints}.ts`, `ventas/{carrito,CarritoContext}.ts(x)`, `facturas/cobro.ts` y `vite.config.ts`.

## Login único Web → SPA

La Web y la SPA son dos aplicaciones (el Paso 6 pide un cliente independiente que consuma la API), pero la persona ve
un solo sistema: la misma marca **N**, la misma paleta y un solo login, el de la Web.

1. La SPA genera un `state` y un verificador PKCE aleatorios (32 bytes, base64url), los guarda en `sessionStorage`
   solo hasta volver y abre `GET /Account/AutorizarSpa?state=…&desafio=…`, con el desafío = SHA-256 del verificador.
2. `AccountController.AutorizarSpa` exige la cookie de la Web. Sin sesión, el usuario pasa por el login de la Web y
   vuelve a la misma URL. Con sesión, `CodigosAccesoSpa` emite un código aleatorio de 32 bytes y responde
   `302` a `/punto-de-venta/sso#codigo=…&state=…` con `Cache-Control: no-store`. En modo independiente, el destino usa la URL HTTPS de `Spa:Url`.
3. `/sso` borra el fragmento de la barra de direcciones, comprueba que el `state` sea el que generó esa pestaña y canjea
   el código con el verificador en `POST /api/auth/intercambio`. La respuesta es la misma de `POST /api/auth/token`.
4. **Cerrar sesión** en la SPA descarta el token y abre `GET /Account/Logout`, que pide confirmar; el `POST` (con
   antifalsificación) cierra la cookie de la Web.

| Decisión | Motivo |
|---|---|
| El código viaja en el fragmento (`#`), no en la consulta | El fragmento no se envía al servidor de la SPA ni queda en sus registros o en el `Referer`. |
| PKCE S256 y `state` | Un código interceptado no sirve sin el verificador, que nunca sale de la pestaña; el `state` impide inyectar en la SPA el código de otra persona. |
| Código de un solo uso, 60 s, guardado como hash | `CodigosAccesoSpa` guarda el SHA-256 del código, lo retira al primer intento (aunque el verificador sea incorrecto) y compara en tiempo constante. Admite hasta 10 000 pendientes. |
| `form-action` de la CSP admite el origen de la SPA | El `POST` del login termina en un `302` hacia `/sso` y el navegador aplica `form-action` también a esa redirección. Solo se agrega el origen de `Spa:Url`. |
| `GET /Account/Logout` solo confirma | Un `GET` que cerrara sesión permitiría cerrarla desde cualquier página ajena (CSRF). |
| `POST /api/auth/token` se mantiene | Swagger, Postman/Newman y otros clientes sin navegador siguen pidiendo token con credenciales. |

**Límites.** Los códigos pendientes viven en memoria: con varias instancias de la Web haría falta un almacén compartido
(por ejemplo Redis). Cerrar la sesión desde la Web no invalida un JWT ya emitido en otra pestaña de la SPA: sigue
vigente hasta 30 minutos, aunque la API rechaza en cada solicitud a un usuario desactivado o con el rol cambiado.

Pruebas: `CodigosAccesoSpaTests`, `InicioSesionUnicoTests` y `LayoutTests` (.NET); `App.test.tsx` y `e2e/smoke.spec.ts`
(SPA); carpeta **6. Login único Web → SPA** de la colección Postman, evidencia `docs/evidencias/120_newman_login_unico.txt`.

## Decisiones de integración y evidencia

| Decisión | Motivo y efecto | Verificación |
|---|---|---|
| `Factura.UsuarioEmisorId` separa emisor de propietario de la venta | La caja de contado se atribuye a quien emitió la factura; `Venta.UsuarioId` conserva al creador de la prefactura. Migración V32. | `CuadreCajaService`, `EmisionService`, TC207. |
| Caja ignora filtros globales al leer pagos | Desactivar después al cliente no debe ocultar un cobro ya realizado. | `CuadreCajaService`, TC205. |
| Cuentas en litigio no son vencidas para el API | La regla compartida es `PoliticaCobranza.EstaVencida`, no sólo comparar una fecha. | `ConsultaApiService`, TC206. |
| CORS es una política nombrada y el middleware de errores protege `/api` | Permite preflight antes de JWT y mantiene errores JSON; no se usa un `MapFallback` MVC para decidir rutas de API. | `ConfiguracionApi`, `Program.cs`, TC204, TC208–TC210 y Newman. |
| `127.0.0.1` para puertos y detección del broker | Docker publica loopback IPv4; sondear `localhost` en Windows podía seleccionar IPv6 y omitir pruebas aunque RabbitMQ estuviera arriba. | `docker-compose.yml`, `RabbitMqRealTests`; las pruebas reales corrieron en ambas versiones de .NET. |
| Venta de contado pagada sin pagos CxC | Evita el falso descuadre de la factura; mantiene separado el cobro bruto de las notas de crédito. | `facturas/cobro.ts` y `cobro.test.ts`; suite SPA. |

La ejecución real del flujo, la descarga del PDF y los límites de comprobación manual están registrados en `docs/evidencias/LEEME_ejecucion.md`.

## Revisión de facturación (2026-11-27)

Alcance confirmado: demostración funcional de facturación electrónica simulada, sin despliegue ni homologación fiscal de producción. El proveedor fiscal registrado sigue siendo `EmisorEcfSimulado`; los estados «Aceptado» no acreditan recepción por la DGII real y la interfaz muestra el aviso de simulación.

### Numeración automática

Ningún formulario pide escribir números. La prefactura recibe `P-AAAA-000001` al guardarse; al emitir, la venta pasa a `V-AAAA-000001` y la factura recibe `F-AAAA-000001`. La nota de crédito usa `NC-AAAA-000001` y el e-NCF simulado usa `E31`, `E32` o `E34` seguido de diez dígitos. Cada prefijo tiene su contador; el año es el de emisión en hora dominicana.

### Cambios de comportamiento

| Cambio | Motivo y efecto | Verificación |
|---|---|---|
| Total confirmado en la vista previa | `EmisionService.EmitirAsync` recibe el total que la persona confirmó; si el recálculo al emitir difiere, revierte y pide revisar la prefactura. | TC216 (HTTP) y TC217 (servicio). |
| Reemisión de un E34 rechazado | `NotaCreditoService.ReemitirAsync` bloquea la fila de la nota, emite un e-NCF nuevo y conserva el comprobante anterior; no repite la devolución de inventario ni el ajuste de la cuenta por cobrar. Queda auditado como `NotaCreditoReemitida`. | TC218. |
| Clave de operación de otro vendedor | Reutilizar una clave ajena ya no revela el número ni el identificador de la prefactura de otra persona. | TC219. |
| Anular factura y Registrar devolución | Son acciones separadas desde el listado y el detalle, cada una con su formulario y confirmación. La anulación total conserva la factura original y emite la E34 vinculada. | TC49 (anulación y devolución parcial). |
| Historial de créditos y Parámetros del sistema | Dejaron de ser páginas «Próximamente»: el historial abre el estado de cuenta del cliente y Parámetros del sistema es una consulta de solo lectura (emisor, ITBIS, días de crédito y rangos e-NCF) para el Administrador. Los enlaces antiguos redirigen con sus permisos. | TC213, TC214 y TC215. |
| Plantilla del documento fiscal | El total de prefacturas, facturas y notas se muestra en un solo bloque; en móvil la tabla de productos tiene desplazamiento propio. | Revisión en Edge de factura y prefactura Razor, incluida la factura a 390 px (registro del 27/11 en `handoff.md`). |

### Límites

- La edición de parámetros fiscales requiere definir permisos, auditoría y efectos sobre comprobantes futuros; la pantalla actual solo consulta.
- Desde el 2026-12-03 ninguna venta se factura sin autorización (sección siguiente); los flujos de devolución y anulación se operan desde la Web Razor.
- Los rangos e-NCF de demostración (`1..5000`) vencen el 31/12/2027.
- Las notas E34 sobre facturas de más de 30 días usan la misma fórmula de ITBIS; adaptarla queda fuera del alcance de la demostración.

## Autorización de ventas y existencias ocultas (2026-12-03)

Pedido del cliente: el punto de venta no debe mostrar cuánta mercancía hay, y ninguna venta descarga inventario sin la autorización de alguien con permiso. Se eligió el modelo de **cola de aprobación** (opción A): toda venta queda pendiente y otra persona la autoriza o la rechaza.

| Regla | Implementación |
|---|---|
| Toda venta queda pendiente | Web: guardar la prefactura. API: `POST /api/ventas` responde **202** con `estado: Pendiente` y `Location: /api/ventas/{id}`; no crea factura ni toca inventario. El reintento con la misma `claveOperacion` devuelve 200 con la venta en el estado que tenga. |
| Autorizar = emitir | `EmisionService.EmitirAsync` exige `Ventas.Autorizar` (Supervisor y Administrador). Descuenta el inventario, numera, firma el e-CF y graba el outbox en la misma transacción, y registra `RevisadaPorId`, `FechaRevision` y la auditoría `VentaAutorizada`. Web: botón «Autorizar y emitir factura». API: `POST /api/ventas/{id}/autorizar` (cuerpo opcional `totalConfirmado`). |
| Cuatro ojos | Nadie autoriza su propia venta, aunque sea Administrador (`PoliticaAutorizacion.ImpedimentoParaAutorizar`, en el servicio). La API responde 403 con `codigo: AutorizacionNoPermitida`. Solo quien vendió edita o borra su venta pendiente: así quien autoriza no puede cambiarla y luego aprobarla. |
| Rechazo | `POST /api/ventas/{id}/rechazar` con `motivo` (5 a 500 caracteres). El estado `Rechazada` es definitivo; se guarda el motivo, quién y cuándo (auditoría `VentaRechazada`). El UPDATE es condicional al estado `Pendiente`, así dos revisores simultáneos no pisan su decisión. |
| Consulta | `GET /api/ventas?estado=` (propias, o todas con `Ventas.VerTodas`) y `GET /api/ventas/{id}` con `puedeAutorizar` y `puedeRechazar` calculados para el usuario. |
| Existencias ocultas | El Vendedor pierde `Inventario.Ver`, `Reporte.Inventario` y `Facturacion.Emitir`. Sin `Inventario.Ver`, `ProductoApi` trae `disponible` y omite `stock` y `stockMinimo`; la Web muestra Disponible/Agotado en el catálogo y en el formulario de venta, y el aviso de existencia insuficiente no dice cuánto hay. La SPA nunca muestra cantidades, para ningún rol. |
| SPA | «Nueva venta» envía a autorización y abre el detalle de la venta. «Mis ventas» (vendedor) y «Por autorizar» (supervisor) listan las ventas; el detalle permite autorizar (lleva a la factura) o rechazar con motivo. |

Base de datos: migración `V33_AutorizacionVentas` (columnas nulas `RevisadaPorId` con FK restringida a `Usuarios`, `FechaRevision` y `MotivoRechazo`), incluida en `docs/script.sql`.

### Cuadre de caja con aprobación

Decisión del cliente (2026-12-03): la venta de contado se cuenta en la caja de **quien la vendió** y cobró al cliente, no en la de quien la autorizó. El cuadre del día lo envía ese cajero y lo aprueba un Supervisor o un Administrador distinto, con la misma regla de cuatro ojos que las ventas.

| Regla | Implementación |
|---|---|
| Atribución | `CuadreCajaService` toma `Venta.UsuarioId` para las ventas de contado; los cobros de CxC siguen yendo a quien registró el recibo y las notas de crédito a quien las emitió. El evento `VentaRealizada` también lleva al vendedor. |
| Permisos | `Caja.Cuadrar` (Vendedor, Supervisor, Facturación y Administrador) abre **Facturación → Cuadre de caja** y envía el cuadre propio. `Caja.AprobarCuadre` (Supervisor y Administrador) abre **Cuadres por aprobar**. Quien no ve todas las ventas solo ve su caja. |
| Envío | El cajero declara efectivo, vouchers de tarjeta y transferencias contados, con una observación opcional. `CierreCajaService.EnviarAsync` guarda además lo que el sistema registró en ese momento (por método y devoluciones). Un cuadre vigente por cajero y día: índice único filtrado `IX_CierresCaja_CajeroId_Fecha` (`Estado <> 'Rechazado'`). No se cuadra un día futuro. |
| Aprobación | Muestra sistema contra contado y la diferencia (negativa si falta dinero). Nadie aprueba ni rechaza su propio cuadre. Si la caja cambió después del envío, no se aprueba: se rechaza para que el cajero lo reenvíe. El UPDATE es condicional al estado `Pendiente`. |
| Rechazo | Motivo de 5 a 500 caracteres. El cajero lo ve en su cuadre y envía uno nuevo. |
| Auditoría | `CuadreCajaEnviado`, `CuadreCajaAprobado` y `CuadreCajaRechazado`. |

Base de datos: migración `V34_CierresCaja` (tabla `CierresCaja`, con FK restringidas a `Usuarios` para el cajero y el revisor), incluida en `docs/script.sql`. Pruebas: TC255–TC262 y TC168, TC170 y TC207 actualizadas.

Pruebas: TC241–TC253 en `docs/11`; Newman carpeta «3. Ventas» (`docs/evidencias/130_newman_autorizacion_ventas.txt`).
