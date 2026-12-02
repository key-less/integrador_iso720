# Guion de demostración — Parte 3

**Duración estimada:** 9 minutos. Es una distribución editorial; no se midió una exposición humana.
**Recorrido real usado como referencia:** `scripts/demo-flujo-integral.ps1` y las capturas `docs/evidencias/100_login_parte3.png` a `107_factura_detalle.png`.

## Antes de iniciar

- No reinicializar `NovaTechDb`: contiene datos demo y facturas de las corridas de integración. Está prohibido ejecutar `database drop`.
- Iniciar RabbitMQ con `docker compose up -d` y comprobar `docker compose ps` hasta verlo `healthy`.
- Iniciar Web, Worker y SPA en `https://localhost:7180`, RabbitMQ en loopback y `https://localhost:5173`. Para repetir los comandos locales usados:

  ```powershell
  dotnet run --no-build --framework net8.0 --project src/NovaTech.Web/NovaTech.Web.csproj --launch-profile https
  dotnet run --no-build --framework net8.0 --project src/NovaTech.Worker/NovaTech.Worker.csproj --launch-profile NovaTech.Worker
  npm run dev --prefix clients/novatech-spa -- --host 127.0.0.1 --port 5173
  ```

- La clave de administrador se configura en user-secrets. **No escribirla en las diapositivas, consola grabada ni este guion.** El script Newman la toma sin mostrarla y borra el environment temporal al finalizar.
- El certificado HTTPS de desarrollo debe estar aceptado por el navegador. Las pruebas con RabbitMQ real se ejecutan con Web y Worker detenidos para evitar que compitan por las colas; no lanzarlas durante la demostración en vivo.
- `scripts/demo-flujo-integral.ps1` ejecuta solicitudes que crean una venta/factura de integración en la base actual. Si se vuelve a correr, agregará más datos; no borrar ni reinicializar la base para limpiar la demo.

## Recorrido

| Tiempo estimado | Acción | Qué decir |
|---|---|---|
| 0:00–0:45 | Presentar el sistema y el problema de integración. | «La Parte 3 conecta la API REST de ventas, la publicación durable de eventos, un Worker y un cliente SPA. La API conserva la autoridad sobre precios, inventario, crédito y facturación.» |
| 0:45–2:15 | Mostrar Swagger en `/swagger`: pedir token, pulsar **Authorize** y registrar un cliente con `POST /api/clientes` (201); repetirlo para mostrar el 409 `Duplicado`. | «La API expone autenticación, consulta y alta de clientes y productos, registro idempotente de ventas y consulta/descarga de factura. El alta pasa por las mismas reglas que el formulario web. JWT Bearer y las políticas del servidor deciden el acceso; ocultar una opción en la SPA no sustituye esa validación.» |
| 2:15–4:00 | Ejecutar `scripts/demo-flujo-integral.ps1` y leer el resumen Newman. | «La colección probó autenticación, catálogo, alta de clientes y productos, venta, reintento idempotente, factura, PDF, CORS y errores. El resultado registrado fue 31 solicitudes y 40 aserciones, sin fallas.» |
| 4:00–6:15 | Entrar a la SPA; enseñar catálogo, búsqueda, carrito, producto y la pantalla de nueva venta (`100`–`105`). | «El token vive sólo en memoria. El total del carrito es una referencia: el servidor vuelve a validar precio y reglas de negocio. Para un reintento de red, la clave de operación evita duplicar la venta.» |
| 6:15–7:30 | Mostrar Facturas y una factura de contado (`106`–`107`); pulsar Descargar PDF. | «El detalle muestra el e-CF, el estado DGII y el saldo. Una venta pagada de contado no tiene que aparecer como pago de CxC; por eso el resumen no marca un descuadre falso. La descarga PDF se verificó por HTTPS y se comprobó que el archivo comienza con `%PDF`.» |
| 7:30–9:00 | Mostrar `docker compose ps`, explicar el outbox/Worker y cerrar con los resultados. | «La venta y su evento se guardan en una transacción local. RabbitMQ entrega al menos una vez; el Worker confirma después de procesar y usa el ID del evento para tolerar duplicados. La batería completa pasó 829/829 en net8 y net10 con el broker real.» |

## Cierre y límites que deben explicarse

- Si tres publicaciones del outbox fallan seguidas, ese pase se detiene; las filas siguen pendientes para otro pase. Tras un error el orden global puede variar, por lo que los consumidores son idempotentes.
- El Worker deja el recibo como archivo `.eml`; no envía correo SMTP.
- El navegador abre facturas por identificador; la API de esta parte no publica un listado completo de facturas.
- La corrida observada recorrió estas pantallas con Edge automatizado. **NO EJECUTADA:** una presentación exploratoria manual por una persona. Si durante la exposición se hacen acciones adicionales en pantalla, no presentarlas como ya verificadas.
- El informe y la presentación se regeneran con `docs/entregables/_generador/` (`node build_doc_parte3.js` y `node build_deck_parte3.js`). Al abrir el `.docx`, aceptar la actualización de campos para llenar la tabla de contenido.
