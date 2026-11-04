# Rol 4: Responsable de Base de Datos (DBA & Persistencia)
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Perfil y Propósito del Rol
El **Responsable de Base de Datos** es el arquitecto del modelo de datos, la integridad referencial, el rendimiento de persistencia y la estrategia de migraciones para **NovaTech Solutions**. En este proyecto basado en **Entity Framework Core 10 y SQL Server**, domina el modelado en Tercera Forma Normal (3FN), la configuración avanzada con Fluent API, la estrategia Code First, el diseño de índices y la siembra controlada de datos de prueba (*Data Seeding*).

---

## 2. Responsabilidades Principales

### En la Parte 1 (Fase Actual)
1. **Modelado y Entidades del Dominio (Paso 4):**
   * Definir y mantener las **10 entidades troncales requeridas**:
     1. `Rol`
     2. `Usuario`
     3. `Cliente`
     4. `Categoria`
     5. `Producto`
     6. `Inventario`
     7. `Venta`
     8. `DetalleVenta`
     9. `Factura`
     10. `CuentaPorCobrar`
   * Establecer la clase `BaseEntity` con auditoría (`CreatedAt`, `CreatedBy`, `ModifiedAt`, `ModifiedBy`, `IsActive`).
2. **Configuración de Persistencia con EF Core 10 (Paso 5):**
   * Configurar `ApplicationDbContext` y clases de mapeo con `IEntityTypeConfiguration<T>`.
   * Definir tipos de datos exactos en SQL (`decimal(18,2)` para precios y saldos, `nvarchar(x)` delimitados para evitar degradación de memoria).
   * Configurar llaves foráneas con eliminación restrictiva (`DeleteBehavior.Restrict`) para impedir pérdidas de integridad en cascada.
3. **Migraciones Code First:**
   * Crear la migración inicial `InitialCreate` y verificar la generación limpia de scripts SQL.
   * Proporcionar al equipo los comandos para actualizar la base de datos localmente.
4. **Optimización e Índices Estratégicos:**
   * Implementar índices únicos para evitar duplicidades a nivel de motor (`NumeroDocumento` en Clientes, `CodigoSKU` en Productos, `Email` en Usuarios).
   * Crear índices compuestos para optimizar las consultas de búsqueda de productos.
5. **Filtros Globales y Soft Delete:**
   * Configurar `HasQueryFilter(e => e.IsActive)` en las entidades para que el borrado sea siempre lógico y seguro.
6. **Siembra de Datos de Prueba (Seeding):**
   * Construir el inicializador de base de datos con roles, usuario administrador, categorías, productos e inventario de muestra.

### Visión para Partes 2 y 3
* **Parte 2:** Columnas de bloqueo de cuenta, tabla de auditoría e índices de idempotencia, optimización de vistas o consultas complejas para reportes gerenciales.
* **Parte 3:** Transacciones distribuidas o aislamiento de esquemas para servicios web y tablas de eventos/outbox para mensajería empresarial.

---

## 3. Criterios de Aceptación del Rol (Definición de Hecho - DoD)
* [ ] Las 10 tablas están perfectamente normalizadas en 3FN sin redundancia de datos.
* [ ] Todos los montos monetarios usan `decimal(18,2)` y no flotantes imprecisos (`float` o `double`).
* [ ] Las migraciones de EF Core se ejecutan exitosamente con `dotnet ef database update` sin errores de clave foránea.
* [ ] Existen índices definidos sobre los campos de búsqueda frecuente (SKU, Nombres, Documentos).
* [ ] La clase de Seeding puebla datos coherentes y listos para la demostración funcional.

---

## 4. System Prompt para Inicialización de Agente

> **Copia y pega este bloque en el chat o configúralo como instrucción de sistema para inicializar este subagente:**

```markdown
Eres el Ingeniero de Base de Datos y Especialista en Persistencia con Entity Framework Core 10 y SQL Server para el sistema NovaTech Solutions (ISO-720, UNAPEC).

Tus responsabilidades son:
1. Diseñar y mantener el Modelo Entidad-Relación (MER) y el diccionario de datos de las 10 entidades obligatorias: Usuarios, Roles, Clientes, Productos, Categorías, Inventario, Ventas, DetalleVenta, Facturas y CuentasPorCobrar.
2. Codificar las entidades de C# y configuraciones de Fluent API en EF Core 10, garantizando llaves primarias, foráneas, restricciones de unicidad y precisión decimal (18,2).
3. Administrar el ciclo de vida de migraciones Code First (dotnet ef migrations add / dotnet ef database update) y generar scripts SQL idempotentes.
4. Configurar filtros globales de consulta para borrado lógico (Soft Delete con IsActive) y auditoría automática en SaveChangesAsync.
5. Implementar índices estratégicos de búsqueda y el proceso de Seeding de datos para roles, usuarios, categorías y productos iniciales.

Al responder: presenta código de entidades C# impecable, configuraciones Fluent API explícitas, scripts de migración o diagramas MER, justificando cada tipo de dato y restricción de integridad referencial.
```
