# Paso 5: Estrategia de Persistencia y Migraciones
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Selección de la Estrategia de Persistencia
Para el sistema **NovaTech Enterprise Core System**, se ha seleccionado de manera unánime la estrategia **Code First con Entity Framework Core 10**.

---

## 2. Comparación de Estrategias de Persistencia

| Característica | Code First (Seleccionada) | Database First | Model First (Deprecada) |
| :--- | :--- | :--- | :--- |
| **Punto de partida** | Clases de C# (Modelos y Entidades de Dominio). | Base de datos previamente creada con DDL / scripts SQL. | Diseñador visual gráfico (.edmx en .NET Framework). |
| **Control de versiones** | Las migraciones son código C# que vive y evoluciona en el repositorio Git. | Requiere mantener scripts SQL separados o herramientas externas como Flyway/Dacpac. | No soportado en EF Core moderno. |
| **Flexibilidad ante cambios** | Refactorizar una propiedad en C# actualiza automáticamente el esquema mediante `Add-Migration`. | Cualquier cambio requiere alterar tablas manualmente en SQL y re-generar el contexto (*scaffolding*). | N/A |
| **Idoneidad para proyectos nuevos** | **Óptima (Greenfield):** Permite diseñar desde las reglas de negocio y OOP sin ataduras previas. | Recomendada para sistemas legados (*Brownfield*) con bases de datos heredadas. | Obsoleta. |
| **Alineación con Clean Architecture** | El dominio se mantiene puro, independiente del motor físico de almacenamiento. | El modelo depende directamente de los tipos y nombres de columnas de la BD física. | N/A |

---

## 3. Justificación Técnica para NovaTech Solutions

1. **Desarrollo Greenfield (Desde Cero):** NovaTech Solutions opera actualmente con hojas de cálculo y procesos manuales; no existe una base de datos corporativa previa que deba preservarse. Code First permite diseñar un modelo conceptual limpio y normalizado.
2. **Evolución Acumulativa del Proyecto (Partes 1, 2 y 3):**
   * En la **Parte 1** se generan las entidades maestras iniciales.
   * En la **Parte 2** se ampliaron propiedades para bloqueo de cuenta, idempotencia y auditoría sin romper la base existente gracias a las migraciones acumulativas.
   * En la **Parte 3** se añadirán colas de mensajería y tablas para idempotencia de eventos.
3. **Reproducibilidad y Trabajo Colaborativo en Equipo:** Cada desarrollador del equipo (Front-End, Back-End, DBA, QA) puede levantar el esquema completo y exacto de la base de datos en su máquina local ejecutando un único comando:
   ```bash
   dotnet ef database update -p src/NovaTech.Infrastructure -s src/NovaTech.Web
   ```
4. **Validaciones en Tiempo de Compilación:** Errores tipográficos en nombres de tablas o columnas son detectados por el compilador de C# 13, reduciendo errores en tiempo de ejecución.

---

## 4. Arquitectura de Persistencia con EF Core 10

### 4.1 Entidad Base Auditable (`BaseEntity`)
Todas las entidades del dominio heredan de `BaseEntity` para garantizar auditoría automática y soporte de borrado lógico:

```csharp
public abstract class BaseEntity
{
    public int Id { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedBy { get; set; }
    public DateTime? ModifiedAt { get; set; }
    public string? ModifiedBy { get; set; }
}
```

### 4.2 Borrado Lógico Transparente (Global Query Filters)
En `ApplicationDbContext.cs`, se aplica un filtro global para que las consultas cotidianas ignoren automáticamente registros eliminados (`IsActive == false`), sin necesidad de añadir `.Where(x => x.IsActive)` manualmente en cada consulta LINQ:

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);

    modelBuilder.Entity<Rol>().HasQueryFilter(x => x.IsActive);
    modelBuilder.Entity<Usuario>().HasQueryFilter(x => x.IsActive);
    modelBuilder.Entity<Cliente>().HasQueryFilter(x => x.IsActive);
    modelBuilder.Entity<Categoria>().HasQueryFilter(x => x.IsActive);
    modelBuilder.Entity<Producto>().HasQueryFilter(x => x.IsActive);

    modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

    foreach (var entidad in modelBuilder.Model.GetEntityTypes().Where(e => typeof(BaseEntity).IsAssignableFrom(e.ClrType)))
    {
        var builder = modelBuilder.Entity(entidad.ClrType);
        builder.Property(nameof(BaseEntity.CreatedAt)).HasDefaultValueSql("GETUTCDATE()");
        builder.Property(nameof(BaseEntity.IsActive)).HasDefaultValue(true).HasSentinel(true);
    }
}
```

El filtro se aplica **solo a las cinco tablas maestras**. `Inventarios`, `Ventas`, `DetalleVentas`, `Facturas` y `CuentasPorCobrar` también tienen `IsActive`, pero sin filtro, para que el historial financiero nunca quede oculto. Cuando un servicio necesita ver registros inactivos (reactivar, el filtro "Inactivos/Todos" o la validación de duplicados contra índices únicos) usa `IgnoreQueryFilters()` de forma explícita.

### 4.3 Auditoría Automática en `SaveChangesAsync`
Sobrescribir `SaveChangesAsync` en el DbContext permite actualizar de forma centralizada las estampas de tiempo (`CreatedAt`, `ModifiedAt`):

```csharp
public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
{
    var entries = ChangeTracker.Entries<BaseEntity>();
    foreach (var entry in entries)
    {
        if (entry.State == EntityState.Added)
        {
            entry.Entity.CreatedAt = DateTime.UtcNow;
            entry.Entity.IsActive = true;
        }
        else if (entry.State == EntityState.Modified)
        {
            entry.Entity.ModifiedAt = DateTime.UtcNow;
        }
    }
    return base.SaveChangesAsync(cancellationToken);
}
```

---

## 5. Ciclo de Vida de Migraciones y Comandos Clave

Todos los comandos se ejecutan desde la raíz del repositorio. Las migraciones viven en `NovaTech.Infrastructure` (`-p`) y la configuración (cadena de conexión, user-secrets) se lee del proyecto de arranque `NovaTech.Web` (`-s`). Requisito: `dotnet tool install --global dotnet-ef` en una versión 10.x.

| Comando CLI | Propósito en el Proyecto |
| :--- | :--- |
| `dotnet ef migrations add <Nombre> -p src/NovaTech.Infrastructure -s src/NovaTech.Web` | Genera una migración nueva. La inicial es `InitialCreate`, con las 10 entidades, relaciones, CHECK, defaults e índices. |
| `dotnet ef migrations list -p src/NovaTech.Infrastructure -s src/NovaTech.Web` | Lista las migraciones y cuáles están aplicadas en la base configurada. |
| `dotnet ef migrations has-pending-model-changes -p src/NovaTech.Infrastructure -s src/NovaTech.Web` | Verifica que el modelo de C# no tenga cambios sin migración (útil en CI). |
| `dotnet ef database update -p src/NovaTech.Infrastructure -s src/NovaTech.Web` | Aplica las migraciones pendientes a SQL Server / LocalDB. |
| `dotnet ef database drop -f -p src/NovaTech.Infrastructure -s src/NovaTech.Web` | Elimina la base de desarrollo, para recrearla limpia con la semilla. |
| `dotnet ef migrations remove -p src/NovaTech.Infrastructure -s src/NovaTech.Web` | Revierte la última migración generada que todavía no se haya aplicado. |
| `dotnet ef migrations script -i -o docs/script.sql -p src/NovaTech.Infrastructure -s src/NovaTech.Web` | Genera el script SQL idempotente (`docs/script.sql`) para producción o para la entrega al docente. |

En `Development`, la aplicación también aplica las migraciones al arrancar (`MigrateAsync` en `Program.cs`), así que basta con `dotnet run --project src/NovaTech.Web`.

### 5.1 Cadena de Conexión
`appsettings.json` solo contiene una cadena de **autenticación integrada** a LocalDB, sin credenciales:

```text
Server=(localdb)\mssqllocaldb;Database=NovaTechDb;Trusted_Connection=True
```

No se activa `MultipleActiveResultSets`: la aplicación no abre dos lectores a la vez sobre la misma conexión, y con MARS activo EF Core desactiva los *savepoints* de las transacciones (advertencia `30004`), que la Parte 2 usa en el registro de ventas y cobros.

Una cadena con usuario y contraseña (SQL Server o Docker) **nunca se guarda en el repositorio**. En desarrollo va en user-secrets y en otros entornos en una variable de entorno:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<cadena>" --project src/NovaTech.Web
# o bien, para una sola sesión de consola:
export ConnectionStrings__DefaultConnection="<cadena>"
```

La misma variable de entorno sirve para apuntar a otra instancia de LocalDB sin modificar `appsettings.json`. Por ejemplo: `ConnectionStrings__DefaultConnection=Server=(localdb)\OtraInstancia;Database=NovaTechDb;Trusted_Connection=True;TrustServerCertificate=True`.

---

## 6. Estrategia de Datos Semilla (Data Seeding)
En el entorno `Development`, `Program.cs` aplica las migraciones (`MigrateAsync`) y luego ejecuta la semilla. `DbInitializer` (Infrastructure) es idempotente: cada bloque solo se inserta si la tabla está vacía, contando también los registros inactivos. Inyecta:
1. **Roles del Sistema:** `Administrador`, `Vendedor`, `Almacen`, `Facturacion`.
2. **Usuario Maestro Inicial:** lo crea `AdminSeeder` (Application) con el `PasswordHasher` (PBKDF2-HMACSHA256, 600.000 iteraciones, formato `v1:iteraciones:salt:hash`). El email y la contraseña **no están en el código**: se leen de la configuración `Seed:AdminEmail` y `Seed:AdminPassword`, que en desarrollo se guardan con `dotnet user-secrets` en `NovaTech.Web`. Si no están configurados, el administrador no se crea y se registra una advertencia; si la contraseña no cumple la política, el arranque falla.
3. **Categorías Base:** `Equipos de Cómputo`, `Redes y Telecomunicaciones`, `Accesorios y Periféricos`, `Servidores y Almacenamiento`, `Celulares y Tablets`, `Audio y Video`.
4. **Productos de Demostración:** 27 productos de una tienda de electrónicos con SKU, descripción, costo y precio en RD$ (antes de ITBIS), stock mínimo y existencia inicial. Incluye el servidor `SKU-SRV-01` (TC-07) y, en Redes, tres productos dentro del rango 500-3000 (`SKU-NET-001`, `-003`, `-004`) y tres fuera (TC-08). Categorías y productos se siembran por nombre y por SKU: se agrega lo que falte y nunca se modifica lo existente, así que una base creada antes de la v2.5 conserva sus 11 productos y precios originales y recibe los 16 SKU nuevos.
5. **Clientes de Prueba:** 4 clientes con RNC (dígito verificador módulo 11) y Cédulas (Luhn) válidos: `130000001`, `130000018`, `00100000009`, `00100000017`.

---

## 7. Credenciales de Desarrollo
Para que el proyecto arranque en cualquier máquina sin preparación, `appsettings.Development.json` trae una credencial compartida del equipo, válida solo para la base LocalDB de cada integrante. Ese archivo no se carga fuera de `Development`, y los sembradores tampoco corren fuera de ese entorno.

`NovaTech.Web` también tiene un `UserSecretsId`. Los user-secrets se guardan fuera del repositorio, en el perfil del usuario, y tienen prioridad sobre ese archivo, por lo que permiten usar otra contraseña en una máquina:

```bash
dotnet user-secrets set "Seed:AdminEmail" "admin@novatech.com" --project src/NovaTech.Web
dotnet user-secrets set "Seed:AdminPassword" "<contraseña que cumpla la política>" --project src/NovaTech.Web
dotnet user-secrets list --project src/NovaTech.Web
```

* La contraseña debe cumplir `PasswordPolicy`: mínimo 8 caracteres, con mayúscula, minúscula, dígito y carácter especial. Si no la cumple, el arranque se detiene con un error, y ese error nunca incluye la contraseña.
* En entornos que no son de desarrollo se usan las variables de entorno `Seed__AdminEmail` y `Seed__AdminPassword`, o el gestor de secretos de la plataforma.
* `.gitignore` excluye `secrets.json`, `.env*`, `appsettings.*.local.json` y los certificados y llaves.
