# Reparto de la exposición · NovaTech (ISO-720, Parte 3)

Reparto según las notas de `Presentacion_Parte3_NovaTech_ISO720.pptx` (13 diapositivas), que ya indican quién presenta cada una. Los tiempos son estimados (unos 28 minutos con la demo). Cada quien también responde las preguntas de su área.

| Integrante | Diapositivas | Tema | Tiempo |
|---|---|---|---|
| Yessel Encarnacion (líder) | 1, 2, 13 | Qué aporta la Parte 3, arquitectura y cierre | 3 min |
| Saul Enrique (back-end) | 3, 4, 6 | API REST con JWT, errores y CORS, Worker | 6 min |
| Jose Vasquez (base de datos) | 5, 10 | Outbox transaccional y decisiones contables | 4 min |
| Emmanuel Tejeda (front-end) | 7, 8 | SPA en React y factura en la SPA | 3 min |
| Railinzon Amansio (documentación) | 9 | Revisión de facturación: numeración, e-NCF y notas de crédito | 3 min |
| Kevin De Los Santos (testing) | 11, 12 | Calidad verificada y demostración en vivo | 9 min |

## Qué decir en una frase por persona
- **Yessel:** La Parte 2 dejó la operación segura dentro de la Web; la Parte 3 la abre a otros sistemas con una API REST, eventos por RabbitMQ, un Worker que los procesa y una SPA que vende contra la API.
- **Saul:** La API usa su propio esquema JWT por HTTPS, cada ruta exige su permiso en el servidor y los errores salen siempre como ProblemDetails; vender, registrar clientes o productos pasa por los mismos servicios que las pantallas.
- **Jose:** La venta y su evento se guardan en la misma transacción local (outbox); así no hace falta una transacción distribuida entre SQL Server y RabbitMQ.
- **Emmanuel:** La SPA guarda el token solo en memoria, y el total del carrito es una referencia: el servidor vuelve a calcular precio, crédito y existencia. Las altas de clientes y productos validan en pantalla, pero los duplicados y el dígito verificador los decide la API.
- **Railinzon:** Ningún formulario pide escribir números fiscales: cada prefijo tiene su contador, y una venta se anula con una nota de crédito E34 que conserva la factura original.
- **Kevin:** 829 pruebas en .NET 8 y otras 829 en .NET 10 con RabbitMQ real, 87 + 2 en la SPA y 40 aserciones de Newman, todas en verde; la matriz enlaza cada caso, del TC70 al TC227, con su prueba.

## Preguntas probables
- **¿Por qué JWT y no la misma cookie del sitio web?** (Saul) La API la usan clientes que no son el navegador del sitio. Con un esquema aparte, una cookie robada no sirve para llamar la API y no hace falta antiforgery.
- **¿Qué pasa si la red se corta y la SPA reenvía la venta?** (Saul) La `claveOperacion` es única: el segundo envío devuelve 200 con la misma factura en vez de crear otra.
- **¿Qué pasa si registro por la API un cliente con un RNC que ya existe?** (Saul) Responde 409 `Duplicado` y no crea nada; un RNC o una cédula con dígito verificador inválido da 400.
- **¿Qué pasa si RabbitMQ está caído cuando se vende?** (Jose) La venta se guarda igual; el evento espera en el outbox y el publicador lo envía cuando el broker vuelve.
- **¿Puede llegar un mensaje dos veces?** (Saul o Jose) Sí, la entrega es «al menos una vez». El Worker guarda el `EventoId` con un índice único y descarta el duplicado sin repetir la acción.
- **¿Qué es la DLQ?** (Saul) La cola donde terminan los mensajes que no se pueden procesar: los corruptos de una vez, y los que fallan por algo transitorio después de tres reintentos.
- **¿La factura llega a la DGII?** (Railinzon) No: la emisión es simulada (`EmisorEcfSimulado`). La numeración, la firma y los estados siguen el formato e-CF, pero no hay homologación ni envío real.
- **¿Por qué el Worker no manda correos de verdad?** (Saul) Deja el recibo como archivo `.eml` para revisarlo; conectar un proveedor SMTP quedó fuera del alcance.
- **¿Por qué la SPA no tiene todas las pantallas?** (Emmanuel) Cubre el flujo de venta y factura que pide la parte; administración, reportes y prefacturas siguen en la aplicación web.

## Antes de entrar al salón (15 min)
1. Abrir Docker Desktop y correr `docker compose up -d` hasta que `docker compose ps` muestre `novatech-rabbitmq` como `healthy`.
2. Arrancar la Web (`dotnet run --project src/NovaTech.Web --framework net8.0 --launch-profile https`), el Worker (`dotnet run --project src/NovaTech.Worker --framework net8.0`) y la SPA (`npm run dev --prefix clients/novatech-spa`).
3. Abrir una vez `https://localhost:7180/swagger` y `https://localhost:5173` para aceptar los certificados.
4. No reinicializar la base (`NovaTechDb`): tiene los datos de demostración. No mostrar la contraseña del administrador en pantalla.
5. Seguir el guion de `Guion_Demostracion_Parte3.md`. Zoom del navegador al 110–125 %.
