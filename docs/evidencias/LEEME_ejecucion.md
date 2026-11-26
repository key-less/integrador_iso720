# Evidencia de ejecución — Parte 3

Fecha: 2026-11-26  
Rama: `agentes/02-ejecucion-real`  
Base autorizada: `NovaTechDb` en `(localdb)\MSSQLLocalDB`  
Servicios locales: Web `https://localhost:7180`, SPA `https://localhost:5173`, RabbitMQ loopback `127.0.0.1:5672`.

## Resultados

- Docker Compose: `docker compose config -q` y `docker compose up -d` completados. `novatech-rabbitmq` quedó `healthy`; AMQP y Management UI están publicados sólo en `127.0.0.1`.
- Base de datos: `dotnet ef database update` se aplicó únicamente a `NovaTechDb` hasta `20261126191812_V32_EmisorFactura`. Confirmados `Pagos.ClaveOperacion`, `MensajesSalida`, `NotificacionesPago` y `Secuencias` Id 8 / clave `REC`.
- Modelo EF: `dotnet ef migrations has-pending-model-changes --no-build --project src/NovaTech.Infrastructure/NovaTech.Infrastructure.csproj --startup-project src/NovaTech.Web/NovaTech.Web.csproj --framework net8.0` respondió que no hay cambios desde la última migración.
- Newman: `scripts/demo-flujo-integral.ps1` terminó con código 0: **27 solicitudes, 34 aserciones, 0 fallidas**. La colección cubre autenticación, catálogo, venta, factura, PDF, OpenAPI, CORS y errores HTTP. El script combina la colección con el secreto local `Seed:AdminPassword` en un archivo temporal fuera del repo y lo elimina al terminar; no cambia el environment versionado.
- Suite .NET con RabbitMQ real: `dotnet test src/NovaTech.Tests/NovaTech.Tests.csproj --framework net8.0 --no-restore`: **809 aprobadas, 0 omitidas, 0 fallidas**. Para net10.0 se ejecutó desde `C:\claude` con `dotnet test C:\claude\work\integrador\src\NovaTech.Tests\NovaTech.Tests.csproj --framework net10.0`: **809 aprobadas, 0 omitidas, 0 fallidas**.
- Detección de RabbitMQ: las pruebas se omitían porque el probe usaba `localhost` y Docker publica loopback IPv4. `RabbitMqRealTests` ahora sondea `127.0.0.1`; las pruebas reales de reintentos, TTL, DLQ y consumidor corrieron en ambas versiones.
- SPA: `npm run build --prefix clients/novatech-spa` completó typecheck y build; `npm test --prefix clients/novatech-spa`: **65 aprobadas, 0 fallidas**. Se corrigió el falso aviso de descuadre en factura pagada de contado sin cobros de CxC.
- Flujo de interfaz: Edge cargó la SPA contra la API real con HTTPS, inició sesión, consultó catálogo y factura, y descargó un PDF cuya firma `%PDF` se verificó. Capturas nuevas: `100_login_parte3.png` a `107_factura_detalle.png`.

## Comandos principales

```powershell
docker compose config -q
docker compose up -d
dotnet ef database update --connection "Server=(localdb)\MSSQLLocalDB;Database=NovaTechDb;Trusted_Connection=True;TrustServerCertificate=True" --project src/NovaTech.Infrastructure/NovaTech.Infrastructure.csproj --startup-project src/NovaTech.Web/NovaTech.Web.csproj --framework net8.0
dotnet ef migrations has-pending-model-changes --no-build --project src/NovaTech.Infrastructure/NovaTech.Infrastructure.csproj --startup-project src/NovaTech.Web/NovaTech.Web.csproj --framework net8.0
.\scripts\demo-flujo-integral.ps1
dotnet test src/NovaTech.Tests/NovaTech.Tests.csproj --framework net8.0 --no-restore
npm run build --prefix clients/novatech-spa
npm test --prefix clients/novatech-spa
```

## Pendiente / límite de la evidencia

- **NO EJECUTADO:** una sesión exploratoria manual por una persona. La navegación real se automatizó en Edge y se guardaron las ocho capturas indicadas.
- `docs/evidencias/100_newman_parte3.txt` contiene el resumen de Newman; la salida completa quedó en `%TEMP%` durante la corrida.
- La verificación de migración V32 en base con datos se hizo sin `database drop`; no se tocó ninguna otra base de datos.
