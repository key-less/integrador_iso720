# Parte 2: Seguridad, reportería y procesos de negocio
## Proyecto Integrador ISO-720 · NovaTech Solutions

Este documento describe lo construido en la Parte 2 (Unidades IV, V y VI) sobre la aplicación de la Parte 1. La aplicación conserva su arquitectura de capas (Domain, Application, Infrastructure, Web) y su estrategia Code First; la Parte 2 agrega una migración (`Parte2_SeguridadVentasAuditoria`) y no modifica el comportamiento de los CRUD de la Parte 1, salvo que ahora están protegidos por permisos.

---

## 1. Seguridad (Unidad IV)

### 1.1 Autenticación

| Control | Implementación |
| :--- | :--- |
| Inicio de sesión | Formulario con correo y contraseña; cookie `NovaTech.Auth` (HttpOnly, Secure, SameSite=Strict, 30 min deslizantes). |
| Contraseñas | PBKDF2-HMAC-SHA256, 600 000 iteraciones, sal de 16 bytes; comparación en tiempo constante. Nunca se guardan ni se registran en claro. |
| Mensajes de error | Siempre el mismo texto ("Email o contraseña incorrectos."), exista o no el usuario o esté bloqueada la cuenta. Un usuario inexistente consume el mismo tiempo de PBKDF2 que uno real. |
| Bloqueo de cuenta | 5 intentos fallidos bloquean la cuenta 15 minutos (`PoliticaBloqueo`). Un inicio correcto reinicia el contador. El administrador puede desbloquear desde el detalle del usuario. |
| Redirección | Solo a URLs locales (`Url.IsLocalUrl`), lo que evita *open redirect*. |
| Revocación | Si el usuario se desactiva o cambia de rol, su sesión se invalida en la siguiente solicitud (`ValidacionSesionCookieEvents`). |
| Cambio de contraseña | Cada usuario la cambia desde su menú indicando la actual; una clave actual incorrecta cuenta como intento fallido. La nueva cumple `PasswordPolicy`. |
| Restablecimiento | El administrador asigna una clave nueva desde el detalle del usuario, lo que también levanta el bloqueo. No hay recuperación por correo. |

**Decisión:** se mantuvo la autenticación por cookie y PBKDF2 de la Parte 1 en lugar de migrar a ASP.NET Core Identity. La Parte 2 no exige Identity, la migración habría obligado a reemplazar la tabla `Usuarios` y a reiniciar las contraseñas existentes, y el hash actual ya cumple las recomendaciones de OWASP. Se añadieron los controles que faltaban (bloqueo, permisos, auditoría).

### 1.2 Roles y permisos (RBAC)

Cada permiso es también una política de ASP.NET Core. La matriz vive en un solo lugar (`NovaTech.Domain/Constants/MatrizPermisos.cs`) y la consultan el servidor, el menú y la pantalla *Administración > Roles y Permisos*.

| Permiso | Administrador | Supervisor | Vendedor |
| :--- | :---: | :---: | :---: |
| Clientes: ver / crear | Sí | Sí | Sí |
| Clientes: editar | Sí | Sí | No |
| Clientes: desactivar | Sí | No | No |
| Productos: ver | Sí | Sí | Sí |
| Productos: crear / editar | Sí | Sí | No |
| Productos: desactivar | Sí | No | No |
| Categorías: ver | Sí | Sí | Sí |
| Categorías: gestionar | Sí | Sí | No |
| Inventario: ver | Sí | Sí | Sí |
| Inventario: registrar movimientos | Sí | Sí | No |
| Prefacturas: crear, editar y borrar | Sí | Sí | Sí (solo las propias) |
| Ventas: ver propias | Sí | Sí | Sí |
| Ventas: ver todas | Sí | Sí | No |
| Facturas: emitir (e-CF), reenviar y descargar XML | Sí | Sí | Sí (solo las propias) |
| Facturas: nota de crédito y reemisión | Sí | Sí | No |
| Facturas: ver | Sí | Sí | Sí (solo las propias) |
| Cuentas por cobrar: ver y cobrar | Sí | Sí | No |
| Reporte de ventas | Sí | Sí | Sí (solo sus ventas) |
| Reporte de inventario | Sí | Sí | Sí |
| Reporte de productos más vendidos | Sí | Sí | Sí (solo sus ventas) |
| Reporte de cuentas por cobrar | Sí | Sí | No |
| Exportar reportes | Sí | Sí | Sí |
| Usuarios: gestionar | Sí | No | No |
| Roles y permisos: ver | Sí | No | No |

Los roles `Almacen` y `Facturacion`, heredados de la Parte 1, se conservan con permisos mínimos. `Almacen` además registra los movimientos de inventario.

**Niveles de control aplicados** (Unidad 4.5):
- *Rol y permiso:* `[Authorize(Policy = Permisos.X)]` en cada controlador y acción. Ocultar el menú es solo cortesía de interfaz.
- *Recurso (fila):* quien no tiene `Ventas.VerTodas` solo ve sus ventas, sus facturas y sus datos en los reportes; el filtro se aplica dentro de la consulta, de modo que cambiar el ID en la URL devuelve 404 (protección contra IDOR).
- *Atributo:* el descuento máximo por línea depende del rol (Administrador 30 %, Supervisor 20 %, Vendedor 10 %) y el crédito depende del estado del cliente.

### 1.3 Validaciones

| Capa | Qué valida |
| :--- | :--- |
| Cliente (HTML5 + JS) | Obligatorios, rangos de cantidad (1 a 9999) y descuento (0 a máximo del rol), existencia disponible, producto repetido, crédito disponible del cliente. |
| Servidor (DataAnnotations + `IValidatableObject`) | Las mismas reglas más: al menos una línea, máximo 50 líneas, días de crédito entre 1 y 120, rangos de fechas (máximo 366 días), tope de 100 en el ranking. |
| Servidor (reglas de negocio) | Cliente y productos activos, existencia (UPDATE condicionado), descuento por rol, crédito y cuentas vencidas. El **precio nunca se toma del formulario**: se lee de la base de datos. |
| Personalizadas | `DocumentoIdentidadValidator` (RNC con módulo 11 y cédula con Luhn, Parte 1), `PasswordPolicy`, `PoliticaVentas`, `PoliticaBloqueo`. |

### 1.4 Protección de la aplicación

- **HTTPS/TLS:** redirección HTTP→HTTPS, HSTS (1 año, subdominios) fuera de desarrollo y cookie `Secure`.
- **Encabezados** (`EncabezadosSeguridadMiddleware`): `X-Content-Type-Options`, `X-Frame-Options: DENY`, `Referrer-Policy`, `Permissions-Policy`, `Cache-Control: no-store` en páginas autenticadas y una *Content-Security-Policy* sin `unsafe-inline` para scripts (el JavaScript está en archivos propios).
- **CSRF:** token antiforgery global en todas las acciones POST.
- **Inyección SQL:** solo EF Core con consultas parametrizadas; ningún SQL concatenado.
- **XSS:** Razor codifica la salida por defecto; la CSP limita los orígenes de script.
- **Secretos:** fuera de Desarrollo, las credenciales del administrador solo se configuran con variables de entorno. En Desarrollo, `appsettings.Development.json` trae una credencial compartida, solo para la base LocalDB local, que user-secrets puede reemplazar.
- **Auditoría:** `CreatedBy`/`ModifiedBy` se completan automáticamente con el usuario de la sesión; la tabla `RegistrosAuditoria` guarda ventas, cobros y exportaciones de reportes (usuario, IP, fecha, detalle).

---

## 2. Reportería (Unidad V)

### 2.1 Reportes

| Reporte | Audiencia | Filtros | Ruptura y subtotales | Gráfico |
| :--- | :--- | :--- | :--- | :--- |
| Ventas por período | Gerencia, vendedores (sus ventas) | Fecha inicial y final, cliente, producto, vendedor, estado de factura | Por cliente, vendedor o mes; subtotal por grupo y total general | Ventas por mes |
| Inventario disponible | Almacén, gerencia | Producto o SKU, categoría, existencia (normal, bajo mínimo, agotado) | Por categoría; subtotal de unidades y valor a costo | Valor por categoría |
| Productos más vendidos | Gerencia, vendedores | Fecha inicial y final, cliente, producto, categoría, cantidad (top N) | Ranking con % del total | Unidades por producto |
| Cuentas por cobrar | Finanzas, supervisión | Fecha de emisión, cliente, producto, estado (al día, vencida, saldada, en litigio) | Por cliente; subtotal de monto y saldo | Saldo por antigüedad |

Cada pantalla muestra los **filtros aplicados**, quién y cuándo generó el reporte, y el alcance cuando es limitado (por ejemplo "Solo las ventas registradas por …").

### 2.2 Diseño

El servicio produce un único modelo neutral (`ReporteTabular`). La pantalla, el PDF y el Excel se generan desde ese mismo objeto, por lo que siempre muestran los mismos datos.

- **PDF:** QuestPDF (licencia Community), tamaño carta horizontal, encabezados de tabla repetidos en cada página, numeración "Página x de y".
- **Excel (.xlsx):** ClosedXML, números y fechas con su tipo y formato (no texto), encabezado congelado y columnas autoajustadas.
- **Herramienta elegida:** se generan desde código en lugar de SSRS/Crystal/Jasper porque la aplicación es ASP.NET Core MVC con un solo motor de datos; así los reportes comparten autorización, validación y auditoría con el resto del sistema. Microsoft consolidó SSRS en Power BI Report Server (SQL Server 2025), por lo que no se adoptó una herramienta en transición.

### 2.3 Seguridad y rendimiento al exportar

- Exportar es un permiso distinto de ver (`Reportes.Exportar`) y se verifica en el servidor antes de generar el archivo.
- El nombre del archivo lo genera el servidor; nunca se arma con datos del usuario.
- **Spreadsheet injection:** los textos que empiezan con `=`, `+`, `-` o `@` se escriben como texto con *quote prefix*; el dato original no se altera. Hay pruebas para cuatro cargas distintas.
- Cada exportación queda en la auditoría (reporte, formato, filas y filtros).
- Rango máximo de 366 días y tope de 5 000 filas de detalle; las consultas proyectan solo las columnas necesarias y se evita `SELECT *`.

---

## 3. Procesos de negocio (Unidad VI)

### 3.1 Flujo de venta (v2.5: prefactura y factura electrónica)

`Nueva factura → prefactura (borrador) → vista previa → emitir → factura + e-CF → envío a la DGII`

**Prefactura.** Es una venta en estado *Pendiente* con número `P-AAAA-NNNNNN`. Guardarla valida cliente, productos y descuento máximo del rol y calcula los totales con los precios de la base de datos, pero **no descuenta inventario ni consume e-NCF**; por eso se puede editar (con control de concurrencia por `RowVersion`) y borrar sin dejar rastro. El vendedor solo ve y modifica las suyas. Se permite incluir productos sin existencia: es una cotización y la existencia se valida al emitir.

**Vista previa.** Muestra la representación impresa con marca de agua *PREFACTURA*, el tipo de comprobante que se emitiría y avisos de existencia insuficiente, cliente o producto inactivo. Si el precio de catálogo cambió desde que se guardó, actualiza la prefactura y lo avisa: lo que se previsualiza es lo que se emitiría. No existe un botón que emita sin pasar por aquí.

**Emisión, etapa 1 (una transacción; si algo falla se revierte completa y la prefactura sigue editable):**

1. Marcar la venta como *Facturada* con un UPDATE condicionado a que siga *Pendiente*.
2. Revalidar con los datos de hoy: cliente y productos activos, descuento del rol, precios vigentes y, si es a crédito, límite disponible y ausencia de cuentas vencidas.
3. Por cada producto (en orden de ID para evitar interbloqueos): `UPDATE Inventarios SET CantidadStock = CantidadStock - n WHERE ProductoId = … AND CantidadStock >= n`. Si no afecta ninguna fila, no hay existencia suficiente.
4. Tomar el número de venta (`V-`), el de factura (`F-`) y el e-NCF: **E31** (crédito fiscal) si el cliente tiene RNC, **E32** (consumo) en los demás casos. Si el rango está agotado o vencido, la emisión se rechaza.
5. Generar el XML del e-CF y firmarlo (XMLDSig envuelta, RSA-SHA256). El código de seguridad son los seis primeros caracteres de la firma.
6. Guardar factura, comprobante (*Pendiente de envío*), cuenta por cobrar si es a crédito y auditoría; *commit*.

**Emisión, etapa 2 (fuera de la transacción):** enviar el comprobante por `IEmisorEcf` y guardar la respuesta (*Aceptado*, *Aceptado condicional*, *Rechazado*) con su identificador de seguimiento. Un consumo menor a RD$ 250,000 se informa con un resumen firmado. Si el envío falla por comunicación, el comprobante queda pendiente y se **reenvía** desde el detalle de la factura. Un comprobante rechazado no se reenvía (su e-NCF quedó consumido): se **reemite** con un e-NCF nuevo y el rechazado se conserva como historial.

**Representación impresa.** La misma en pantalla y en PDF: datos del emisor y del comprador, e-NCF, líneas, ITBIS, total, código de seguridad, fecha de firma y código QR con la URL de consulta de la DGII. El XML firmado se descarga desde el detalle.

**Alcance de la simulación.** El emisor es `EmisorEcfSimulado`: valida firma, RNC del emisor, numeración y cuadre de totales y responde al instante. El certificado de desarrollo es autofirmado (`Ecf:Certificado:GenerarSiFalta`) y los datos del emisor son ficticios. La estructura del XML sigue el formato e-CF v1.0 conocido y debe contrastarse con la documentación técnica oficial antes de una certificación real; cambiar el emisor simulado por uno real no toca la facturación.

### 3.2 Consistencia

| Riesgo | Control |
| :--- | :--- |
| Factura sin inventario rebajado | Una sola transacción para venta, detalle, factura, cuenta, inventario y auditoría. |
| Inventario negativo | CHECK `CantidadStock >= 0` más el UPDATE condicionado. |
| Dos ventas por la última unidad | El UPDATE condicionado es atómico; solo una afecta la fila. |
| Doble clic o reintento | `ClaveOperacion` única en la venta (índice único filtrado). La segunda solicitud devuelve la venta ya registrada sin repetir efectos. |
| Numeración duplicada | Tabla `Secuencias` (un UPDATE por número) más índices únicos en venta, factura, nota y e-NCF. |
| Cobro simultáneo de una cuenta | UPDATE condicionado al saldo; solo uno se aplica. |
| Cuentas vencidas sin actualizar | `ExecuteUpdate` set-based al consultar las cuentas, sin proceso nocturno. |
| Salida de bodega mayor a lo disponible | UPDATE condicionado, igual que en la venta. |
| Emitir dos veces la misma prefactura | UPDATE condicionado a `EstadoVenta = Pendiente`; solo una emisión afecta la fila. |
| e-NCF duplicado o con huecos | Tomar un número es un UPDATE sobre `Secuencias` dentro de la transacción: bloquea la fila y, si la emisión se revierte, el número no se consume. |
| Red lenta hacia la DGII | El envío ocurre después del *commit*; si falla, la factura existe y su comprobante queda *Pendiente de envío*. |
| Dos notas de crédito simultáneas | La nota bloquea la fila de la factura; la segunda ya ve lo acreditado por la primera y no puede exceder lo facturado. |
| Nota de crédito mientras entra un cobro | UPDATE de la cuenta condicionado al saldo leído; si cambió, se revierte la nota y se pide reintentar. |

### 3.3 Cobros

El rol Facturación, el Supervisor o el Administrador registran pagos parciales o totales sobre una cuenta, indicando método de pago y referencia. Cada cobro queda en la tabla `Pagos` (y en la auditoría) y se lista en el detalle de la factura. Al saldarse, la cuenta pasa a *Saldada* y la factura a *Pagada*.

### 3.4 Movimientos de bodega

Un producto nuevo nace con existencia 0. Desde *Inventario > Control de Existencias*, los roles Almacén, Supervisor y Administrador registran una **entrada** (compra, recepción) o una **salida** (merma, ajuste) con cantidad y motivo obligatorio. Cada movimiento es una transacción que actualiza el inventario y deja el registro en `RegistrosAuditoria`. La pantalla *Movimientos de Bodega* muestra esas operaciones junto con las ventas y las anulaciones. No se creó una tabla nueva: la auditoría ya guarda usuario, fecha, IP y detalle.

### 3.5 Nota de crédito (reemplaza la anulación de ventas)

Una factura electrónica emitida no se borra ni se edita: se corrige con una **nota de crédito (e-CF tipo 34)** que referencia su e-NCF. La emiten el Supervisor o el Administrador desde el detalle de la factura, con motivo obligatorio, y puede ser:

- **Total:** acredita todo lo que quede de la factura. La factura y la venta pasan a *Anulada*.
- **Parcial:** devuelve las cantidades indicadas por línea. La factura sigue vigente y admite más notas hasta completar lo facturado; la que termina de acreditarla la anula. La última devolución de cada línea acredita el resto exacto, para que los redondeos no dejen centavos sueltos.

En una transacción, lo devuelto vuelve al inventario, la cuenta por cobrar se rebaja y se emite el comprobante firmado. **Una factura con cobros ya se puede acreditar** (antes no se podía anular): lo que el cliente había pagado queda registrado como saldo a su favor en la nota. Solo se emite nota sobre un comprobante aceptado por la DGII. Las facturas anuladas no cuentan en el dashboard, los reportes ni cuentas por cobrar.

### 3.6 Dónde está cada regla

| Regla | Ubicación | Motivo |
| :--- | :--- | :--- |
| Formato y rangos de campos | Interfaz y modelo (DataAnnotations) | Respuesta inmediata; el servidor las repite. |
| Descuento por rol, crédito, existencia | Aplicación (`ConstructorPrefactura`, `EmisionService`, `PoliticaVentas`) | Necesitan contexto del usuario y del cliente; son comprobables con pruebas. |
| Cantidades no negativas, montos no negativos, unicidad | Base de datos (CHECK, UNIQUE, FK) | Integridad declarativa, visible y válida aunque otra aplicación use la base. |
| Auditoría de ventas, cobros y reportes | Aplicación, dentro de la transacción | Visible en el código y revertida junto con la operación. |

No se usaron triggers: la auditoría necesita el usuario de la aplicación (que la base no conoce) y un trigger ocultaría efectos secundarios y dificultaría las pruebas. Un trigger justificable sería uno de solo auditoría sobre `Inventarios` para detectar cambios hechos fuera de la aplicación; uno no recomendable sería el que genere la cuenta por cobrar al insertar la factura, porque escondería una regla de negocio crítica y no tendría acceso al contexto de crédito.

---

## 4. Cómo ejecutar

```powershell
dotnet run --project src/NovaTech.Web --framework net8.0 --launch-profile https
dotnet test NovaTech.sln --framework net8.0
```

La migración, el administrador y los datos de demostración se crean solos al arrancar en Desarrollo (`MigrateAsync` y los sembradores). `DbInitializer` agrega el rol Supervisor a bases creadas en la Parte 1.
