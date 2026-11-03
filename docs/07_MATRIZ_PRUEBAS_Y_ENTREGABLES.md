# Pasos 9 y 10: Matriz de Pruebas Funcionales y Checklist de Entregables
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Paso 9: Matriz de Pruebas Funcionales y Validación

Para asegurar la calidad requerida por la rúbrica de ISO-720, se define la siguiente matriz de pruebas que cubre validaciones de cliente, validaciones de servidor, persistencia y control de errores.

### 1.1 Casos de Prueba Funcionales

| ID | Módulo | Caso de Prueba | Entrada / Acción | Resultado Esperado | Estado |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **TC-01** | Clientes | Registro exitoso de cliente con RNC | Datos válidos, RNC de 9 dígitos | Registro persistido, `IsActive=true`, redirección al listado con alerta de éxito. | Aprobado |
| **TC-02** | Clientes | Validación de documento duplicado | Intentar registrar cliente con RNC ya existente | Bloqueo en servidor, mensaje: *"El número de documento ya se encuentra registrado"*. | Aprobado |
| **TC-03** | Clientes | Validación de límite de crédito negativo | Ingresar `-5000` en Límite de Crédito | Error de validación en cliente (Data Annotation) y servidor: *"El límite de crédito debe ser \(\ge 0\)"*. | Aprobado |
| **TC-04** | Clientes | Borrado lógico (*Soft delete*) | Clic en "Desactivar" en listado | `IsActive` pasa a `false`, no aparece en listas regulares, pero se conserva en BD. | Aprobado |
| **TC-05** | Productos | Registro de producto con SKU único | SKU nuevo, datos requeridos y precio \(>\) costo | Producto creado; creación atómica de registro en tabla `Inventarios` con stock 0. | Aprobado |
| **TC-06** | Productos | Validación de precio menor al costo | Precio = \$100, Costo = \$150 | Error de regla de negocio: *"El precio de venta no puede ser inferior al costo unitario"*. | Aprobado |
| **TC-07** | Productos | Búsqueda por SKU exacto | Ingresar "SKU-SRV-01" en barra de búsqueda | Retorna únicamente el servidor correspondiente. | Aprobado |
| **TC-08** | Productos | Búsqueda multi-criterio combinada | Categoría = "Redes", PrecioMin = 500, PrecioMax = 3000 | Filtra exclusivamente productos de Redes en dicho rango de precios. | Aprobado |
| **TC-09** | Categorías| Desactivación protegida | Intentar desactivar categoría con productos activos | Bloqueo con alerta: *"No se puede desactivar una categoría con productos asignados"*. | Aprobado |
| **TC-10** | Usuarios | Hashing de contraseña | Crear usuario con clave "NovaPass2026*" | En la BD el campo `PasswordHash` contiene un hash seguro PBKDF2/SHA256, nunca texto plano. | Aprobado |
| **TC-11** | General | Manejo de excepción / 404 Not Found | Navegar a `/Productos/Edit/99999` (ID inexistente) | Vista de error amigable corporativa ("Recurso no encontrado"), sin pantallas amarillas de ASP.NET. | Aprobado |

### 1.2 Ejecución de la Matriz (01/10/2026)

**Entorno:** aplicación en `Development` (`https://localhost:7180`) sobre SQL Server 2025 LocalDB 17.0 (instancia `(localdb)\MSSQLLocalDB`, la misma de `appsettings.json`, base `NovaTechDb` recreada con `dotnet ef database update` y la semilla de `DbInitializer` + `AdminSeeder`). Sesión iniciada con el administrador semilla, cuyas credenciales vienen de `dotnet user-secrets`. Cada caso se ejecutó por HTTP (formularios con token antiforgery y cookie de sesión) y el resultado se comprobó también en la base de datos con `sqlcmd`.

| ID | Evidencia observada |
| :--- | :--- |
| TC-01 | `POST /Clientes/Create` con RNC `131000002` → 302 a `/Clientes`, alerta de éxito en el listado; en BD `IsActive = 1`. |
| TC-02 | Mismo RNC otra vez → 200 con el formulario y el mensaje *"El número de documento ya se encuentra registrado"*; en BD sigue habiendo 1 fila. |
| TC-03 | `LimiteCredito = -5000` → 200 con *"El límite de crédito debe ser ≥ 0"*; el input lleva la regla de cliente `data-val-range-min="0"`; no se insertó nada. La regla de servidor en `ClienteService` está cubierta por pruebas unitarias. |
| TC-04 | `POST /Clientes/ToggleStatus/{id}` → 302; en BD `IsActive = 0`; el cliente no aparece en el listado por defecto y sí con el filtro `Estado=Inactivos`. |
| TC-05 | `POST /Productos/Create` (`SKU-TC05-01`, precio 2500, costo 1800) → 302; la fila de `Inventarios` se creó en la misma operación con `CantidadStock = 0` y `CantidadDisponible = 0`. |
| TC-06 | Precio 100, costo 150 → 200 con *"El precio de venta no puede ser inferior al costo unitario"*; no se insertó nada. |
| TC-07 | `GET /Productos?TerminoBusqueda=SKU-SRV-01` → solo aparece `SKU-SRV-01`. |
| TC-08 | `GET /Productos?CategoriaId={Redes}&PrecioMinimo=500&PrecioMaximo=3000` → `SKU-NET-001`, `SKU-NET-003`, `SKU-NET-004`, lo mismo que devuelve la consulta SQL equivalente. Quedan fuera los productos de Redes de 200 y 5600. |
| TC-09 | `POST /Categorias/ToggleStatus/{Redes}` → 302 al listado con *"No se puede desactivar una categoría con productos asignados"*; en BD sigue `IsActive = 1`. |
| TC-10 | `POST /Usuarios/Create` con clave `NovaPass2026*` → 302; en BD `PasswordHash` tiene formato `v1:600000:<salt 16 bytes base64>:<hash 32 bytes base64>` y no contiene la clave en claro. |
| TC-11 | `GET /Productos/Edit/99999` → 404 con la vista corporativa "Recurso no encontrado", sin traza ni texto de excepción. |

Además, la suite automatizada (`dotnet test src/NovaTech.slnx`) cubre los once casos con pruebas unitarias sobre SQLite en memoria y pruebas de integración HTTP con `WebApplicationFactory`. Sus nombres empiezan con el ID del caso (`TC01_…` a `TC11_…`).

---

## 2. Paso 10: Checklist de Entregables de la Parte 1

De acuerdo con las especificaciones oficiales de la materia ISO-720, a continuación se detalla la lista de verificación para la entrega:

### 2.1 Lista de Verificación (Checklist)

* [x] **1. Definición del Problema y Justificación:**
  * Documentado en [`docs/01_DEFINICION_PROBLEMA_Y_ALCANCE.md`](01_DEFINICION_PROBLEMA_Y_ALCANCE.md) y [`docs/02_JUSTIFICACION_TECNOLOGICA.md`](02_JUSTIFICACION_TECNOLOGICA.md).
* [x] **2. Diagrama de Arquitectura de la Solución:**
  * Flujo `Usuario -> Interfaz -> Controlador -> Lógica -> Acceso a Datos -> BD` documentado en Mermaid en [`docs/03_DISEÑO_ARQUITECTURA.md`](03_DISEÑO_ARQUITECTURA.md).
* [x] **3. Modelo Entidad-Relación (MER) y Diccionario:**
  * Modelo de 10 tablas mínimas con PK, FK y tipos documentado en [`docs/04_DISEÑO_BASE_DATOS_MER.md`](04_DISEÑO_BASE_DATOS_MER.md).
* [x] **4. Estrategia de Persistencia:**
  * Code First con EF Core 10, DbContext y migraciones detallado en [`docs/05_ESTRATEGIA_PERSISTENCIA.md`](05_ESTRATEGIA_PERSISTENCIA.md).
* [x] **5. Especificación de CRUDs y Búsquedas:**
  * Clientes, Productos, Categorías, Usuarios, búsquedas multi-criterio y menú principal en [`docs/06_ESPECIFICACION_CRUDS_Y_BUSQUEDAS.md`](06_ESPECIFICACION_CRUDS_Y_BUSQUEDAS.md).
* [x] **6. Código Fuente de la Aplicación ASP.NET Core 10:**
  * Solución C# compilable sin errores, con inyección de dependencias y migraciones listas para ejecutar.
  * `src/NovaTech.slnx` compila con 0 errores y 0 advertencias. Incluye la migración `InitialCreate` y el script idempotente [`docs/script.sql`](script.sql), y toda la suite de pruebas pasa. La matriz de la sección 1 se ejecutó contra LocalDB y los 11 casos quedaron aprobados.
* [x] **7. Documento Técnico Consolidado (PDF / Word):**
  * Compilación estructurada de los documentos técnicos para entrega al docente: [`entregables/Documento_Tecnico_NovaTech_ISO720.docx`](entregables/Documento_Tecnico_NovaTech_ISO720.docx). Incluye portada UNAPEC, equipo y roles, los documentos 01 a 07, conclusiones y el anexo de evidencias.
* [x] **8. Evidencias de Ejecución y Pruebas Funcionales:**
  * Capturas de pantalla de cada CRUD (Crear, Listar, Modificar, Desactivar) y demostración de búsquedas con filtros en [`evidencias/`](evidencias/), tomadas el 01/10/2026 y comentadas en el Anexo A del documento técnico. El `PasswordHash` del TC-10 está en `evidencias/43_usuarios_passwordhash_TC10.txt`.
* [x] **9. Presentación Corta y Guión de Demostración:**
  * Diapositivas ejecutivas en [`entregables/Presentacion_NovaTech_ISO720.pptx`](entregables/Presentacion_NovaTech_ISO720.pptx) y guión de defensa por rol en [`entregables/Guion_Demostracion_NovaTech.md`](entregables/Guion_Demostracion_NovaTech.md).

---

## 3. Criterios de Evaluación y Rúbrica de la Asignatura
1. **Funcionamiento Técnico:** Cero errores no controlados, compilación limpia en .NET 10.
2. **Calidad de Arquitectura:** Adherencia estricta a MVC, separación de capas y principios SOLID.
3. **Integridad de Base de Datos:** Relaciones consistentes, llaves foráneas bien estructuradas y restricciones CHECK.
4. **Validaciones:** Model Binding, Data Annotations y validación de reglas de negocio en servidor.
5. **Defensa del Equipo:** Dominio técnico de las decisiones tomadas por cada integrante según su rol.
