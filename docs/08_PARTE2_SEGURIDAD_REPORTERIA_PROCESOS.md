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
| Ventas: crear | Sí | Sí | Sí |
| Ventas: ver propias | Sí | Sí | Sí |
| Ventas: ver todas | Sí | Sí | No |
| Ventas: anular | Sí | Sí | No |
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
- **Secretos:** credenciales del administrador solo en user-secrets o variables de entorno.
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

### 3.1 Flujo de venta

`Seleccionar cliente → agregar productos y cantidades → cálculo de totales → registrar venta → generar factura`

Todo ocurre en **una transacción**; si cualquier paso falla se revierte completo:

1. Validar clave de operación (idempotencia), cliente y productos activos, cantidades y descuento máximo del rol.
2. Calcular totales con los precios de la base de datos: subtotal (neto de descuentos), ITBIS (18 %, configurable en `Facturacion:TasaItbis`) y total.
3. Si es a crédito: verificar que el total más el saldo pendiente no supere el límite y que no existan cuentas vencidas.
4. Por cada producto (en orden de ID para evitar interbloqueos): `UPDATE Inventarios SET CantidadStock = CantidadStock - n WHERE ProductoId = … AND disponible >= n`. Si no afecta ninguna fila, no hay existencia suficiente y se hace *rollback*.
5. Crear la venta, sus detalles y la factura (número consecutivo `F-AAAA-NNNNNN` y NCF `B01` para clientes con RNC o `B02` para los demás).
6. Si es a crédito: crear la cuenta por cobrar (cliente, factura, monto, fecha de emisión, vencimiento, estado). Si no, la factura queda pagada.
7. Registrar la auditoría y confirmar (*commit*).

### 3.2 Consistencia

| Riesgo | Control |
| :--- | :--- |
| Factura sin inventario rebajado | Una sola transacción para venta, detalle, factura, cuenta, inventario y auditoría. |
| Inventario negativo | CHECK `CantidadStock >= 0` más el UPDATE condicionado. |
| Dos ventas por la última unidad | El UPDATE condicionado es atómico; solo una afecta la fila. |
| Doble clic o reintento | `ClaveOperacion` única en la venta (índice único filtrado). La segunda solicitud devuelve la venta ya registrada sin repetir efectos. |
| Numeración duplicada | Índices únicos en venta, factura y NCF; ante colisión se revierte y se reintenta (máximo 3 veces). |
| Cobro simultáneo de una cuenta | UPDATE condicionado al saldo; solo uno se aplica. |
| Cuentas vencidas sin actualizar | `ExecuteUpdate` set-based al consultar las cuentas, sin proceso nocturno. |
| Salida de bodega mayor a lo disponible | UPDATE condicionado, igual que en la venta. |
| Anular dos veces la misma venta | UPDATE condicionado al estado; solo una anulación devuelve el inventario. |
| Anular mientras entra un cobro | UPDATE de la cuenta condicionado a que no tenga pagos; si llegó uno, se revierte toda la anulación. |

### 3.3 Cobros

El rol Facturación, el Supervisor o el Administrador registran pagos parciales o totales sobre una cuenta. Al saldarse, la cuenta pasa a *Saldada* y la factura a *Pagada*. Cada pago queda en la auditoría.

### 3.4 Movimientos de bodega

Un producto nuevo nace con existencia 0. Desde *Inventario > Control de Existencias*, los roles Almacén, Supervisor y Administrador registran una **entrada** (compra, recepción) o una **salida** (merma, ajuste) con cantidad y motivo obligatorio. Cada movimiento es una transacción que actualiza el inventario y deja el registro en `RegistrosAuditoria`. La pantalla *Movimientos de Bodega* muestra esas operaciones junto con las ventas y las anulaciones. No se creó una tabla nueva: la auditoría ya guarda usuario, fecha, IP y detalle.

### 3.5 Anulación de ventas

El Supervisor o el Administrador anulan una venta desde su detalle, indicando un motivo. En una transacción, la venta y la factura pasan a *Anulada*, los productos vuelven al inventario, la cuenta por cobrar queda en saldo 0 (se libera el crédito del cliente) y se registra la auditoría. Las ventas anuladas no cuentan en el dashboard, los reportes ni cuentas por cobrar.

**No se puede anular una venta con cobros registrados**, porque habría que resolver el dinero recibido. Las notas de crédito y las devoluciones parciales quedan fuera de esta entrega.

### 3.6 Dónde está cada regla

| Regla | Ubicación | Motivo |
| :--- | :--- | :--- |
| Formato y rangos de campos | Interfaz y modelo (DataAnnotations) | Respuesta inmediata; el servidor las repite. |
| Descuento por rol, crédito, existencia | Aplicación (`VentaService`, `PoliticaVentas`) | Necesitan contexto del usuario y del cliente; son comprobables con pruebas. |
| Cantidades no negativas, montos no negativos, unicidad | Base de datos (CHECK, UNIQUE, FK) | Integridad declarativa, visible y válida aunque otra aplicación use la base. |
| Auditoría de ventas, cobros y reportes | Aplicación, dentro de la transacción | Visible en el código y revertida junto con la operación. |

No se usaron triggers: la auditoría necesita el usuario de la aplicación (que la base no conoce) y un trigger ocultaría efectos secundarios y dificultaría las pruebas. Un trigger justificable sería uno de solo auditoría sobre `Inventarios` para detectar cambios hechos fuera de la aplicación; uno no recomendable sería el que genere la cuenta por cobrar al insertar la factura, porque escondería una regla de negocio crítica y no tendría acceso al contexto de crédito.

---

## 4. Cómo ejecutar

```powershell
./scripts/setup-dev.ps1 -GenerarPassword      # primera vez: credenciales + base de datos
./scripts/setup-dev.ps1 -DatosDemo            # opcional: usuarios por rol e historial de ventas para la demo
dotnet run --project src/NovaTech.Web --framework net8.0 --launch-profile https
dotnet test NovaTech.sln --framework net8.0
```

La migración se aplica sola en Desarrollo (`MigrateAsync`). `DbInitializer` agrega el rol Supervisor a bases creadas en la Parte 1.
