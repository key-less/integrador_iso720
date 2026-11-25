# NovaTech.Worker

Consumidor del evento `VentaRealizada` (Parte 3, sección 3.4 del contrato). Proceso aparte de la Web: lee la cola
`novatech.auditoria.ventas` de RabbitMQ y, por cada venta, en **una sola transacción** registra la marca de
idempotencia (`MensajeProcesado`), una auditoría (`VentaRealizadaRecibida`), el upsert de `ResumenVentasDiario` y una
`NotificacionVenta` con su correo simulado `.eml` (carpeta `Worker:CarpetaCorreos`, por defecto `App_Data/correos`).
El ACK se envía **después** del commit.

## Recibo de ingreso (`PagoRegistrado`)

Además de las ventas, el Worker consume `PagoRegistrado` (clave `pago.registrado` del mismo exchange `novatech.ventas`) desde
`novatech.recibos.pagos`, con su propia cola de reintento (`.reintento`) y DLQ (`.dlq`) y las mismas reglas de arriba. Por cada cobro,
en una sola transacción: marca de idempotencia (consumidor `NovaTech.Worker.Recibos`), auditoría `PagoRegistradoRecibido` y una
`NotificacionPago` con el `.eml` del recibo (datos leídos de la base). El `.eml` no lleva el PDF del recibo: el generador vive en
`NovaTech.Application`, que el Worker no referencia. La Web lo emite desde `FacturacionService.RegistrarPagoAsync`, dentro de la
transacción del cobro y solo si el cobro es nuevo (un reintento con la misma clave no lo repite).

## Arranque

```powershell
docker compose up -d                                   # RabbitMQ 4 con consola en http://localhost:15672 (novatech/novatech)
dotnet run --project src/NovaTech.Worker               # consume (prefetch 10, ACK manual)
```

## Errores

| Caso | Qué hace |
| --- | --- |
| Duplicado (mismo `EventoId`) | ACK sin repetir la acción; log "duplicado ignorado" |
| Poison (JSON roto, campos faltantes, venta inexistente) | `Nack` sin requeue → DLQ `novatech.auditoria.ventas.dlq` |
| Transitorio (BD, E/S) | copia a `novatech.auditoria.ventas.reintento` con `x-intento` + 1 (TTL 5 s, vuelve a la principal); con `x-intento` >= 3 → DLQ |

La clasificación vive en `PoliticaReintentos.Decidir` (marcada `// DECISIÓN DEL EQUIPO`).

## Demostración de fallos

```powershell
dotnet run --project src/NovaTech.Worker -- --Worker:SimularFallo=transitorio   # reintentos y luego DLQ
dotnet run --project src/NovaTech.Worker -- --Worker:SimularFallo=poison        # DLQ directa
./scripts/publicar-mensaje.ps1 -Tipo Duplicado                                  # republica el último evento (mismo MessageId)
./scripts/publicar-mensaje.ps1 -Tipo Poison                                     # mensaje corrupto
```

`--publicar-duplicado [eventoId]` y `--publicar-poison` son los comandos del Worker que usa el script.

## Pruebas

`dotnet test src --framework net8.0` corre todo con dobles en memoria. Las de `[Trait("Categoria","RabbitMQ")]` usan el
broker real y se saltan solas si no hay nada escuchando en `localhost:5672`; usan las colas reales, así que no se
corren con un Worker consumiendo.
