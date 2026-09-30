# Pasos 9 y 10: Matriz de Pruebas Funcionales y Checklist de Entregables
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Paso 9: Matriz de Pruebas Funcionales y Validación

Para asegurar la calidad requerida por la rúbrica de ISO-720, se define la siguiente matriz de pruebas que cubre validaciones de cliente, validaciones de servidor, persistencia y control de errores.

### 1.1 Casos de Prueba Funcionales

| ID | Módulo | Caso de Prueba | Entrada / Acción | Resultado Esperado | Estado |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **TC-01** | Clientes | Registro exitoso de cliente con RNC | Datos válidos, RNC de 9 dígitos | Registro persistido, `IsActive=true`, redirección al listado con alerta de éxito. | Planificado |
| **TC-02** | Clientes | Validación de documento duplicado | Intentar registrar cliente con RNC ya existente | Bloqueo en servidor, mensaje: *"El número de documento ya se encuentra registrado"*. | Planificado |
| **TC-03** | Clientes | Validación de límite de crédito negativo | Ingresar `-5000` en Límite de Crédito | Error de validación en cliente (Data Annotation) y servidor: *"El límite de crédito debe ser \(\ge 0\)"*. | Planificado |
| **TC-04** | Clientes | Borrado lógico (*Soft delete*) | Clic en "Desactivar" en listado | `IsActive` pasa a `false`, no aparece en listas regulares, pero se conserva en BD. | Planificado |
| **TC-05** | Productos | Registro de producto con SKU único | SKU nuevo, datos requeridos y precio \(>\) costo | Producto creado; creación atómica de registro en tabla `Inventario` con stock 0. | Planificado |
| **TC-06** | Productos | Validación de precio menor al costo | Precio = \$100, Costo = \$150 | Error de regla de negocio: *"El precio de venta no puede ser inferior al costo unitario"*. | Planificado |
| **TC-07** | Productos | Búsqueda por SKU exacto | Ingresar "SKU-SRV-01" en barra de búsqueda | Retorna únicamente el servidor correspondiente. | Planificado |
| **TC-08** | Productos | Búsqueda multi-criterio combinada | Categoría = "Redes", PrecioMin = 500, PrecioMax = 3000 | Filtra exclusivamente productos de Redes en dicho rango de precios. | Planificado |
| **TC-09** | Categorías| Desactivación protegida | Intentar desactivar categoría con productos activos | Bloqueo con alerta: *"No se puede desactivar una categoría con productos asignados"*. | Planificado |
| **TC-10** | Usuarios | Hashing de contraseña | Crear usuario con clave "NovaPass2026*" | En la BD el campo `PasswordHash` contiene un hash seguro PBKDF2/SHA256, nunca texto plano. | Planificado |
| **TC-11** | General | Manejo de excepción / 404 Not Found | Navegar a `/Productos/Edit/99999` (ID inexistente) | Vista de error amigable corporativa ("Recurso no encontrado"), sin pantallas amarillas de ASP.NET. | Planificado |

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
* [ ] **6. Código Fuente de la Aplicación ASP.NET Core 10:**
  * Solución C# compilable sin errores, con inyección de dependencias y migraciones listas para ejecutar.
* [ ] **7. Documento Técnico Consolidado (PDF / Word):**
  * Compilación estructurada de los documentos técnicos para entrega al docente.
* [ ] **8. Evidencias de Ejecución y Pruebas Funcionales:**
  * Capturas de pantalla de cada CRUD (Crear, Listar, Modificar, Desactivar) y demostración de búsquedas con filtros.
* [ ] **9. Presentación Corta y Guión de Demostración:**
  * Diapositivas ejecutivas y guión de defensa técnica del equipo ante el docente.

---

## 3. Criterios de Evaluación y Rúbrica de la Asignatura
1. **Funcionamiento Técnico:** Cero errores no controlados, compilación limpia en .NET 10.
2. **Calidad de Arquitectura:** Adherencia estricta a MVC, separación de capas y principios SOLID.
3. **Integridad de Base de Datos:** Relaciones consistentes, llaves foráneas bien estructuradas y restricciones CHECK.
4. **Validaciones:** Model Binding, Data Annotations y validación de reglas de negocio en servidor.
5. **Defensa del Equipo:** Dominio técnico de las decisiones tomadas por cada integrante según su rol.
