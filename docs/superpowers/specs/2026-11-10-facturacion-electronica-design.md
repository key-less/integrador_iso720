# Diseño: Facturación con prefactura y e-CF (NovaTech v2.5, sub-proyecto 1)

Fecha: 2026-11-10 · Rama base: `feature/parte2` · Estado: pendiente de revisión

## 1. Objetivo

Reestructurar la facturación para que:

1. Se pueda preparar una **prefactura**, editarla, borrarla y previsualizarla antes de emitir.
2. La emisión produzca un **comprobante fiscal electrónico (e-CF)** con el formato de la DGII: e-NCF serie E, XML firmado, código de seguridad y código QR.
3. La factura emitida se vea e imprima con un **formato fiscal** (pantalla y PDF).
4. Una factura emitida se corrija con **nota de crédito**, no borrándola.
5. Desaparezca la columna **Reservado** del inventario, que no tiene uso.

Fuera de alcance: conexión real a los servicios de la DGII (queda detrás de una interfaz), nota de débito (E33), comprobantes de compras y gastos (E41, E43), auditoría de seguridad y rediseño visual general (sub-proyectos 3 y 4).

## 2. Defectos del diseño actual que este trabajo corrige

| # | Defecto | Dónde | Corrección |
|---|---|---|---|
| D1 | Registrar la venta la factura de inmediato; no hay borrador ni vista previa | `VentaService.EjecutarVentaAsync` | Flujo prefactura → emisión (§3) |
| D2 | NCF serie B (papel) calculado como "máximo + 1", sin rango autorizado ni vencimiento | `SiguienteNumeroAsync` | Tabla de secuencias con `UPDATE` atómico (§4.3) |
| D3 | Anular marca la factura como `Anulada` sin documento fiscal, y no se permite si hay cobros | `VentaService.AnularAsync` | Nota de crédito E34 (§3.5) |
| D4 | `EstadoFactura.Vencida` existe pero nada lo asigna; solo la cuenta por cobrar pasa a vencida | `FacturacionService.ActualizarEstadosAsync` | Se elimina el valor; el vencimiento vive solo en `CuentaPorCobrar` |
| D5 | Los cobros no dejan registro propio: solo `UltimoPago` y un texto en auditoría | `RegistrarPagoAsync` | Tabla `Pagos` (§4.5) |
| D6 | La factura impresa no muestra RNC del emisor, tipo de comprobante ni ITBIS por línea | `Facturacion/Details.cshtml` | Representación impresa (§6) |
| D7 | `CantidadReservada` siempre vale 0 y aun así se resta en todas las consultas de disponibilidad | `Inventario` y servicios | Se elimina la columna (§4.6) |
| D8 | Dos menús (Ventas y Facturación) para un mismo documento | `_Layout.cshtml` | Un solo módulo Facturación (§7) |

## 3. Flujo

```
Nueva factura ──► Prefactura (Venta Pendiente) ──► Vista previa ──► Emitir ──► Factura + e-CF
                     │                                                            │
                     └─ editar / borrar                                           └─► Nota de crédito E34
```

### 3.1 Guardar prefactura
Crea una `Venta` en estado `Pendiente` con sus líneas y totales calculados con los precios vigentes.
No descuenta inventario, no consume e-NCF y no crea cuenta por cobrar.
Número provisional `P-AAAA-000001`. La clave de idempotencia (`ClaveOperacion`) se conserva.

### 3.2 Editar y borrar
Solo en estado `Pendiente`. Puede hacerlo quien la creó, o quien tenga `Ventas.VerTodas`.
Borrar es eliminación física de la venta y sus líneas, con registro `PrefacturaEliminada` en auditoría.
La edición usa `RowVersion` (concurrencia optimista), igual que los catálogos.

### 3.3 Vista previa
Muestra la representación impresa final con la marca de agua "PREFACTURA – SIN VALOR FISCAL", sin e-NCF, sin QR y sin código de seguridad.
Antes de mostrarla se recalculan los totales con los precios del catálogo; si alguno cambió desde que se guardó, se actualiza la prefactura y se avisa.
También advierte, sin bloquear, si la existencia actual no alcanza.

### 3.4 Emitir
Se hace desde la vista previa, con un botón de confirmación. Dos etapas:

**Etapa 1, una transacción de base de datos:**
1. Venta sigue `Pendiente` (`UPDATE` condicionado; dos emisiones simultáneas no pueden ganar ambas).
2. Cliente y productos activos; descuento dentro del máximo del rol; crédito permitido si es a crédito.
3. Recalcular totales con precios vigentes.
4. Descontar inventario con `UPDATE` condicionado por producto.
5. Asignar número definitivo `V-AAAA-000001` y `F-AAAA-000001`.
6. Tomar el siguiente e-NCF de la secuencia del tipo que corresponda.
7. Generar el XML del e-CF y firmarlo.
8. Guardar `Factura`, `ComprobanteElectronico` (estado `PendienteEnvio`), `CuentaPorCobrar` si es a crédito, y auditoría.

Si cualquier paso falla, se revierte todo y la prefactura sigue intacta.

**Etapa 2, fuera de la transacción:** enviar el comprobante al emisor (`IEmisorEcf`) y guardar la respuesta (`Aceptado`, `AceptadoCondicional`, `Rechazado` o `EnProceso`) con su identificador de seguimiento y mensaje.
Si el envío falla, el comprobante queda en `PendienteEnvio` y la pantalla de la factura ofrece "Reenviar a la DGII". Una llamada de red nunca mantiene abierta la transacción.

### 3.5 Nota de crédito (E34)
Reemplaza la anulación. Se emite sobre una factura `Aceptado` o `AceptadoCondicional`, con motivo obligatorio.

- **Total**: revierte la factura completa. Devuelve el inventario. Si hay cuenta por cobrar, el saldo baja a 0. La venta pasa a `Anulada` y la factura a `Anulada`.
- **Parcial**: se eligen líneas y cantidades a devolver. Devuelve ese inventario y reduce el saldo de la cuenta por cobrar por el monto de la nota.

Si el monto de la nota supera el saldo pendiente (porque ya hubo cobros), la diferencia queda como **saldo a favor del cliente** registrado en la nota; devolver ese dinero es un proceso manual fuera del sistema.
La suma de notas de crédito de una factura nunca supera su total.
La nota lleva su propio e-NCF, XML firmado (con la referencia al e-NCF modificado) y pasa por el mismo envío.

### 3.6 Tipo de comprobante

| Cliente | Tipo | Envío |
|---|---|---|
| Con RNC | E31, Factura de Crédito Fiscal Electrónica | e-CF completo |
| Con cédula, total ≥ RD$250,000 | E32, Factura de Consumo Electrónica | e-CF completo |
| Con cédula, total < RD$250,000 | E32 | Resumen (RFCE); el XML completo se conserva localmente |
| Cualquiera (nota de crédito) | E34 | e-CF completo |

El umbral de RD$250,000 es configurable (`Ecf:UmbralResumenConsumo`).

## 4. Datos

### 4.1 `Venta` (cambia)
- `NumeroVenta` admite el prefijo `P-` mientras está `Pendiente`.
- Nuevos: `MetodoPago` y `DiasCredito` (hoy viven solo en la factura, y la prefactura los necesita antes de que exista), `RowVersion`.
- `EstadoVenta` se mantiene: `Pendiente` (prefactura), `Facturada`, `Anulada`.

### 4.2 `ComprobanteElectronico` (nueva)
Un registro por cada e-CF emitido; lo referencian `Factura` y `NotaCredito`.

| Campo | Tipo | Nota |
|---|---|---|
| `TipoEcf` | enum (31, 32, 34) | guardado como texto |
| `ENcf` | `char(13)`, único | `E` + tipo (2) + secuencia (10) |
| `FechaVencimientoSecuencia` | fecha | copiada de la secuencia al emitir |
| `XmlFirmado` | `nvarchar(max)` | documento completo |
| `CodigoSeguridad` | `char(6)` | primeros 6 caracteres del `SignatureValue` |
| `FechaFirma` | fecha y hora UTC | |
| `EsResumen` | bool | consumo < umbral |
| `EstadoDgii` | enum | `PendienteEnvio`, `EnProceso`, `Aceptado`, `AceptadoCondicional`, `Rechazado` |
| `TrackId`, `MensajeDgii`, `FechaRespuesta` | texto, texto, fecha | respuesta del emisor |

### 4.3 `SecuenciaComprobante` (nueva)
`TipoEcf` (único), `Desde`, `Hasta`, `Siguiente`, `FechaVencimiento`.
El siguiente número se toma con un solo `UPDATE ... SET Siguiente = Siguiente + 1 WHERE TipoEcf = @t AND Siguiente <= Hasta AND FechaVencimiento >= @hoy`. Si no afecta ninguna fila, la emisión se rechaza con "Secuencia de e-NCF agotada o vencida".
El dashboard avisa a quien tenga `Facturacion.Emitir` cuando queda menos del 10 % del rango o faltan menos de 30 días para el vencimiento.
Datos iniciales: un rango de prueba por cada tipo (31, 32, 34).

### 4.4 `Factura` (cambia) y `NotaCredito` (nueva)
- `Factura`: `NCF` pasa a 13 caracteres; nuevo `ComprobanteElectronicoId` (nulo en las facturas históricas serie B, que se conservan tal cual). `EstadoFactura` queda en `Emitida`, `Pagada`, `Anulada`.
- `NotaCredito`: `FacturaId`, `ComprobanteElectronicoId`, `Motivo` (200), `Monto`, `MontoItbis`, `EsTotal`, `SaldoAFavor`, y sus líneas `DetalleNotaCredito` (`DetalleVentaId`, `Cantidad`, `Importe`).

### 4.5 `Pago` (nueva)
`CuentaPorCobrarId`, `Fecha`, `Monto`, `MetodoPago`, `Referencia` (opcional, 60), `UsuarioId`.
`RegistrarPagoAsync` inserta el pago en la misma transacción en que baja el saldo. `CuentaPorCobrar.UltimoPago` se conserva.
La pantalla de la factura lista sus pagos.

### 4.6 `Inventario` (cambia)
Se eliminan `CantidadReservada`, su `CHECK` y la columna calculada `CantidadDisponible`. "Disponible" pasa a ser `CantidadStock` en consultas, DTOs, vistas y reportes.

### 4.7 Migración
Una sola migración, `V25_FacturacionElectronica`. Las ventas y facturas existentes no se modifican: las facturas serie B quedan sin comprobante electrónico y se muestran con la etiqueta "Comprobante serie B (histórico)". `Venta.MetodoPago` se rellena desde la factura existente. `docs/script.sql` se regenera.

## 5. Motor e-CF

Carpeta nueva `NovaTech.Application/Ecf`, con unidades pequeñas e independientes:

| Unidad | Responsabilidad | Depende de |
|---|---|---|
| `GeneradorXmlEcf` | Construye el XML del e-CF (encabezado, emisor, comprador, totales, detalle, referencia en E34) a partir de un modelo de datos plano | nada (función pura) |
| `GeneradorXmlResumen` | Construye el RFCE de una factura de consumo | nada |
| `FirmadorXml` | Firma XML (XMLDSig envuelta, RSA-SHA256) y extrae el código de seguridad | `IProveedorCertificado` |
| `IProveedorCertificado` | Entrega el certificado con su clave privada | configuración |
| `GeneradorQr` | Arma la URL de consulta de timbre y produce el QR en SVG y PNG | paquete QRCoder |
| `IEmisorEcf` | `EnviarAsync(comprobante)` y `ConsultarEstadoAsync(trackId)` | — |
| `EmisorEcfSimulado` | Implementación local de `IEmisorEcf` | `FirmadorXml` (para verificar) |
| `ServicioEmision` | Orquesta la etapa 1 y la etapa 2 de §3.4 | todo lo anterior |

**Formato.** La estructura del XML, el algoritmo de firma y los parámetros del QR se toman de la documentación oficial ("Formato Comprobante Fiscal Electrónico (e-CF) v1.0", "Formato Resumen Factura Consumo Electrónica v1.0" y "Descripción Técnica de Facturación Electrónica"). La primera tarea del plan es leer esos tres documentos y fijar las plantillas de prueba; los puntos ya confirmados son:

- Código de seguridad: primeros 6 caracteres del `SignatureValue`.
- QR general: `https://ecf.dgii.gov.do/ecf/ConsultaTimbre?` con RNC del emisor, RNC del comprador, e-NCF, fecha de emisión, monto total, fecha de firma y código de seguridad.
- QR de consumo < RD$250,000: `https://fc.dgii.gov.do/eCF/ConsultaTimbreFC?` con RNC del emisor, e-NCF, monto total y código de seguridad.
- El QR va en la parte inferior izquierda de la representación impresa.

**ITBIS.** Todos los productos se tratan como gravados al 18 % (`Facturacion:TasaItbis`), que es como funciona hoy el sistema. Cada línea del XML lleva su indicador de facturación y su ITBIS. No se agregan productos exentos.

**Certificado.** `Ecf:Certificado:Ruta` y `Ecf:Certificado:Password`. En Development, si el archivo no existe, se genera un certificado autofirmado de pruebas en `App_Data/` (ignorado por git). Fuera de Development, la aplicación no arranca sin certificado configurado. La contraseña del certificado nunca se escribe en logs.

**Emisor simulado.** Verifica la firma, que el e-NCF tenga 13 caracteres y tipo válido, que el RNC del emisor coincida con la configuración y que los totales cuadren (subtotal + ITBIS = total). Responde `Aceptado` con un `TrackId` generado, o `Rechazado` con el motivo. `Ecf:Simulador:ForzarRechazo` permite demostrar el caso de rechazo. Las URL del QR apuntan a la DGII real, así que al escanear un comprobante simulado la DGII responderá "No encontrado"; la factura lo indica con la leyenda "Ambiente de simulación".

**Rechazo.** Un comprobante `Rechazado` no se reenvía: su e-NCF queda consumido. La factura muestra el motivo y la acción "Emitir nota de crédito" queda deshabilitada; el supervisor corrige la causa y usa "Reemitir", que genera un comprobante nuevo con e-NCF nuevo para la misma factura. El comprobante rechazado se conserva como historial.

**Datos del emisor.** Sección `Emisor` en configuración: RNC, razón social, nombre comercial, dirección, teléfono, correo. Valores ficticios de NovaTech con un RNC que pasa el validador mod-11.

## 6. Representación impresa

Una sola plantilla de contenido, con dos salidas que deben coincidir: vista Razor (pantalla e impresión) y PDF con QuestPDF (descarga).

```
┌───────────────────────────────────────────────────────────────┐
│ NOVATECH SOLUTIONS, SRL            FACTURA DE CRÉDITO FISCAL  │
│ RNC 1-30-00000-1                   ELECTRÓNICA                │
│ Dirección · Teléfono · Correo      e-NCF: E310000000001       │
│                                    Vence secuencia: 31/12/2027│
│                                    Fecha de emisión: 10/11/2026│
├───────────────────────────────────────────────────────────────┤
│ Cliente: Razón social              RNC/Cédula: ...            │
│ Dirección: ...                     Condición: Crédito 30 días │
│ Vendedor: ...                      Vence: 10/12/2026          │
├────┬──────────────┬──────┬─────────┬────────┬────────┬────────┤
│SKU │ Descripción  │ Cant.│ Precio  │ Desc.  │ ITBIS  │ Importe│
├────┴──────────────┴──────┴─────────┴────────┴────────┴────────┤
│ [QR]  Código de seguridad: A1b2C3      Subtotal gravado  0.00 │
│       Fecha de firma: 10-11-2026 14:32 Descuento         0.00 │
│       Estado DGII: Aceptado            ITBIS 18 %        0.00 │
│                                        TOTAL RD$         0.00 │
└───────────────────────────────────────────────────────────────┘
```

- La nota de crédito usa la misma plantilla, con el título "NOTA DE CRÉDITO ELECTRÓNICA" y el bloque "Modifica e-NCF … · Motivo …".
- La prefactura usa la misma plantilla con marca de agua y sin el bloque de QR.
- Hoja de estilos de impresión propia (`factura.css`): tamaño carta, sin menú ni botones.
- Acciones en pantalla: Imprimir, Descargar PDF, Descargar XML (solo con `Facturacion.Emitir`).

## 7. Pantallas y navegación

Un solo módulo **Facturación** en el menú; desaparece el menú Ventas.

| Opción de menú | Ruta | Contenido |
|---|---|---|
| Nueva factura | `Facturacion/Nueva` | Editor de prefactura |
| Prefacturas | `Facturacion/Prefacturas` | Borradores; acciones Editar, Vista previa, Borrar |
| Facturas emitidas | `Facturacion/Index` | Listado con tipo, e-NCF, estado de pago y estado DGII |
| Notas de crédito | `Facturacion/NotasCredito` | Listado |
| Cuentas por cobrar | `Facturacion/CuentasPorCobrar` | Como hoy, más método y referencia del pago |

**Editor de prefactura.** Es el formulario actual de venta (cliente y pago, productos, totales) con estos cambios:
- Muestra en vivo qué comprobante se emitirá ("Se emitirá: Factura de Crédito Fiscal Electrónica E31") según el cliente elegido.
- Totales con ITBIS por línea.
- Dos botones: **Guardar prefactura** y **Guardar y previsualizar**. No existe un botón que emita sin pasar por la vista previa.

**Vista previa.** La representación impresa con marca de agua, los avisos de precio y existencia, y los botones **Emitir factura electrónica** (pide confirmación), **Editar** y **Borrar**.

**Factura emitida.** La representación impresa, el estado DGII, los pagos, las notas de crédito asociadas y las acciones.

Las rutas antiguas `/Ventas/*` devuelven 404; no se mantienen redirecciones.

## 8. Permisos

| Permiso | Qué permite | Roles |
|---|---|---|
| `Ventas.Crear` | Crear, editar y borrar prefacturas propias | Administrador, Supervisor, Vendedor |
| `Ventas.VerPropias` / `Ventas.VerTodas` | Alcance de prefacturas y facturas visibles | como hoy |
| `Facturacion.Emitir` (nuevo) | Emitir, reenviar, descargar XML | Administrador, Supervisor, Vendedor |
| `Facturacion.NotaCredito` (nuevo) | Emitir notas de crédito y reemitir rechazadas | Administrador, Supervisor |
| `Facturacion.Ver`, `Facturacion.Cobrar` | sin cambio | como hoy |
| `Ventas.Anular` | **se elimina** | — |

Todas las consultas de prefacturas, facturas, notas, XML y PDF aplican el alcance por usuario (`AlcanceDeVentas`), de modo que cambiar el `id` en la URL no expone documentos ajenos.

## 9. Errores

| Situación | Resultado |
|---|---|
| Existencia insuficiente al emitir | Se revierte; la prefactura queda intacta; mensaje con el SKU |
| Crédito excedido o cuentas vencidas al emitir | Igual, con el mensaje actual |
| Secuencia agotada o vencida | Se revierte; mensaje para el supervisor |
| Fallo al firmar (certificado ausente o inválido) | Se revierte; se registra el error sin datos del certificado |
| Fallo de envío | Factura emitida, comprobante `PendienteEnvio`, acción "Reenviar" |
| Rechazo de la DGII | Factura visible con motivo; "Reemitir" para supervisor |
| Editar o borrar una prefactura ya emitida | Rechazado: "La prefactura ya fue emitida" |
| Dos usuarios editan la misma prefactura | Conflicto de concurrencia con el mensaje existente |

## 10. Pruebas

Desarrollo guiado por pruebas, sobre SQLite en memoria como el resto del proyecto. Las sumas de decimales se hacen en memoria (restricción conocida de SQLite).

- **Prefactura**: guardar no toca inventario ni secuencias; editar; borrar; alcance por usuario; concurrencia.
- **Emisión**: caso feliz E31 y E32; existencia insuficiente revierte todo; dos emisiones simultáneas de la misma prefactura; recálculo de precios; crédito.
- **Secuencias**: numeración consecutiva, agotamiento, vencimiento, sin duplicados bajo concurrencia.
- **XML**: estructura por tipo (31, 32, 34, RFCE) contra plantillas fijas; totales; referencia en E34.
- **Firma**: el documento firmado se verifica; alterarlo invalida la firma; código de seguridad = 6 primeros caracteres.
- **QR**: URL correcta para e-CF general y para consumo menor al umbral.
- **Emisor simulado**: acepta, rechaza por firma inválida, por totales y por rechazo forzado.
- **Nota de crédito**: total, parcial, con cobros previos (saldo a favor), tope por factura, devolución de inventario.
- **Pagos**: se registra el pago; saldo y estado correctos.
- **Inventario**: disponibilidad sin `Reservado`; la migración se aplica sobre datos existentes.
- **Integración HTTP**: flujo completo prefactura → vista previa → emisión → PDF; permisos por rol; rutas `/Ventas` en 404.
- **Esquema**: `EsquemaSqlServerTests` y `RestriccionesBaseDatosTests` actualizados.

Las pruebas existentes de `Ventas.Anular` y de `CantidadReservada` se reescriben para el comportamiento nuevo. Criterio de cierre: build sin advertencias en net8.0 y net10.0, `dotnet format` limpio, toda la suite en verde, sin paquetes vulnerables.

## 11. Dependencias nuevas

- `System.Security.Cryptography.Xml` (Microsoft, MIT): firma XMLDSig.
- `QRCoder` (MIT): generación del QR.

## 12. Orden de construcción

1. Lectura de los formatos DGII y plantillas XML de prueba.
2. Datos: entidades, configuración EF, migración, eliminación de `Reservado`.
3. Prefactura: guardar, editar, borrar, listar.
4. Motor e-CF: XML, firma, QR, emisor simulado.
5. Emisión y vista previa.
6. Pagos y nota de crédito.
7. Representación impresa (Razor y PDF) y navegación.
8. Datos de demostración, documentación (`docs/08`, `docs/09`, `docs/04`, `handoff.md`) y `graphify update`.
