# Esquema de presentación — Parte 3

**Formato:** outline para que una persona genere el `.pptx` final.
**Estado:** NO EJECUTADO el render de una presentación; este archivo es sólo contenido y notas.

## Diapositiva 1 — NovaTech: integración de la Parte 3

- Integrador_IS0720.
- API REST, mensajería con RabbitMQ, Worker y SPA.
- Objetivo: completar el flujo de venta hasta factura y procesamiento de eventos.
- Completar a mano nombres del equipo, docente y fecha de exposición.

**Nota del orador:** Presentar el problema de integración y explicar que los nombres del equipo se dejan para completar con los datos oficiales, no se inventan aquí.

## Diapositiva 2 — Arquitectura que quedó integrada

- Web expone la API REST y conserva los servicios de negocio existentes.
- Application guarda eventos de integración en el outbox junto con la operación.
- RabbitMQ transporta `VentaRealizada` y `PagoRegistrado` al Worker.
- La SPA React consume autenticación, catálogo, ventas y facturas por HTTPS.

**Nota del orador:** Recorrer el flujo desde la petición del navegador hasta el registro de factura y la notificación procesada por el Worker. Fuente: `docs/10_PARTE3_API_MENSAJERIA_SPA.md`.

## Diapositiva 3 — API REST con JWT

- OpenAPI documenta diez operaciones para token, clientes, productos, ventas y facturas.
- `POST /api/auth/token` entrega JWT Bearer con vigencia predeterminada de 30 minutos.
- `POST /api/ventas` valida permisos de venta y facturación; `claveOperacion` hace idempotente el reintento.
- `POST /api/clientes` y `POST /api/productos` registran clientes y productos con las mismas reglas que los formularios (permisos `Clientes.Crear` y `Productos.Crear`; 409 si el documento, email o SKU ya existe).
- Errores de API conservan `ProblemDetails` y códigos HTTP coherentes con las reglas de negocio.

**Nota del orador:** Mostrar Swagger y distinguir una solicitud mal formada, una regla de negocio rechazada y un reintento idempotente. Fuentes: `docs/api/openapi.json`, `JwtEmisorTokens.cs`, `VentasApiController.cs`, `ClientesApiController.cs`, `ProductosApiController.cs`.

## Diapositiva 4 — Outbox y entrega al menos una vez

- La venta/cobro y el evento correspondiente se guardan dentro de la misma transacción local.
- `PublicadorOutbox` espera confirmación del broker antes de marcar la fila como publicada.
- El pase corta tras tres fallos consecutivos; las filas continúan pendientes para reintento.
- Puede haber duplicados y variar el orden global tras un fallo; el consumidor usa `EventoId` para ser idempotente.

**Nota del orador:** Explicar la ventana entre confirmación de RabbitMQ y guardado de `PublicadoEn`: el outbox prioriza no perder mensajes y exige deduplicación. Fuente: `ProcesadorOutbox.cs`, TC76 y TC212.

## Diapositiva 5 — Worker, reintentos y DLQ

- `ConsumidorVentasRabbitMq` recibe eventos de ventas y recibos con ACK/NACK manual.
- `MensajeProcesado.EventoId` impide repetir los efectos de un duplicado.
- Errores permanentes van a DLQ; los transitorios permiten tres reintentos con TTL de cinco segundos.
- `PagoRegistrado` crea auditoría, notificación y un archivo `.eml`; no envía correo SMTP.

**Nota del orador:** Diferenciar reintento temporal de poison message y enseñar cómo la DLQ evita perder una entrega que no puede procesarse. Fuente: `ManejadorEntregas.cs`, `PoliticaReintentos.cs`, `ProcesadorPagoRegistrado.cs`.

## Diapositiva 6 — SPA de ventas y facturación

- `AuthContext` guarda el JWT sólo en memoria; una recarga solicita un nuevo login.
- El catálogo permite buscar productos y preparar el carrito.
- `NuevaVenta` envía la clave idempotente; el servidor calcula el total oficial.
- `Factura` muestra e-CF, estado DGII, saldo y descarga PDF.

**Nota del orador:** Recorrer login, catálogo, búsqueda, carrito, nueva venta, facturas y descarga. Aclarar que el total del carrito es referencial y se vuelve a validar en el servidor. Fuente: capturas `100`–`107` y `clients/novatech-spa/src`.

## Diapositiva 7 — Decisiones que protegen el resultado contable

- `Factura.UsuarioEmisorId` atribuye una venta de contado a quien emitió la factura.
- El cuadre conserva pagos aunque el cliente se desactive; las cuentas en litigio no se marcan vencidas.
- La CORS nombrada permite preflight sin token; `405`/`415` regresan `ProblemDetails`.
- Una factura de contado pagada sin pagos de CxC cuadra con saldo cero; las notas de crédito se presentan aparte.

**Nota del orador:** Relacionar cada decisión con su prueba: TC205, TC206, TC207 y TC204/TC208–TC210, más el test de resumen de cobro de la SPA. Fuente: `docs/10_PARTE3_API_MENSAJERIA_SPA.md`.

## Diapositiva 8 — Evidencia y cierre

- Las suites completas registraron 829 aprobadas y cero omitidas/fallidas en net8.0 y net10.0 con RabbitMQ real (02/12/2026).
- La matriz enumera 158 IDs TC70–TC227; ocho dependen del broker real.
- Newman ejecutó 31 solicitudes y 40 aserciones, sin fallas.
- La SPA pasó 87 pruebas Vitest y 2 de Playwright, e incluye el alta de clientes y productos; Edge descargó un PDF cuya firma `%PDF` se verificó.
- El informe `.docx` y la presentación `.pptx` se generan con `docs/entregables/_generador/`. La exploración manual por una persona sigue marcada NO EJECUTADA.

**Nota del orador:** Cerrar mostrando `docs/evidencias/LEEME_ejecucion.md` y la matriz. No afirmar que hubo una exploración manual por una persona. Fuentes numéricas: `docs/11_MATRIZ_PRUEBAS_PARTE3.md` y `docs/evidencias/110_newman_alta_api.txt`.
