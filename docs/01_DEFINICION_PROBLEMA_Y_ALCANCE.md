# Paso 1: Definición del Problema, Objetivos y Alcance
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Información General del Proyecto
* **Nombre de la Empresa:** NovaTech Solutions S.R.L.
* **Nombre del Sistema:** NovaTech Enterprise Core System (NECS)
* **Asignatura:** Desarrollo de Software con Tecnologías Propietarias y Open Source II (ISO-720)
* **Institución:** Universidad APEC (UNAPEC)
* **Tipo de Proyecto:** Aplicación Corporativa Distribuida Empresarial

---

## 2. Situación Actual y Problemática
NovaTech Solutions es una empresa proveedora de equipos tecnológicos, insumos de telecomunicaciones y servicios corporativos. En la actualidad, su gestión operativa presenta severas deficiencias estructurales:

1. **Dispersión de la Información:** La administración de clientes, catálogo de productos e inventarios se realiza mediante hojas de cálculo de Microsoft Excel compartidas por correo y discos locales, provocando duplicidad de datos, versiones desactualizadas y pérdida de trazabilidad.
2. **Inconsistencias en Stock e Inventario:** Las ventas se efectúan sin validación en tiempo real del inventario disponible en bodega, resultando en ventas en descubierto (quiebres de stock), retrasos en despachos y descontento del cliente.
3. **Carencia de Flujo Transaccional:** La facturación y las cuentas por cobrar se gestionan de forma semi-manual, dificultando el control de saldos vencidos, límites de crédito por cliente y arqueos de caja.
4. **Vulnerabilidad y Falta de Auditoría:** No existe un control de acceso basado en roles (RBAC). Cualquier usuario con acceso a los archivos puede alterar precios, estados de clientes o registros contables sin dejar registro de auditoría (`CreatedAt`, `ModifiedAt`, usuario responsable).

---

## 3. Objetivos del Proyecto

### 3.1 Objetivo General
Diseñar, desarrollar, asegurar e integrar una aplicación corporativa distribuida moderna, robusta y escalable para NovaTech Solutions, utilizando tecnologías de última generación (.NET 10 LTS / C# 13 y Entity Framework Core 10), aplicando el patrón arquitectónico MVC, persistencia relacional íntegra, búsquedas flexibles y controles de seguridad para optimizar los procesos de clientes, productos, inventario, ventas, facturación y cuentas por cobrar.

### 3.2 Objetivos Específicos
1. **Modelar una arquitectura por capas desacoplada** basada en el patrón MVC que garantice alta cohesión, bajo acoplamiento y facilidad de mantenimiento.
2. **Diseñar e implementar una base de datos relacional robusta en 3FN (Tercera Forma Normal)** que contemple como mínimo las 10 entidades troncales requeridas por el proyecto.
3. **Adoptar una estrategia de persistencia Code First con Entity Framework Core 10**, asegurando la trazabilidad de cambios en el esquema mediante migraciones controladas.
4. **Implementar módulos CRUD completos y seguros** para las entidades maestras iniciales (Clientes, Productos, Categorías y Usuarios), aplicando borrado lógico (*soft delete*) y validaciones en dos niveles (cliente y servidor).
5. **Dotar al sistema de capacidades de búsqueda y filtrado multi-criterio dinámico** para agilizar la toma de decisiones y localización de registros corporativos.
6. **Construir una interfaz de usuario corporativa, limpia y adaptable** con un menú principal intuitivo que organice el flujo de trabajo funcional de NovaTech Solutions.

---

## 4. Usuarios y Perfiles del Sistema

| Rol | Descripción | Permisos Clave (Parte 1 y proyección) |
| :--- | :--- | :--- |
| **Administrador del Sistema** | Responsable de la configuración global, catálogo maestro, gestión de cuentas y control de accesos. | Acceso total a Usuarios, Roles, Clientes, Categorías, Productos y visualización del sistema. |
| **Gerente de Ventas / Comercial** | Supervisa la relación con clientes, políticas de precios y catálogos. | Consulta y modificación de Clientes, consulta de Productos, Inventario y Ventas. |
| **Encargado de Almacén / Inventario** | Responsable del abastecimiento físico, control de existencias y altas de productos. | Gestión de Productos, Categorías y control de Inventario (Entradas/Salidas/Stock). |
| **Oficial de Facturación y Crédito** | Gestiona los comprobantes fiscales, cobranzas y estado de cuenta de clientes. | Consulta de Clientes, emisión de Facturas y seguimiento de Cuentas por Cobrar. |
| **Vendedor / Ejecutivo de Cuentas** | Realiza cotizaciones, búsquedas de productos y registros de clientes. | Búsqueda de Productos, registro de Clientes y emisión de Ventas. |

> **Implementación en la Parte 1:** la semilla crea 4 roles: `Administrador`, `Vendedor`, `Almacen` y `Facturacion`. El perfil "Gerente de Ventas / Comercial" no tiene rol propio en esta fase y se agregará con ASP.NET Core Identity en la Parte 2. Por ahora la autorización distingue dos casos: cualquier usuario autenticado puede usar Clientes, Productos y Categorías, y solo `Administrador` puede usar Usuarios y Administración.

---

## 5. Alcance del Proyecto

### 5.1 Alcance de la Parte 1 (Fase Actual)
* Arquitectura técnica y diseño estructurado de la solución en capas (Dominio, Acceso a Datos, Servicios de Negocio, Presentación MVC).
* Modelo conceptual, lógico y físico de la base de datos con las 10 tablas requeridas:
  1. `Usuarios`
  2. `Roles`
  3. `Clientes`
  4. `Productos`
  5. `Categorias`
  6. `Inventarios`
  7. `Ventas`
  8. `DetalleVentas`
  9. `Facturas`
  10. `CuentasPorCobrar`
* Configuración de la persistencia Code First con DbContext, Data Annotations, Fluent API y migraciones.
* Implementación de los módulos CRUD completos para: **Clientes**, **Productos**, **Categorías** y **Usuarios**.
* Búsqueda flexible multi-criterio en el catálogo de productos (por código, nombre, categoría, rango de precio y estado activo/inactivo).
* Estructura del Menú Principal corporativo con navegación a todos los módulos del sistema.
* Batería de pruebas funcionales, validaciones de datos (Data Annotations / ModelState) y manejo controlado de excepciones.

### 5.2 Alcance de Fases Posteriores
* **Parte 2 (Unidades IV, V, VI):** ASP.NET Core Identity, autenticación y autorización por roles/claims, reportería avanzada (PDF, Excel, Dashboards gráficos) y lógica transaccional de ventas con actualización atómica de inventario.
* **Parte 3 (Unidades VII, VIII):** Exposición de Web APIs RESTful seguras con JWT, integración de mensajería asíncrona empresarial (Message Broker / RabbitMQ o Azure Service Bus) para eventos de facturación y stock bajo.

---

## 6. Limitaciones del Sistema (Parte 1)
* La persistencia transaccional del módulo de Ventas y Facturación quedará modelada en la base de datos, pero su flujo operativo completo (cobro en pasarela y timbrado) se desarrollará en las Partes 2 y 3.
* En esta primera entrega la autenticación es mínima: cookie de sesión propia con usuarios de la tabla `Usuarios` y contraseñas PBKDF2, más `[Authorize]` global y la política `AdminOnly`. No incluye bloqueo por intentos fallidos, recuperación de contraseña ni 2FA. Todo eso llega con la migración a ASP.NET Core Identity en la Unidad IV (Parte 2).

---

## 7. Beneficios Esperados
1. **Centralización y Calidad del Dato:** Eliminación de inconsistencias al disponer de una única fuente de verdad transaccional relacional.
2. **Eficiencia Operativa:** Reducción de más de un 60% en el tiempo necesario para registrar clientes, consultar precios y auditar el inventario.
3. **Escalabilidad y Mantenibilidad:** Base arquitectónica limpia, modular y desacoplada, facilitando la incorporación de nuevas reglas de negocio sin degradar el código existente.
4. **Cumplimiento Académico y Técnico:** Apego estricto a las mejores prácticas de la industria y a la rúbrica de ISO-720 de UNAPEC.
