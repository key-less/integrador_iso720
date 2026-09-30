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
   * En la **Parte 2** se ampliarán propiedades para autenticación (Identity) y reportería sin romper la base existente gracias a las migraciones acumulativas.
   * En la **Parte 3** se añadirán colas de mensajería y tablas para idempotencia de eventos.
3. **Reproducibilidad y Trabajo Colaborativo en Equipo:** Cada desarrollador del equipo (Front-End, Back-End, DBA, QA) puede levantar el esquema completo y exacto de la base de datos en su máquina local ejecutando un único comando:
   ```bash
   dotnet ef database update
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

    // Filtro global para Soft Delete en todas las entidades auditables
    modelBuilder.Entity<Cliente>().HasQueryFilter(c => c.IsActive);
    modelBuilder.Entity<Producto>().HasQueryFilter(p => p.IsActive);
    modelBuilder.Entity<Categoria>().HasQueryFilter(cat => cat.IsActive);
    modelBuilder.Entity<Usuario>().HasQueryFilter(u => u.IsActive);
    
    // Configuraciones Fluent API desacopladas
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
}
```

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

| Comando CLI | Propósito en el Proyecto |
| :--- | :--- |
| `dotnet ef migrations add InitialCreate` | Genera la migración inicial con las 10 entidades troncales y relaciones. |
| `dotnet ef database update` | Aplica las migraciones pendientes al motor de SQL Server. |
| `dotnet ef migrations remove` | Revierte la última migración generada que aún no haya sido aplicada. |
| `dotnet ef migrations script -i -o script.sql` | Genera un script SQL idempotente para despliegues en servidores de producción o entrega docente. |

---

## 6. Estrategia de Datos Semilla (Data Seeding)
Para permitir pruebas inmediatas tras clonar el repositorio, la clase `DbInitializer` inyecta automáticamente:
1. **Roles del Sistema:** `Administrador`, `Vendedor`, `Almacen`, `Facturacion`.
2. **Usuario Maestro Inicial:** `admin@novatech.com` (Contraseña segura preconfigurada).
3. **Categorías Base:** `Equipos de Cómputo`, `Redes y Telecomunicaciones`, `Accesorios y Periféricos`, `Servidores y Almacenamiento`.
4. **Productos de Demostración:** 8 productos tecnológicos con SKU, precios y stock mínimo definidos.
5. **Clientes de Prueba:** 4 clientes con RNC y Cédulas válidas para pruebas de validación.
