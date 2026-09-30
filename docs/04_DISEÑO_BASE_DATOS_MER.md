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
6. `Inventario` (Stock actual, movimientos, almacén y puntos de reorden)
7. `Ventas` (Cabecera de transacciones comerciales)
8. `DetalleVenta` (Líneas de venta, producto, cantidad, precio, descuento)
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
    PRODUCTOS ||--o{ INVENTARIOS : "poseen registros de"
    VENTAS ||--|{ DETALLE_VENTAS : "contienen"
    VENTAS ||--o| FACTURAS : "generan"
    FACTURAS ||--o| CUENTAS_POR_COBRAR : "originan"
    CLIENTES ||--o{ CUENTAS_POR_COBRAR : "adeudan"

    ROLES {
        int Id PK
        string Nombre
        string Descripcion
        boolean IsActive
    }

    USUARIOS {
        int Id PK
        int RolId FK
        string NombreCompleto
        string Email UK
        string PasswordHash
        string Telefono
        boolean IsActive
        datetime CreatedAt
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
        boolean IsActive
        datetime CreatedAt
    }

    CATEGORIAS {
        int Id PK
        string Nombre UK
        string Descripcion
        boolean IsActive
        datetime CreatedAt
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
        boolean IsActive
        datetime CreatedAt
    }

    INVENTARIOS {
        int Id PK
        int ProductoId FK
        int CantidadStock
        int CantidadReservada
        int CantidadDisponible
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
        boolean IsActive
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

### 3.1 Tabla: `Roles`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del rol |
| `Nombre` | `NVARCHAR(50)` | NOT NULL, UNIQUE | Nombre del rol (ej. Administrador, Vendedor) |
| `Descripcion` | `NVARCHAR(200)` | NULL | Alcance y permisos del rol |
| `IsActive` | `BIT` | NOT NULL, DEFAULT 1 | Estado lógico del rol |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Fecha de creación del registro |

### 3.2 Tabla: `Usuarios`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del usuario |
| `RolId` | `INT` | FK -> Roles(Id), NOT NULL | Rol asignado al usuario |
| `NombreCompleto`| `NVARCHAR(100)` | NOT NULL | Nombre y apellidos del usuario |
| `Email` | `NVARCHAR(100)` | NOT NULL, UNIQUE | Correo corporativo (nombre de usuario) |
| `PasswordHash` | `NVARCHAR(256)` | NOT NULL | Contraseña cifrada (PBKDF2 / Argon2 / SHA-256) |
| `Telefono` | `NVARCHAR(20)` | NULL | Número de contacto |
| `IsActive` | `BIT` | NOT NULL, DEFAULT 1 | Estado activo/inactivo (Soft delete) |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Auditoría de creación |
| `ModifiedAt` | `DATETIME2` | NULL | Auditoría de última modificación |

### 3.3 Tabla: `Clientes`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del cliente |
| `NumeroDocumento`| `NVARCHAR(20)`| NOT NULL, UNIQUE | RNC o Cédula de identidad |
| `TipoDocumento`| `NVARCHAR(10)` | NOT NULL | 'RNC', 'Cedula', 'Pasaporte' |
| `NombreCompleto`| `NVARCHAR(150)` | NOT NULL | Nombre personal o de contacto |
| `RazonSocial` | `NVARCHAR(150)` | NULL | Razón social para personas jurídicas |
| `Email` | `NVARCHAR(100)` | NOT NULL | Correo para notificaciones y facturación |
| `Telefono` | `NVARCHAR(20)` | NOT NULL | Teléfono primario |
| `Direccion` | `NVARCHAR(250)` | NULL | Dirección física o de entrega |
| `LimiteCredito` | `DECIMAL(18,2)` | NOT NULL, DEFAULT 0.00 | Límite máximo de crédito asignado |
| `IsActive` | `BIT` | NOT NULL, DEFAULT 1 | Borrado lógico (Activo/Inactivo) |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Auditoría |
| `ModifiedAt` | `DATETIME2` | NULL | Auditoría |

### 3.4 Tabla: `Categorias`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único de la categoría |
| `Nombre` | `NVARCHAR(80)` | NOT NULL, UNIQUE | Nombre de la categoría (ej. Redes, Servidores) |
| `Descripcion` | `NVARCHAR(250)` | NULL | Detalle de la clasificación |
| `IsActive` | `BIT` | NOT NULL, DEFAULT 1 | Borrado lógico |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Auditoría |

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
| `IsActive` | `BIT` | NOT NULL, DEFAULT 1 | Borrado lógico |
| `CreatedAt` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Auditoría |
| `ModifiedAt` | `DATETIME2` | NULL | Auditoría |

### 3.6 Tabla: `Inventario`
| Campo | Tipo SQL | Restricciones | Descripción |
| :--- | :--- | :--- | :--- |
| `Id` | `INT` | PK, IDENTITY(1,1) | Identificador único del inventario |
| `ProductoId` | `INT` | FK -> Productos(Id), NOT NULL, UNIQUE | Producto asociado |
| `CantidadStock` | `INT` | NOT NULL, DEFAULT 0 | Existencia física total |
| `CantidadReservada`| `INT` | NOT NULL, DEFAULT 0 | Stock comprometido en órdenes pendientes |
| `CantidadDisponible`| `INT` | COMPUTED AS (CantidadStock - CantidadReservada) | Existencia neta vendible |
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
| `EstadoVenta` | `NVARCHAR(20)` | NOT NULL | 'Pendiente', 'Facturada', 'Anulada' |
| `IsActive` | `BIT` | NOT NULL, DEFAULT 1 | Borrado lógico / auditoría |

### 3.8 Tabla: `DetalleVenta`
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
| `NCF` | `NVARCHAR(19)` | NULL | Número de Comprobante Fiscal (DGII) |
| `FechaEmision` | `DATETIME2` | NOT NULL, DEFAULT GETUTCDATE() | Fecha de facturación |
| `FechaVencimiento`| `DATETIME2`| NOT NULL | Límite para pago a crédito |
| `MontoTotal` | `DECIMAL(18,2)` | NOT NULL | Monto total facturado |
| `MetodoPago` | `NVARCHAR(30)` | NOT NULL | 'Efectivo', 'Tarjeta', 'Transferencia', 'Credito' |
| `EstadoFactura`| `NVARCHAR(20)` | NOT NULL | 'Emitida', 'Pagada', 'Vencida', 'Anulada' |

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

---

## 4. Índices Estratégicos para Optimización de Consultas
Para garantizar búsquedas de alto rendimiento:
1. `IX_Productos_CodigoSKU` (UNIQUE) en `Productos(CodigoSKU)`
2. `IX_Productos_Nombre_Categoria` en `Productos(Nombre, CategoriaId, IsActive)`
3. `IX_Clientes_NumeroDocumento` (UNIQUE) en `Clientes(NumeroDocumento)`
4. `IX_Clientes_Nombre_Email` en `Clientes(NombreCompleto, Email, IsActive)`
5. `IX_Usuarios_Email` (UNIQUE) en `Usuarios(Email)`
6. `IX_Ventas_NumeroVenta` (UNIQUE) en `Ventas(NumeroVenta)`
7. `IX_Facturas_NumeroFactura` (UNIQUE) en `Facturas(NumeroFactura)`
