# Matriz de pruebas de la Parte 2
## Proyecto Integrador ISO-720 · NovaTech Solutions

Las pruebas automatizadas se ejecutan con `dotnet test NovaTech.sln --framework net8.0` sobre SQLite en memoria (servicios) y `WebApplicationFactory` (HTTP). Resultado al cierre de esta entrega: **425 aprobadas, 0 fallidas** (331 de la Parte 1 más las nuevas).

| ID | Área | Caso | Resultado esperado | Prueba |
| :--- | :--- | :--- | :--- | :--- |
| TC-12 | Login | Cinco intentos con clave incorrecta | La cuenta se bloquea y rechaza incluso la clave correcta | `BloqueoDeCuentaTests` |
| TC-13 | Login | Inicio correcto tras fallos | El contador se reinicia | `BloqueoDeCuentaTests` |
| TC-14 | Login | Desbloqueo por el administrador / bloqueo expirado | El usuario puede entrar de nuevo | `BloqueoDeCuentaTests` |
| TC-15 | Login | Credenciales incorrectas y usuario inexistente | Mismo mensaje genérico; sin pistas | `AutenticacionTests` (Parte 1) |
| TC-16 | Autorización | Vendedor abre Usuarios, Permisos, Cuentas por cobrar | Redirigido a *Acceso denegado* | `Parte2IntegracionTests` |
| TC-17 | Autorización | Sin sesión abre módulos protegidos | Redirigido al login | `Parte2IntegracionTests` |
| TC-18 | Autorización | Supervisor intenta desactivar un cliente por POST con token | Denegado y el cliente sigue activo | `Parte2IntegracionTests` |
| TC-19 | Autorización | Vendedor abre por URL la venta de otro (IDOR) | 404; el supervisor sí la ve | `Parte2IntegracionTests` |
| TC-20 | Autorización | Matriz de permisos por rol, rol desconocido, rol nulo | Concede solo lo definido | `MatrizPermisosTests` |
| TC-21 | Validación | Cantidad -4 enviada al servidor | *"La cantidad debe estar entre 1 y 9999"*; no se crea la venta | `Parte2IntegracionTests` |
| TC-22 | Validación | Descuento 11 % (Vendedor) / 21 % (Supervisor) | Rechazado por superar el límite del rol; 10 % y 20 % aceptados | `VentaServiceTests` |
| TC-23 | Validación | Rango de reporte mayor a 366 días o fecha inicial posterior a la final | Error de validación | `ReportesYExportacionTests`, `Parte2IntegracionTests` |
| TC-24 | Seguridad | Encabezados de seguridad y CSP sin `unsafe-inline` en scripts | Presentes en la respuesta | `Parte2IntegracionTests` |
| TC-25 | Venta | Venta de contado | Inventario descontado, factura pagada con NCF, sin cuenta por cobrar | `VentaServiceTests` |
| TC-26 | Venta | Venta a crédito (45 días) | Cuenta por cobrar con monto, saldo, vencimiento y estado *Al día*; factura *Emitida* | `VentaServiceTests` |
| TC-27 | Inventario | Cantidad mayor a la existencia | Rechazada; nada cambia | `VentaServiceTests`, `Parte2IntegracionTests` |
| TC-28 | Transacción | Primera línea válida, segunda sin existencia | *Rollback* total: inventario, venta, factura y auditoría intactos | `VentaServiceTests` |
| TC-29 | Idempotencia | Mismo formulario enviado dos veces (misma clave) | Una sola venta y un solo descuento de inventario | `VentaServiceTests`, `Parte2IntegracionTests` |
| TC-30 | Concurrencia | Dos ventas por la última unidad | Gana la primera; la segunda se rechaza | `VentaServiceTests` |
| TC-31 | Crédito | Total mayor al crédito disponible | Rechazada sin tocar el inventario | `VentaServiceTests` |
| TC-32 | Crédito | Cliente con cuenta vencida | No recibe más crédito | `VentaServiceTests` |
| TC-33 | Totales | Precio manipulado en el formulario | Se usa el precio de la base de datos | `VentaServiceTests` |
| TC-34 | Numeración | Dos ventas seguidas | Consecutivos distintos | `VentaServiceTests` |
| TC-35 | Alcance | Vendedor consulta ventas de otro | Solo ve las propias | `VentaServiceTests`, `ReportesYExportacionTests` |
| TC-36 | Reporte | Ventas por período agrupado por cliente | Subtotales por cliente y total general correctos | `ReportesYExportacionTests` |
| TC-37 | Reporte | Filtros por cliente, producto y rango sin datos | Filas correctas / vacío | `ReportesYExportacionTests` |
| TC-38 | Reporte | Productos más vendidos con top 1 | Un solo producto, el de más unidades | `ReportesYExportacionTests` |
| TC-39 | Reporte | Cuentas por cobrar vencidas | Días de atraso y estado *Vencida* derivados de la fecha | `ReportesYExportacionTests` |
| TC-40 | Reporte | Inventario valorizado y filtro de agotados | Valor a costo correcto | `ReportesYExportacionTests` |
| TC-41 | Exportación | PDF y Excel desde la pantalla | Archivo válido con el tipo MIME correcto y auditoría registrada | `Parte2IntegracionTests` |
| TC-42 | Exportación | Datos que comienzan con `=`, `+`, `-`, `@` | Quedan como texto, sin fórmula | `ReportesYExportacionTests` |
| TC-43 | Exportación | Excel conserva los números como números | Total numérico en la celda | `ReportesYExportacionTests` |
| TC-44 | Auditoría | Guardar y modificar un registro con sesión | `CreatedBy` y `ModifiedBy` con el usuario | `AuditoriaAutomaticaTests` |
| TC-45 | Dashboard | Ventas del mes y saldo por cobrar con dos vendedores y una venta del mes anterior | El vendedor solo suma las suyas del mes; el saldo incluye la cuenta vencida | `DashboardIndicadoresTests` |
| TC-46 | Interfaz por rol | Almacén y Vendedor abren el dashboard y los listados | No se muestran enlaces ni botones sin permiso (Clientes, Editar, Desactivar, Alta de producto) | `MenuPorRolTests` |
| TC-47 | Bodega | Entrada a un producto con existencia 0; Vendedor lo intenta por POST | La existencia sube, queda auditada y el producto se puede vender; el Vendedor es rechazado | `InventarioYAnulacionTests`, `OperacionesParte2Tests` |
| TC-48 | Bodega | Salida mayor a lo disponible; cantidad 0 o negativa | Rechazada sin cambios ni auditoría | `InventarioYAnulacionTests`, `OperacionesParte2Tests` |
| TC-49 | Anulación | Anular venta de contado y a crédito; Vendedor lo intenta por POST | Venta y factura *Anuladas*, inventario devuelto, saldo liberado; el Vendedor es rechazado | `InventarioYAnulacionTests`, `OperacionesParte2Tests` |
| TC-50 | Anulación | Anular dos veces la misma venta | El inventario se devuelve una sola vez | `InventarioYAnulacionTests` |
| TC-51 | Anulación | Venta a crédito con un cobro registrado | Rechazada; venta e inventario intactos | `InventarioYAnulacionTests` |
| TC-52 | Contraseña | Cambio con clave actual correcta e incorrecta | Con la correcta cambia; con la incorrecta no cambia y cuenta como intento fallido | `CambioPasswordTests`, `OperacionesParte2Tests` |
| TC-53 | Contraseña | Clave nueva fuera de la política o igual a la actual | Rechazada | `CambioPasswordTests` |
| TC-54 | Contraseña | El administrador restablece una clave; el Vendedor lo intenta | La clave cambia y se levanta el bloqueo; el Vendedor es rechazado | `CambioPasswordTests`, `OperacionesParte2Tests` |

## Verificación manual sugerida para la demostración

1. Entrar como Vendedor: el menú no muestra Cuentas por cobrar ni Administración; pegar `/Facturacion/CuentasPorCobrar` redirige a *Acceso denegado*.
2. Registrar una venta a crédito y mostrar la factura, el inventario rebajado y la cuenta por cobrar.
3. Intentar vender más que la existencia y mostrar que no cambia nada.
4. Entrar como Supervisor, generar los cuatro reportes con filtros y exportar a PDF y Excel.
5. Registrar un pago parcial y luego el saldo, y ver la cuenta pasar a *Saldada*.
6. Comparar el dashboard de Administrador, Vendedor y Almacén: cada uno ve solo sus indicadores y accesos (capturas `60` y `81`-`84` en `docs/evidencias`).
7. Entrar como Almacén y registrar una entrada; ver el cambio en *Control de Existencias* y en *Movimientos de Bodega*.
8. Entrar como Supervisor y anular una venta sin cobros: el inventario vuelve. Intentar lo mismo con una venta con cobros: se rechaza.

Con los datos de demostración activos (`scripts/setup-dev.ps1 -DatosDemo`), los reportes ya muestran tres meses de ventas, cuentas al día, vencidas y saldadas, y dos productos bajo el mínimo.
