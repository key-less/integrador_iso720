# Paso 4: Diseño de la Base de Datos y Modelo Entidad-Relación (MER)
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Alcance del Diseño Relacional
El diseño de la base de datos para **NovaTech Solutions** cumple estrictamente con el requerimiento de la Parte 1 de ISO-720, incorporando como mínimo las **10 entidades troncales**, normalizadas en **Tercera Forma Normal (3FN)** y preparadas para soportar las tres fases del proyecto.

### Entidades Modeladas:
1. `Roles` (Roles y perfiles de seguridad)
2. `Usuarios` (Credenciales, información personal y rol)
3. `Clientes` (Clientes individuales y corporativos con RNC/Cédula)
4. `Categorias` (Clasificación de productos)
5. `Productos` (Catálogo maestro, precios, costos, código único)
6. `Inventarios` (Existencia actual de cada producto, relación 1:1 con `Productos`)
7. `Ventas` (Cabecera de transacciones comerciales)
8. `DetalleVentas` (Líneas de venta, producto, cantidad, precio, descuento)
9. `Facturas` (Comprobantes fiscales/facturas legales emitidas)
10. `CuentasPorCobrar` (Saldos pendientes, amortizaciones y fechas de vencimiento)

---

## 2. Diagrama Entidad-Relación (MER)

```mermaid
erDiagram
    ROLES ||--o{ USUARIOS : "tienen asignado"
    USUARIOS ||--o{ VENTAS : "registran"
    CLIENTES ||--o{ VENTAS : "solicitan"
    CATEGORIAS ||--o{ PRODUCTOS : "agrupan"
    PRODUCTOS ||--o{ DETALLE_VENTAS : "se incluyen en"
    PRODUCTOS ||--|| INVENTARIOS : "tiene un registro de"
    VENTAS ||--|{ DETALLE_VENTAS : "contienen"
    VENTAS ||--o| FACTURAS : "generan"
    FACTURAS ||--o| CUENTAS_POR_COBRAR : "originan"
    CLIENTES ||--o{ CUENTAS_POR_COBRAR : "adeudan"

    ROLES {
        int Id PK
        string Nombre
        string Descripcion
    }

    USUARIOS {
        int Id PK
        int RolId FK
        string NombreCompleto
        string Email UK
        string PasswordHash
        string Telefono
    }

    CLIENTES {
        int Id PK
        string NumeroDocumento UK
        string TipoDocumento
        string NombreCompleto
        string RazonSocial
        string Email
        string Telefono
        string Direccion
        decimal LimiteCredito
    }

    CATEGORIAS {
        int Id PK
        string Nombre UK
        string Descripcion
    }

    PRODUCTOS {
        int Id PK
        int CategoriaId FK
        string CodigoSKU UK
        string Nombre
        string Descripcion
        decimal PrecioUnitario
        decimal CostoUnitario
        int StockMinimo
    }

    INVENTARIOS {
        int Id PK
        int ProductoId FK
        int CantidadStock
        string UbicacionAlmacen
        datetime UltimaActualizacion
    }

    VENTAS {
        int Id PK
        string NumeroVenta UK
        int ClienteId FK
        int UsuarioId FK
        datetime FechaVenta
        decimal SubTotal
        decimal ImpuestoTotal
        decimal DescuentoTotal
        decimal TotalGeneral
        string EstadoVenta
    }

    DETALLE_VENTAS {
        int Id PK
        int VentaId FK
        int ProductoId FK
        int Cantidad
        decimal PrecioUnitario
        decimal Descuento
        decimal SubTotalLinea
    }

    FACTURAS {
        int Id PK
        int VentaId FK,UK
        string NumeroFactura UK
        string NCF
        datetime FechaEmision
        datetime FechaVencimiento
        decimal MontoTotal
        string MetodoPago
        string EstadoFactura
    }

    CUENTAS_POR_COBRAR {
        int Id PK
        int FacturaId FK,UK
        int ClienteId FK
        decimal MontoOriginal
        decimal SaldoPendiente
        datetime FechaVencimiento
        string EstadoCuenta
        datetime UltimoPago
    }
```

---

## 3. Diccionario de Datos y Especificación de Tablas

Los nombres de las tablas van en plural y coinciden con los `DbSet` y la migración `InitialCreate`: `Roles`, `Usuarios`, `Clientes`, `Categorias`, `Productos`, `Inventarios`, `Ventas`, `DetalleVentas`, `Facturas` y `CuentasPorCobrar`.

### 3.0 Columnas comunes de auditoría (`BaseEntity`)
Las **10 tablas** heredan de `BaseEntity`, así que todas incluyen estas columnas además de las de su propia tabla. Por eso no se repiten en las tablas 3.1 a 3.10 ni en el diagrama.

| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `IsActive` | `BIT` | NOT NULL, DEFAULT 1 | Borrado lógico. Solo `Roles`, `Usuarios`, `Clientes`, `Categorias` y `Productos` tienen filtro global (`HasQueryFilter`). Las tablas de inventario y financieras no lo tienen, para no ocultar historial. |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Fecha de creación. `SaveChangesAsync` la fija en UTC. |
| `CreatedBy` | `NVARCHAR(MAX)` | NULL | Usuario que creó el registro. Reservado: en la Parte 1 no se llena. |
| `ModifiedAt` | `DATETIME2` | NULL | Fecha de la última modificación. `SaveChangesAsync` la fija en UTC. |
| `ModifiedBy` | `NVARCHAR(MAX)` | NULL | Usuario de la última modificación. Reservado: en la Parte 1 no se llena. |

Todas las llaves foráneas usan `ON DELETE NO ACTION` (`DeleteBehavior.Restrict`), porque los registros no se borran físicamente sino que se desactivan.

### 3.1 Tabla: `Roles`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del rol |
| `Nombre` | `NVARCHAR(50)` | NOT NULL, UNIQUE | Nombre del rol. La semilla crea 4: `Administrador`, `Vendedor`, `Almacen`, `Facturacion` |
| `Descripcion` | `NVARCHAR(200)` | NULL | Alcance y permisos del rol |

### 3.2 Tabla: `Usuarios`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del usuario |
| `RolId` | `INT` | FK -> Roles(Id), NOT NULL | Rol asignado al usuario |
| `NombreCompleto`| `NVARCHAR(100)` | NOT NULL | Nombre y apellidos del usuario |
| `Email` | `NVARCHAR(100)` | NOT NULL, UNIQUE | Correo corporativo (nombre de usuario) |
| `PasswordHash` | `NVARCHAR(256)` | NOT NULL | Hash PBKDF2-HMACSHA256 (600.000 iteraciones), formato `v1:iteraciones:salt:hash` |
| `Telefono` | `NVARCHAR(20)` | NULL | Número de contacto |

### 3.3 Tabla: `Clientes`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del cliente |
| `NumeroDocumento`| `NVARCHAR(20)`| NOT NULL, UNIQUE | RNC o Cédula de identidad |
| `TipoDocumento`| `NVARCHAR(10)` | NOT NULL | Enum `TipoDocumento` guardado como texto: 'RNC', 'Cedula', 'Pasaporte' |
| `NombreCompleto`| `NVARCHAR(150)` | NOT NULL | Nombre personal o de contacto |
| `RazonSocial` | `NVARCHAR(150)` | NULL | Razón social para personas jurídicas |
| `Email` | `NVARCHAR(100)` | NOT NULL | Correo para notificaciones y facturación |
| `Telefono` | `NVARCHAR(20)` | NOT NULL | Teléfono primario |
| `Direccion` | `NVARCHAR(250)` | NULL | Dirección física o de entrega |
| `LimiteCredito` | `DECIMAL(18,2)` | NOT NULL, DEFAULT 0.00 | Límite máximo de crédito asignado |

### 3.4 Tabla: `Categorias`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único de la categoría |
| `Nombre` | `NVARCHAR(80)` | NOT NULL, UNIQUE | Nombre de la categoría (ej. Redes, Servidores) |
| `Descripcion` | `NVARCHAR(250)` | NULL | Detalle de la clasificación |

### 3.5 Tabla: `Productos`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del producto |
| `CategoriaId` | `INT` | FK -> Categorias(Id), NOT NULL| Categoría a la que pertenece |
| `CodigoSKU` | `NVARCHAR(30)` | NOT NULL, UNIQUE | Código interno o SKU único |
| `Nombre` | `NVARCHAR(120)` | NOT NULL | Nombre comercial del producto |
| `Descripcion` | `NVARCHAR(500)` | NULL | Ficha técnica resumida |
| `PrecioUnitario`| `DECIMAL(18,2)`| NOT NULL, CHECK(PrecioUnitario >= 0) | Precio de venta al público |
| `CostoUnitario` | `DECIMAL(18,2)`| NOT NULL, CHECK(CostoUnitario >= 0) | Costo de adquisición para cálculo de margen |
| `StockMinimo` | `INT` | NOT NULL, DEFAULT 5 | Umbral para alertas de reabastecimiento |

### 3.6 Tabla: `Inventarios`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del inventario |
| `ProductoId` | `INT` | FK -> Productos(Id), NOT NULL, UNIQUE | Producto asociado |
| `CantidadStock` | `INT` | NOT NULL, DEFAULT 0 | Existencia física total |
| `UbicacionAlmacen`| `NVARCHAR(50)` | NULL | Pasillo, estante o bodega |
| `UltimaActualizacion`| `DATETIME2`| NOT NULL, DEFAULT GETUTCDATE() | Registro temporal del último movimiento |

### 3.7 Tabla: `Ventas`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador de venta |
| `NumeroVenta` | `NVARCHAR(30)` | NOT NULL, UNIQUE | Consecutivo comercial (ej. VTA-2026-0001) |
| `ClienteId` | `INT` | FK -> Clientes(Id), NOT NULL | Cliente beneficiario |
| `UsuarioId` | `INT` | FK -> Usuarios(Id), NOT NULL | Vendedor responsable |
| `FechaVenta` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Fecha y hora de transacción |
| `SubTotal` | `DECIMAL(18,2)` | NOT NULL | Base imponible |
| `ImpuestoTotal` | `DECIMAL(18,2)` | NOT NULL | Impuestos calculados (ej. ITBIS 18%) |
| `DescuentoTotal`| `DECIMAL(18,2)` | NOT NULL, DEFAULT 0.00 | Descuento comercial aplicado |
| `TotalGeneral` | `DECIMAL(18,2)` | NOT NULL | Monto final a pagar |
| `EstadoVenta` | `NVARCHAR(20)` | NOT NULL | 'Pendiente' (prefactura), 'Facturada', 'Anulada' |
| `MetodoPago` | `NVARCHAR(30)` | NOT NULL, DEFAULT 'Efectivo' | Forma de pago elegida en la prefactura (v2.5) |
| `DiasCredito` | `INT` | NOT NULL, DEFAULT 0 | Plazo pactado cuando el pago es a crédito (v2.5) |
| `RowVersion` | `ROWVERSION` | NOT NULL | Concurrencia optimista al editar la prefactura (v2.5) |

### 3.8 Tabla: `DetalleVentas`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador del renglón |
| `VentaId` | `INT` | FK -> Ventas(Id), NOT NULL | Venta padre |
| `ProductoId` | `INT` | FK -> Productos(Id), NOT NULL | Producto vendido |
| `Cantidad` | `INT` | NOT NULL, CHECK(Cantidad > 0) | Unidades vendidas |
| `PrecioUnitario`| `DECIMAL(18,2)`| NOT NULL | Precio de venta congelado al momento |
| `Descuento` | `DECIMAL(18,2)`| NOT NULL, DEFAULT 0.00 | Descuento por línea |
| `SubTotalLinea` | `DECIMAL(18,2)`| NOT NULL | (Cantidad * PrecioUnitario) - Descuento |

### 3.9 Tabla: `Facturas`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador de factura |
| `VentaId` | `INT` | FK -> Ventas(Id), NOT NULL, UNIQUE | Venta origen |
| `NumeroFactura` | `NVARCHAR(30)` | NOT NULL, UNIQUE | Folio de factura (ej. FACT-2026-0001) |
| `NCF` | `NVARCHAR(19)` | NULL | e-NCF del comprobante vigente (serie E desde la v2.5; las facturas anteriores conservan su NCF serie B) |
| `FechaEmision` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Fecha de facturación |
| `FechaVencimiento`| `DATETIME2`| NOT NULL | Límite para pago a crédito |
| `MontoTotal` | `DECIMAL(18,2)` | NOT NULL | Monto total facturado |
| `MetodoPago` | `NVARCHAR(30)` | NOT NULL | 'Efectivo', 'Tarjeta', 'Transferencia', 'Credito' |
| `EstadoFactura`| `NVARCHAR(20)` | NOT NULL | 'Emitida', 'Pagada', 'Anulada'. El vencimiento lo lleva la cuenta por cobrar |

### 3.10 Tabla: `CuentasPorCobrar`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador de la cuenta |
| `FacturaId` | `INT` | FK -> Facturas(Id), NOT NULL, UNIQUE | Factura a crédito vinculada |
| `ClienteId` | `INT` | FK -> Clientes(Id), NOT NULL | Cliente deudor |
| `MontoOriginal` | `DECIMAL(18,2)` | NOT NULL | Monto inicial de la deuda |
| `SaldoPendiente`| `DECIMAL(18,2)`| NOT NULL | Capital pendiente por amortizar |
| `FechaVencimiento`| `DATETIME2`| NOT NULL | Vencimiento del crédito |
| `EstadoCuenta` | `NVARCHAR(20)` | NOT NULL | 'AlDia', 'Vencida', 'Saldada', 'EnLitigio' |
| `UltimoPago` | `DATETIME2` | NULL | Fecha de último abono recibido |

### 3.11 Tablas de la facturación electrónica (v2.5)

La migración `V25_FacturacionElectronica` elimina `CantidadReservada` y `CantidadDisponible` de `Inventarios` (nada las alimentaba: la prefactura no reserva existencia), agrega tres columnas a `Ventas` y `DescuentoPorcentaje` a `DetalleVentas`, y crea cinco tablas. Al aplicarse rellena `Ventas.MetodoPago` desde la factura de cada venta existente y deja las secuencias internas continuando donde iba la numeración anterior.

**`ComprobantesElectronicos`**: un e-CF firmado. Una factura puede tener varios (el rechazado se conserva como historial y el vigente es el más reciente).

| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `FacturaId` / `NotaCreditoId` | `INT` | FK, NULL; CHECK: exactamente uno de los dos | Documento al que pertenece |
| `TipoEcf` | `NVARCHAR(20)` | NOT NULL | 'CreditoFiscal' (31), 'Consumo' (32), 'NotaCredito' (34) |
| `ENcf` | `NVARCHAR(13)` | NOT NULL, UNIQUE | Serie E + tipo + secuencial de 10 dígitos |
| `FechaVencimientoSecuencia` | `DATETIME2` | NOT NULL | Vigencia del rango autorizado |
| `XmlFirmado` | `NVARCHAR(MAX)` | NOT NULL | e-CF con firma XMLDSig (RSA-SHA256) |
| `CodigoSeguridad` | `NVARCHAR(6)` | NOT NULL | Seis primeros caracteres del valor de la firma |
| `FechaFirma` | `DATETIME2` | NOT NULL | Momento de la firma |
| `EsResumen` | `BIT` | NOT NULL | Consumo bajo RD$ 250,000: se informa con resumen (RFCE) |
| `EstadoDgii` | `NVARCHAR(20)` | NOT NULL | 'PendienteEnvio', 'EnProceso', 'Aceptado', 'AceptadoCondicional', 'Rechazado' |
| `TrackId`, `MensajeDgii`, `FechaRespuesta` | `NVARCHAR(64)`, `NVARCHAR(500)`, `DATETIME2` | NULL | Respuesta del receptor |

**`Secuencias`**: contadores. Las claves `E31`, `E32` y `E34` son los rangos de e-NCF (con tope y vencimiento); `P`, `V`, `F` y `NC` numeran prefacturas, ventas, facturas y notas.

| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Clave` | `NVARCHAR(10)` | NOT NULL, UNIQUE | Identificador del contador |
| `Siguiente` | `BIGINT` | NOT NULL, CHECK (`>= 1`) | Próximo número a entregar |
| `Hasta` | `BIGINT` | NULL | Último número autorizado (solo fiscales) |
| `FechaVencimiento` | `DATETIME2` | NULL | Vigencia del rango (solo fiscales) |

**`NotasCredito`** y **`DetalleNotasCredito`**: corrección o anulación de una factura emitida.

| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `FacturaId` | `INT` | FK -> Facturas(Id), NOT NULL | Factura que modifica |
| `NumeroNota` | `NVARCHAR(30)` | NOT NULL, UNIQUE | Consecutivo interno `NC-AAAA-NNNNNN` |
| `NCF` | `NVARCHAR(19)` | NULL | e-NCF tipo 34 |
| `Motivo` | `NVARCHAR(200)` | NOT NULL | Razón de la nota |
| `Monto`, `MontoItbis` | `DECIMAL(18,2)` | CHECK (`Monto > 0`, `MontoItbis >= 0`) | Total acreditado e ITBIS incluido |
| `EsTotal` | `BIT` | NOT NULL | Verdadero cuando la nota termina de acreditar la factura |
| `SaldoAFavor` | `DECIMAL(18,2)` | CHECK (`0 <= SaldoAFavor <= Monto`) | Parte que el cliente ya había pagado |
| `UsuarioId` | `INT` | FK -> Usuarios(Id) | Quien la emitió |
| Detalle: `DetalleVentaId`, `Cantidad`, `Importe` | `INT`, `INT`, `DECIMAL(18,2)` | FK; CHECK (`Cantidad > 0`, `Importe >= 0`) | Unidades devueltas de cada línea |

**`Pagos`**: cada cobro aplicado a una cuenta por cobrar.

| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `CuentaPorCobrarId` | `INT` | FK, NOT NULL | Cuenta abonada |
| `Fecha` | `DATETIME2` | NOT NULL | Momento del cobro |
| `Monto` | `DECIMAL(18,2)` | CHECK (`> 0`) | Importe recibido |
| `MetodoPago` | `NVARCHAR(30)` | NOT NULL | 'Efectivo', 'Tarjeta', 'Transferencia' |
| `Referencia` | `NVARCHAR(60)` | NULL | Número de transferencia o de autorización |
| `UsuarioId` | `INT` | NULL | Quien lo registró |

### 3.12 Notas de implementación (EF Core / SQL Server)
* **Concurrencia optimista:** `Roles`, `Usuarios`, `Clientes`, `Categorias`, `Productos` e `Inventarios` tienen una columna `RowVersion ROWVERSION NOT NULL`. Los formularios de edición la envían oculta y el servicio rechaza la actualización si otro usuario modificó el registro.
* **Defaults:** todas las tablas tienen `IsActive BIT NOT NULL DEFAULT 1` y `CreatedAt DATETIME2 NOT NULL DEFAULT GETUTCDATE()` (ver 3.0).
* **Relación Producto-Inventario 1:1:** `IX_Inventarios_ProductoId` es UNIQUE. La fila de `Inventarios` se crea en la misma operación que el producto, con stock 0 (TC-05).
* **CHECK adicionales:** `CK_Productos_StockMinimo` (`StockMinimo >= 0`), `CK_Inventarios_CantidadStock` (`>= 0`), `CK_DetalleVentas_PrecioUnitario` y `CK_DetalleVentas_Descuento` (`>= 0`), `CK_Ventas_*` (totales `>= 0`), `CK_Facturas_MontoTotal` y `CK_CuentasPorCobrar_*` (`>= 0`).
* **Enumeraciones:** `TipoDocumento`, `EstadoVenta`, `EstadoFactura`, `MetodoPago` y `EstadoCuenta` son `enum` en el dominio y se guardan como texto (`HasConversion<string>()`) con la longitud indicada en cada tabla.
* **Script:** `docs/script.sql` es el script idempotente generado desde las tres migraciones (`InitialCreate`, `Parte2_SeguridadVentasAuditoria` y `V25_FacturacionElectronica`).

---

## 4. Índices Estratégicos para Optimización de Consultas
Estos son los índices que crea la migración `InitialCreate` (los mismos que hay en `docs/script.sql`):

| Índice | Tabla(Columnas) | Tipo | Propósito |
| :--- | :--- | :--- | :--- |
| `IX_Productos_CodigoSKU` | `Productos(CodigoSKU)` | UNIQUE | SKU único y búsqueda exacta (TC-07) |
| `IX_Productos_Nombre_CategoriaId_IsActive` | `Productos(Nombre, CategoriaId, IsActive)` | No único | Búsqueda multi-criterio del catálogo (TC-08) |
| `IX_Productos_CategoriaId` | `Productos(CategoriaId)` | No único | FK y conteo de productos por categoría (TC-09) |
| `IX_Clientes_NumeroDocumento` | `Clientes(NumeroDocumento)` | UNIQUE | Documento único (TC-02) |
| `IX_Clientes_NombreCompleto_Email_IsActive` | `Clientes(NombreCompleto, Email, IsActive)` | No único | Buscador del listado de clientes |
| `IX_Categorias_Nombre` | `Categorias(Nombre)` | UNIQUE | Nombre de categoría único |
| `IX_Roles_Nombre` | `Roles(Nombre)` | UNIQUE | Nombre de rol único |
| `IX_Usuarios_Email` | `Usuarios(Email)` | UNIQUE | Email único, que se usa como nombre de usuario para el login |
| `IX_Usuarios_RolId` | `Usuarios(RolId)` | No único | FK |
| `IX_Inventarios_ProductoId` | `Inventarios(ProductoId)` | UNIQUE | Relación 1:1 con `Productos` |
| `IX_Ventas_NumeroVenta` | `Ventas(NumeroVenta)` | UNIQUE | Consecutivo de venta |
| `IX_Ventas_ClienteId`, `IX_Ventas_UsuarioId` | `Ventas(ClienteId)`, `Ventas(UsuarioId)` | No único | FK |
| `IX_DetalleVentas_VentaId`, `IX_DetalleVentas_ProductoId` | `DetalleVentas(VentaId)`, `DetalleVentas(ProductoId)` | No único | FK y regla de ventas pendientes al desactivar un producto |
| `IX_Facturas_NumeroFactura` | `Facturas(NumeroFactura)` | UNIQUE | Folio único |
| `IX_Facturas_VentaId` | `Facturas(VentaId)` | UNIQUE | Relación 1:1 Venta-Factura |
| `IX_CuentasPorCobrar_FacturaId` | `CuentasPorCobrar(FacturaId)` | UNIQUE | Relación 1:1 Factura-Cuenta |
| `IX_CuentasPorCobrar_ClienteId` | `CuentasPorCobrar(ClienteId)` | No único | FK |
