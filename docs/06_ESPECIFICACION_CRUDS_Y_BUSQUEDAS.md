# Pasos 6, 7 y 8: Especificación de CRUDs, Búsquedas Flexibles y Menú Principal
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Paso 6: Especificación de Módulos CRUD Maestros

Para la **Parte 1**, se implementan cuatro módulos CRUD completos con las operaciones fundamentales:
* **C (Create):** Formulario con validación dual (Data Annotations en cliente/servidor) y detección de duplicados.
* **R (Read / Consultar):** Listado paginado con vista detallada individual (`Details`).
* **U (Update / Modificar):** Edición segura con concurrencia optimista y prevención de alteración de campos inmutables (ej. SKU o RNC).
* **D (Delete / Desactivar):** Borrado lógico (*soft delete* cambiando `IsActive = false`) con confirmación modal obligatoria para preservar la integridad referencial histórica.

---

### 1.1 Módulo Clientes (`ClientesController`)
* **Campos Gestionados:** Tipo Documento, Número de Documento (RNC/Cédula), Nombre Completo / Razón Social, Correo Electrónico, Teléfono, Dirección, Límite de Crédito y Estado.
* **Validaciones de Negocio:**
  * RNC o Cédula obligatoria y formato válido.
  * No duplicidad de documento en base de datos.
  * Límite de crédito no negativo (\(\ge 0\)).
  * Formato de correo electrónico válido (`EmailAddress`).
* **Operaciones:**
  * `GET /Clientes`: Listado general con buscador y badge de estado (Activo/Inactivo).
  * `GET /Clientes/Create`: Formulario de alta con validación unobtrusive.
  * `POST /Clientes/Create`: Validación en servidor e inserción con auditoría.
  * `GET /Clientes/Edit/{id}`: Carga de cliente existente.
  * `POST /Clientes/Edit/{id}`: Actualización controlada.
  * `POST /Clientes/ToggleStatus/{id}`: Desactivación o reactivación lógica segura.

---

### 1.2 Módulo Productos (`ProductosController`)
* **Campos Gestionados:** Categoría (Dropdown), Código SKU, Nombre, Descripción, Precio Unitario, Costo Unitario, Stock Mínimo, Estado.
* **Validaciones de Negocio:**
  * SKU único en todo el catálogo.
  * Precio de venta debe ser superior o igual al costo (\(\text{Precio} \ge \text{Costo}\)).
  * Stock mínimo \(\ge 0\).
  * Al crear un producto, se genera automáticamente su registro de contrapartida en la tabla `Inventarios` con stock cero.
* **Operaciones:**
  * `GET /Productos`: Catálogo interactivo con panel de filtros multi-criterio.
  * `GET /Productos/Create`: Selector de categoría dinámico y validación de precios.
  * `POST /Productos/Create`: Inserción transaccional de Producto + Inventario inicial.
  * `GET /Productos/Edit/{id}`: Modificación de ficha técnica y precios.
  * `POST /Productos/Edit/{id}`: Guardado y registro de auditoría.
  * `POST /Productos/ToggleStatus/{id}`: Desactivación lógica (no se permite si tiene ventas activas pendientes).

---

### 1.3 Módulo Categorías (`CategoriasController`)
* **Campos Gestionados:** Nombre y Descripción.
* **Validaciones de Negocio:**
  * Nombre de categoría no repetido.
  * No se permite desactivar una categoría si contiene productos activos vinculados.
* **Operaciones:**
  * `GET /Categorias`: Vista tabular con conteo de productos asociados.
  * `POST /Categorias/Create`: Modal o formulario de creación rápida.
  * `POST /Categorias/Edit`: Actualización de nombre y descripción.
  * `POST /Categorias/ToggleStatus`: Desactivación lógica validada.

---

### 1.4 Módulo Usuarios (`UsuariosController`)
* **Campos Gestionados:** Nombre Completo, Correo Electrónico (Username), Teléfono, Rol Asignado (Dropdown), Contraseña (solo creación o restablecimiento) y Estado.
* **Validaciones de Negocio:**
  * Email corporativo único.
  * Políticas de fortaleza de contraseña (mínimo 8 caracteres, números y caracteres especiales).
  * Hashing seguro de contraseña mediante derivación criptográfica antes de persistir.
  * El usuario administrador principal no puede ser desactivado para evitar bloqueo del sistema.
* **Operaciones:**
  * `GET /Usuarios`: Listado con badge de rol (Admin, Vendedor, Almacén, etc.).
  * `GET /Usuarios/Create` y `POST /Usuarios/Create`: Alta de operador.
  * `GET /Usuarios/Edit/{id}` y `POST /Usuarios/Edit/{id}`: Actualización de perfil y rol.
  * `POST /Usuarios/ToggleStatus/{id}`: Desactivación o bloqueo de acceso.

---

## 2. Paso 7: Búsquedas Flexibles y Filtrado Multi-criterio

El requerimiento estipula la capacidad de consultar registros combinando múltiples parámetros sin recargar la página de forma destructiva y manteniendo el estado de los filtros.

### 2.1 Modelo de Filtro de Productos (`ProductoFilterViewModel`)
```csharp
public class ProductoFilterViewModel
{
    public string? TerminoBusqueda { get; set; } // Busca en CodigoSKU, Nombre o Descripcion
    public int? CategoriaId { get; set; }        // Filtrado por categoria especifica
    public decimal? PrecioMinimo { get; set; }    // Rango inferior de precio
    public decimal? PrecioMaximo { get; set; }    // Rango superior de precio
    public bool? SoloConStock { get; set; }      // Filtrar existencias > 0
    public bool? EstadoActivo { get; set; }      // Activos, Inactivos o Todos
    
    // Resultados paginados
    public IEnumerable<ProductoItemDto> Resultados { get; set; } = new List<ProductoItemDto>();
    public int PaginaActual { get; set; } = 1;
    public int TotalPaginas { get; set; }
}
```

### 2.2 Lógica de Consulta Dinámica con LINQ e `IQueryable`
La consulta se construye de forma perezosa (*deferred execution*), evaluándose exclusivamente en el motor SQL Server con la cláusula `WHERE` óptima:

```csharp
public async Task<IEnumerable<Producto>> BuscarProductosAsync(ProductoFilterViewModel filtro)
{
    var query = _context.Productos
        .Include(p => p.Categoria)
        .Include(p => p.Inventario)
        .AsNoTracking()
        .AsQueryable();

    if (!string.IsNullOrWhiteSpace(filtro.TerminoBusqueda))
    {
        var busqueda = filtro.TerminoBusqueda.Trim().ToLower();
        query = query.Where(p => p.CodigoSKU.ToLower().Contains(busqueda) || 
                                 p.Nombre.ToLower().Contains(busqueda));
    }

    if (filtro.CategoriaId.HasValue && filtro.CategoriaId.Value > 0)
    {
        query = query.Where(p => p.CategoriaId == filtro.CategoriaId.Value);
    }

    if (filtro.PrecioMinimo.HasValue)
    {
        query = query.Where(p => p.PrecioUnitario >= filtro.PrecioMinimo.Value);
    }

    if (filtro.PrecioMaximo.HasValue)
    {
        query = query.Where(p => p.PrecioUnitario <= filtro.PrecioMaximo.Value);
    }

    if (filtro.EstadoActivo.HasValue)
    {
        query = query.Where(p => p.IsActive == filtro.EstadoActivo.Value);
    }

    return await query.OrderBy(p => p.Nombre).ToListAsync();
}
```

---

## 3. Paso 8: Diseño del Menú Principal Corporativo

El menú principal organiza la navegación corporativa de NovaTech Solutions en la barra lateral (*sidebar*) y barra superior (*navbar*), dando acceso estructurado a todas las secciones exigidas por el proyecto:

### 3.1 Estructura del Menú (`_Menu.cshtml` / `_Layout.cshtml`)

```text
[NovaTech Solutions - Enterprise Core]
│
├── 📊 Inicio (Dashboard ejecutivo con métricas de clientes, productos y accesos rápidos)
│
├── 👥 Clientes
│   ├── Listado y Consulta General
│   ├── Registrar Nuevo Cliente
│   └── Historial de Créditos
│
├── 📦 Productos
│   ├── Catálogo y Búsqueda Avanzada
│   ├── Alta de Producto
│   └── Categorías de Productos
│
├── 🏬 Inventario
│   ├── Control de Existencias (Stock actual vs reservado)
│   ├── Alertas de Stock Mínimo
│   └── Movimientos de Bodega (Staging Parte 2)
│
├── 🛒 Ventas
│   ├── Registro de Órdenes de Venta (Staging Parte 2)
│   └── Consulta de Transacciones
│
├── 🧾 Facturación
│   ├── Emisión de Facturas y NCF (Staging Parte 2)
│   └── Cuentas por Cobrar (Saldos pendientes)
│
├── 📈 Reportes
│   ├── Reporte de Catálogo y Precios
│   ├── Reporte de Clientes y Límites de Crédito
│   └── Reporte de Inventario Valorizado (Staging Parte 2)
│
└── ⚙️ Administración
    ├── Gestión de Usuarios
    ├── Roles y Permisos
    └── Parámetros del Sistema
```

*Nota:* Los módulos marcados con *(Staging Parte 2)* cuentan con su opción de menú activa y vista informativa de bienvenida/estadísticas para evidenciar la arquitectura completa desde la Parte 1.
