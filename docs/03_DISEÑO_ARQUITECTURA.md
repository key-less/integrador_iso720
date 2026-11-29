# Paso 3: Diseño de la Arquitectura del Sistema
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Patrón Arquitectónico y Enfoque Multicapa
El sistema **NovaTech Enterprise Core System** está diseñado bajo una **Arquitectura en N-Capas desacoplada con patrón MVC (Model-View-Controller)** y principios de **Clean Architecture**.

Esta arquitectura garantiza:
* **Separación de Responsabilidades (SoC):** Cada componente tiene un propósito único y delimitado.
* **Inversión de Dependencias (DIP):** Los controladores dependen de interfaces de servicio (`IClienteService`, `IProductoService`…), no de implementaciones concretas. Los servicios usan `ApplicationDbContext` directamente (ver 3.0).
* **Testabilidad:** Los servicios se prueban contra SQLite en memoria, que sí aplica índices únicos, llaves foráneas y CHECK. El pipeline web completo (rutas, autenticación, antiforgery, vistas) se prueba con `WebApplicationFactory`.
* **Mantenibilidad:** Si se cambia la tecnología de persistencia o el motor de base de datos, las capas superiores no se ven afectadas.

---

## 2. Diagrama del Flujo de Ejecución Corporativo

A continuación se representa el flujo integral de datos y control requerido:

$$\text{Usuario} \longrightarrow \text{Interfaz (Views)} \longrightarrow \text{Controlador} \longrightarrow \text{Lógica de Negocio (Servicios)} \longrightarrow \text{Acceso a Datos (DbContext)} \longrightarrow \text{Base de Datos}$$

```mermaid
flowchart TD
    subgraph Cliente["1. Capa de Presentación (Cliente / Navegador)"]
        User(["👤 Usuario Corporativo"])
        UI["🖥️ Vistas Razor (HTML5 / Bootstrap 5 / Tag Helpers)"]
        User <-->|Petición HTTP GET/POST / Respuesta HTML| UI
    end

    subgraph MVC["2. Capa de Controladores (ASP.NET Core Web)"]
        Ctrl["🎮 Controladores MVC\n(ClientesController, ProductosController, etc.)"]
        MB["⚙️ Model Binding & Data Annotations Validation"]
        Auth["🔐 Autenticación por cookie + [Authorize] global\n(política AdminOnly para Usuarios)"]
        UI <-->|Acción de Enrutamiento| Auth
        Auth --> Ctrl
        Ctrl --> MB
    end

    subgraph Business["3. Capa de Lógica de Negocio (Core Services)"]
        Service["💼 Servicios de Negocio\n(IProductoService, IClienteService, etc.)"]
        Rules["🛡️ Reglas y Validaciones de Negocio\n(Códigos duplicados, límites de crédito, stock)"]
        Ctrl <-->|Inyección de Dependencias| Service
        Service --- Rules
    end

    subgraph DataAccess["4. Capa de Persistencia y Acceso a Datos (Data Access Layer)"]
        Repo["🗄️ ApplicationDbContext\n(EF Core 10, sin capa de repositorio)"]
        Mapping["🗺️ Mapeo Objeto-Relacional (Fluent API / Migraciones)"]
        Service <-->|Consultas LINQ asíncronas| Repo
        Repo --- Mapping
    end

    subgraph Database["5. Capa de Base de Datos (Storage)"]
        DB[("💽 Microsoft SQL Server / LocalDB\n(Tablas relacionales en 3FN)")]
        Repo <-->|Transacciones SQL / T-SQL| DB
    end
```

---

## 3. Desglose de Capas y Responsabilidades

### 3.0 Proyectos y Dirección de Dependencias
La solución `src/NovaTech.slnx` tiene cinco proyectos. Las versiones de los paquetes NuGet se fijan en un solo lugar, `src/Directory.Packages.props` (gestión central), y todo EF Core usa la versión GA 10.0.12.

| Proyecto | Referencia a | Responsabilidad |
| :--- | :--- | :--- |
| `NovaTech.Domain` | (ninguno) | Entidades, enums y constantes de dominio. |
| `NovaTech.Infrastructure` | Domain | `ApplicationDbContext`, configuraciones Fluent API, migraciones, `DbInitializer`. |
| `NovaTech.Application` | Domain, Infrastructure | Servicios de negocio, DTOs/ViewModels, validadores, `PasswordHasher`, `AdminSeeder`. |
| `NovaTech.Web` | Application, Infrastructure | Controladores MVC, vistas Razor, autenticación, composición de dependencias en `Program.cs`. |
| `NovaTech.Tests` | todos | Pruebas unitarias (SQLite en memoria) y de integración HTTP (`WebApplicationFactory`). |

**Decisión de diseño:** `Application` depende de `Infrastructure` y sus servicios consultan `ApplicationDbContext` directamente, sin una interfaz `IApplicationDbContext` ni repositorios. En la Parte 1 se prefirió así por simplicidad, porque EF Core ya funciona como *Unit of Work* y repositorio. Invertir esa dependencia queda como mejora posible si en una fase posterior se necesita cambiar de proveedor de persistencia.

### 3.1 Capa de Dominio / Modelos (`NovaTech.Domain`)
Contiene las entidades del negocio y no depende de librerías externas ni de frameworks de presentación:
* **Entidades:** `Usuario`, `Rol`, `Cliente`, `Producto`, `Categoria`, `Inventario`, `Venta`, `DetalleVenta`, `Factura`, `CuentaPorCobrar`.
* **Clase base:** `BaseEntity`, con `Id`, `CreatedAt`, `CreatedBy`, `ModifiedAt`, `ModifiedBy` e `IsActive` para *soft delete* y auditoría.
* **Enums de dominio:** `TipoDocumento`, `EstadoVenta`, `EstadoFactura`, `EstadoCuenta` y `MetodoPago` se guardan como texto con `HasConversion<string>()`.
* **Constantes:** `RolesSistema.Administrador`, que usan la semilla, la política `AdminOnly` y la regla que protege al último administrador activo.

### 3.2 Capa de Acceso a Datos y Persistencia (`NovaTech.Infrastructure`)
Se encarga de la comunicación con el motor de base de datos relacional:
* **DbContext:** `ApplicationDbContext` hereda de `DbContext` de EF Core 10. Su `SaveChangesAsync` fija `CreatedAt`/`ModifiedAt` en UTC.
* **Configuraciones Fluent API:** una clase `IEntityTypeConfiguration<T>` por entidad (`Data/Configurations`), con relaciones 1:N y 1:1, longitudes, `decimal(18,2)`, índices únicos y compuestos, CHECK, defaults SQL, la columna calculada `CantidadDisponible`, `rowversion` y `DeleteBehavior.Restrict` en todas las FK.
* **Global Query Filters:** filtro `e => e.IsActive` solo en las tablas maestras (`Rol`, `Usuario`, `Cliente`, `Categoria`, `Producto`). Las tablas de inventario y financieras no lo tienen para no ocultar historial. Los servicios usan `IgnoreQueryFilters()` cuando necesitan ver registros inactivos: reactivar, el filtro "Inactivos/Todos" y la validación de duplicados.
* **Migraciones:** `Migrations/` con `InitialCreate`. El script idempotente generado está en `docs/script.sql`.
* **DbInitializer:** semilla idempotente de roles, categorías, productos (cada uno con su inventario) y clientes. No crea usuarios.

### 3.3 Capa de Lógica de Negocio y Servicios (`NovaTech.Application`)
Orquesta las operaciones del sistema y aplica las reglas del negocio:
* **Interfaces de servicio:** `IClienteService`, `IProductoService`, `ICategoriaService`, `IUsuarioService`, `IRolService`, `IDashboardService` e `IPasswordHasher`.
* **Implementaciones:** impiden duplicar RNC/Cédula, SKU, email y nombre de categoría (también contra registros inactivos); exigen precio ≥ costo y límite de crédito ≥ 0; crean producto e inventario en una sola operación; bloquean la desactivación de una categoría con productos activos y de un producto con ventas pendientes; protegen al último administrador activo; y hacen búsqueda multi-criterio con paginación ordenada.
* **Validación reutilizable (`Validation/`):** `DocumentoIdentidadValidator` (RNC módulo 11, Cédula Luhn), `PasswordPolicy` y `MensajesNegocio`, que contiene los textos exactos de la matriz de pruebas.
* **Concurrencia optimista:** `ConcurrenciaOptimista` compara el `RowVersion` que llega del formulario.
* **Seguridad:** `PasswordHasher`, que usa PBKDF2-HMACSHA256 con 600.000 iteraciones y formato versionado `v1:iteraciones:salt:hash`.
* **Semilla del administrador (`Seed/AdminSeeder`):** crea el usuario inicial a partir de la configuración `Seed:AdminEmail` y `Seed:AdminPassword` (user-secrets en desarrollo).
* **DTOs y ViewModels:** objetos que separan las entidades de las vistas (`ClienteCreateViewModel`, `ProductoFilterViewModel`, `ConsultaListado`, `ResultadoPaginado<T>`, etc.).

### 3.4 Capa de Presentación Web (`NovaTech.Web`)
Atiende al usuario a través de HTTP:
* **Controladores (`Controllers/`):** `Clientes`, `Productos`, `Categorias`, `Usuarios`, `Account` (login/logout), `Home` (dashboard y páginas de error) y `Staging` (redirección de los enlaces antiguos a Historial de créditos y Parámetros del sistema). Las acciones de formulario validan con `ModelState.IsValid`, llaman a los servicios y devuelven la vista o redirigen con un mensaje en `TempData`.
* **Vistas Razor (`Views/`):** archivos `.cshtml` por módulo (Index, Create, Edit, Details).
* **Layouts y parciales (`Views/Shared/`):**
  * `_Layout.cshtml`: plantilla corporativa con el menú completo de `docs/06` §3.1. La sección Administración solo aparece para el rol `Administrador`.
  * `_LayoutCuenta.cshtml`: plantilla de la pantalla de login.
  * `_BuscadorListado`, `_Paginador` y `_Notifications`: componentes reutilizables.
  * `NotFound.cshtml` y `Error.cshtml`: páginas amigables de 404 y 500 (TC-11).
  * `_ValidationScriptsPartial.cshtml`: validación *unobtrusive* en el cliente (jQuery Validate).
* **Validación en español (`Validacion/MensajesValidacionEspanol`):** traduce los mensajes del model binding y los de las reglas implícitas (campos numéricos obligatorios, longitudes) para que ningún formulario muestre textos en inglés.
* **Tag helper `EtiquetaObligatoriaTagHelper`:** agrega el asterisco a las etiquetas de los campos obligatorios.
* **Recursos estáticos:** `wwwroot/css/site.css`. Bootstrap 5, Bootstrap Icons, jQuery y jquery-validate se cargan desde CDN con versión fija y *Subresource Integrity* (`integrity` + `crossorigin`).

### 3.5 Seguridad: Autenticación y Autorización (Parte 1)
* **Autenticación por cookie** (`CookieAuthenticationDefaults`), sin ASP.NET Core Identity (la Parte 2 confirmó esta decisión; ver `docs/08` §1.1). `AccountController.Login` valida contra la tabla `Usuarios` con `PasswordHasher`. Solo entran usuarios activos con rol activo, y todos los fallos muestran el mismo mensaje: *"Email o contraseña incorrectos."*.
* **Cookie `NovaTech.Auth`:** `HttpOnly`, `Secure` (`SecurePolicy.Always`), `SameSite=Strict`, 30 minutos con expiración deslizante. `ValidacionSesionCookieEvents` vuelve a validar el usuario en cada petición, así que desactivarlo o cambiarle el rol cierra su sesión de inmediato.
* **Autorización:** `FallbackPolicy` exige usuario autenticado en toda la aplicación. `[AllowAnonymous]` solo está en Login, AccessDenied y las páginas de error. La política `AdminOnly` (rol `Administrador`) protege `UsuariosController` y los módulos de Administración.
* **Protección CSRF:** `AutoValidateAntiforgeryTokenAttribute` global, más `[ValidateAntiForgeryToken]` en cada POST.
* **Open redirect:** `ReturnUrl` solo se usa si `Url.IsLocalUrl` lo acepta.
* **Bitácora de seguridad:** `ILogger` registra los inicios de sesión exitosos y fallidos (con IP), los cierres de sesión, los accesos denegados y las sesiones revocadas.
* **Limitaciones conocidas (Parte 1):** no había bloqueo por intentos fallidos, limitación de tasa ni cambio de contraseña. La Parte 2 agregó el bloqueo de cuenta, el cambio y el restablecimiento de contraseña; la limitación de tasa por IP y la recuperación por correo siguen pendientes.

---

## 4. Aplicación de Principios de Calidad de Software

### 4.1 Principios SOLID
* **S (Single Responsibility):** Los controladores solo manejan HTTP y navegación; los servicios solo ejecutan reglas de negocio; el DbContext solo gestiona la persistencia.
* **O (Open/Closed):** Nuevos criterios de búsqueda o módulos se incorporan mediante extensiones sin modificar la lógica base probada.
* **L (Liskov Substitution):** Los servicios implementan contratos (interfaces) que se pueden sustituir; las pruebas usan las mismas implementaciones contra otro proveedor de datos (SQLite en memoria).
* **I (Interface Segregation):** Una interfaz por agregado (`IClienteService`, `IProductoService`, `ICategoriaService`, `IUsuarioService`, `IRolService`, `IDashboardService`, `IPasswordHasher`) en lugar de una interfaz monolítica.
* **D (Dependency Inversion):** Todos los controladores reciben sus dependencias vía constructor mediante el contenedor de inversión de control nativo de .NET 10.

### 4.2 Principios DRY, KISS y YAGNI
* **DRY (Don't Repeat Yourself):** Parciales reutilizables (`_BuscadorListado`, `_Paginador`, `_Notifications`), validadores compartidos (`DocumentoIdentidadValidator`, `PasswordPolicy`) y un solo helper de paginación (`Paginacion.PaginarAsync`).
* **KISS (Keep It Simple, Stupid):** Estructura de controladores estándar de ASP.NET Core sin abstracciones innecesarias que dificulten la depuración.
* **YAGNI (You Aren't Gonna Need It):** Para la Parte 1, implementación de lo requerido estrictamente por la rúbrica (CRUDs de Clientes, Productos, Categorías, Usuarios y búsquedas), dejando los stubs limpios para las Partes 2 y 3.
