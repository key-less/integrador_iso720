# Paso 3: Diseño de la Arquitectura del Sistema
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Patrón Arquitectónico y Enfoque Multicapa
El sistema **NovaTech Enterprise Core System** está diseñado bajo una **Arquitectura en N-Capas desacoplada con patrón MVC (Model-View-Controller)** y principios de **Clean Architecture**.

Esta arquitectura garantiza:
* **Separación de Responsabilidades (SoC):** Cada componente tiene un propósito único y delimitado.
* **Inversión de Dependencias (DIP):** Los módulos de alto nivel dependen de abstracciones (interfaces), no de implementaciones concretas.
* **Testabilidad:** Los controladores y servicios de negocio pueden probarse de manera aislada mediante mocks sin necesidad de una base de datos real.
* **Mantenibilidad:** Si se cambia la tecnología de persistencia o el motor de base de datos, las capas superiores no se ven afectadas.

---

## 2. Diagrama del Flujo de Ejecución Corporativo

A continuación se representa el flujo integral de datos y control requerido:

$$\text{Usuario} \longrightarrow \text{Interfaz (Views)} \longrightarrow \text{Controlador} \longrightarrow \text{Lógica de Negocio (Servicios)} \longrightarrow \text{Acceso a Datos (Repository / DbContext)} \longrightarrow \text{Base de Datos}$$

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
        UI <-->|Acción de Enrutamiento| Ctrl
        Ctrl --> MB
    end

    subgraph Business["3. Capa de Lógica de Negocio (Core Services)"]
        Service["💼 Servicios de Negocio\n(IProductoService, IClienteService, etc.)"]
        Rules["🛡️ Reglas y Validaciones de Negocio\n(Códigos duplicados, límites de crédito, stock)"]
        Ctrl <-->|Inyección de Dependencias| Service
        Service --- Rules
    end

    subgraph DataAccess["4. Capa de Persistencia y Acceso a Datos (Data Access Layer)"]
        Repo["🗄️ Repositorios / DbContext\n(ApplicationDbContext / EF Core 10)"]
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

### 3.1 Capa de Dominio / Modelos (`NovaTech.Domain`)
Contiene las entidades del núcleo de negocio y no tiene dependencias de librerías externas o frameworks de presentación:
* **Entidades:** `Usuario`, `Rol`, `Cliente`, `Producto`, `Categoria`, `Inventario`, `Venta`, `DetalleVenta`, `Factura`, `CuentaPorCobrar`.
* **Clases Base:** `BaseEntity` (incluye `Id`, `CreatedAt`, `CreatedBy`, `ModifiedAt`, `ModifiedBy`, `IsActive` para *soft delete* y auditoría).
* **Enums de Dominio:** `TipoCliente`, `EstadoVenta`, `EstadoFactura`, `MetodoPago`, `TipoMovimientoInventario`.

### 3.2 Capa de Acceso a Datos y Persistencia (`NovaTech.Infrastructure.Data`)
Responsable de la comunicación con el motor de base de datos relacional:
* **DbContext:** `ApplicationDbContext` hereda de `DbContext` de EF Core 10.
* **Configuraciones Fluent API:** Clases que implementan `IEntityTypeConfiguration<T>` para configurar relaciones (1:N, N:N), llaves primarias/foráneas, índices únicos y restricciones de integridad.
* **Global Query Filters:** Filtro global `e => e.IsActive` en todas las entidades auditables para borrado lógico transparente.
* **Migraciones:** Directorio `Migrations/` con la historia versionada de cambios de la base de datos.
* **DbInitializer / Seeding:** Clase encargada de poblar roles base, usuarios administradores y categorías iniciales.

### 3.3 Capa de Lógica de Negocio y Servicios (`NovaTech.Application`)
Orquesta las operaciones del sistema e implementa las reglas corporativas:
* **Interfaces de Servicio:** `IClienteService`, `IProductoService`, `ICategoriaService`, `IUsuarioService`.
* **Implementaciones Concretas:** Lógica para impedir duplicación de RNC/Cédula en clientes, validación de stock mínimo en productos, cálculo de precios e impuestos.
* **DTOs y ViewModels:** Objetos de transferencia especializados para desacoplar las entidades de la base de datos de las vistas (`ClienteCreateViewModel`, `ProductoFilterViewModel`, etc.).

### 3.4 Capa de Presentación Web (`NovaTech.Web`)
Responsable de interactuar con el usuario a través del protocolo HTTP:
* **Controladores (`Controllers/`):** Reciben peticiones, ejecutan validación del modelo (`ModelState.IsValid`), invocan los servicios correspondientes y retornan la vista apropiada (`View`, `RedirectToAction`).
* **Vistas Razor (`Views/`):** Archivos `.cshtml` organizados por módulos (`Views/Clientes/Index.cshtml`, `Views/Productos/Create.cshtml`, etc.).
* **Layouts y Parciales (`Views/Shared/`):**
  * `_Layout.cshtml`: Plantilla maestra corporativa con navbar, sidebar y footer.
  * `_Menu.cshtml`: Menú principal del sistema que enlaza todos los módulos requeridos.
  * `_ValidationScriptsPartial.cshtml`: Scripts para validación unobtrusive en el cliente (jQuery Validate).
* **Recursos Estáticos (`wwwroot/`):** Hojas de estilo CSS personalizadas, scripts JavaScript y librerías de terceros (Bootstrap 5, DataTables o Bootstrap Icons).

---

## 4. Aplicación de Principios de Calidad de Software

### 4.1 Principios SOLID
* **S (Single Responsibility):** Los controladores solo manejan HTTP y navegación; los servicios solo ejecutan reglas de negocio; el DbContext solo gestiona la persistencia.
* **O (Open/Closed):** Nuevos criterios de búsqueda o módulos se incorporan mediante extensiones sin modificar la lógica base probada.
* **L (Liskov Substitution):** Los repositorios y servicios implementan contratos mediante interfaces intercambiables.
* **I (Interface Segregation):** Interfaces específicas y concisas (`IProductoSearchService`, `IProductoCrudService`) en lugar de interfaces monolíticas.
* **D (Dependency Inversion):** Todos los controladores reciben sus dependencias vía constructor mediante el contenedor de inversión de control nativo de .NET 10.

### 4.2 Principios DRY, KISS y YAGNI
* **DRY (Don't Repeat Yourself):** Reutilización de vistas parciales (ej. formularios de edición/creación compartidos), validadores genéricos y componentes de paginación.
* **KISS (Keep It Simple, Stupid):** Estructura de controladores estándar de ASP.NET Core sin abstracciones innecesarias que dificulten la depuración.
* **YAGNI (You Aren't Gonna Need It):** Para la Parte 1, implementación de lo requerido estrictamente por la rúbrica (CRUDs de Clientes, Productos, Categorías, Usuarios y búsquedas), dejando los stubs limpios para las Partes 2 y 3.
