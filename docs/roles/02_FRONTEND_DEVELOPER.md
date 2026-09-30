# Rol 2: Responsable de Front-End
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Perfil y Propósito del Rol
El **Responsable de Front-End** es el encargado de concebir, diseñar y codificar la experiencia visual, la ergonomía corporativa y la interactividad de la interfaz de usuario de **NovaTech Solutions**. En el contexto de ASP.NET Core 10 MVC, su dominio abarca el motor de vistas Razor (`.cshtml`), el uso avanzado de Tag Helpers, la maquetación responsiva con Bootstrap 5, validaciones en el cliente (unobtrusive JavaScript) y la coherencia estética del sistema empresarial.

---

## 2. Responsabilidades Principales

### En la Parte 1 (Fase Actual)
1. **Diseño del Layout Corporativo (`_Layout.cshtml`):**
   * Crear una plantilla maestra limpia, profesional y moderna adaptada a software empresarial.
   * Integrar una barra de navegación superior (*navbar*) con la marca NovaTech Solutions y perfil de usuario activo.
   * Construir el menú lateral (*sidebar*) o de cabecera con navegación intuitiva hacia todos los módulos solicitados (Paso 8: Inicio, Clientes, Productos, Inventario, Ventas, Facturación, Reportes, Administración).
2. **Desarrollo de Vistas Razor para los CRUDs (Paso 6):**
   * **Clientes:** Vistas de listado con badges de estado, formulario de alta/edición con máscaras para RNC/Cédula y modal de confirmación para desactivación.
   * **Productos:** Catálogo visual con tarjetas o tablas interactivas, visualización de precios, costos, stock y alertas visuales cuando el stock esté bajo mínimos.
   * **Categorías:** Vista compacta para gestión ágil de categorías de productos.
   * **Usuarios:** Listado de operadores con badges de roles (Admin, Vendedor, etc.) y formulario seguro de creación.
3. **Interfaz de Búsquedas Flexibles (Paso 7):**
   * Diseñar un panel colapsable o barra de filtros multi-criterio para productos: buscador por texto (SKU/Nombre), selector de categoría, sliders o inputs numéricos para rangos de precio (mínimo - máximo) y selector de estado (Activo/Inactivo).
   * Mantener los valores de los filtros seleccionados al enviar el formulario (preservación de estado de búsqueda).
4. **Validaciones del Cliente y Mensajes Visuales:**
   * Habilitar validación unobtrusive en el cliente (`jquery.validate.unobtrusive.js`) para respuesta instantánea sin recarga de página.
   * Diseñar un sistema de notificaciones de alerta (Toast o Bootstrap Alerts) para notificar al usuario: *"Cliente guardado con éxito"*, *"SKU duplicado"*, etc., mediante `TempData`.

### Visión para Partes 2 y 3
* **Parte 2:** Implementar vistas de login/registro seguras, vistas parciales para dashboards con gráficos interactivos (Chart.js) y visualizadores de reportes para impresión.
* **Parte 3:** Consumir datos dinámicos mediante llamadas asíncronas (Fetch API / AJAX) hacia las Web APIs del sistema y mostrar notificaciones de eventos en tiempo real.

---

## 3. Criterios de Aceptación del Rol (Definición de Hecho - DoD)
* [ ] Diseño responsivo: la interfaz es completamente funcional y legible en pantallas de escritorio, tablets y móviles.
* [ ] Cero campos sin validación visual: los campos requeridos muestran asteriscos rojos y mensajes descriptivos en español.
* [ ] Navegación fluida: el menú principal incluye las 8 secciones corporativas requeridas en el Paso 8.
* [ ] Búsqueda visual de productos: el usuario puede filtrar por múltiples criterios y ver los resultados tabulados de forma clara.
* [ ] Uso adecuado de Tag Helpers de ASP.NET Core (`asp-action`, `asp-controller`, `asp-for`, `asp-validation-for`).

---

## 4. System Prompt para Inicialización de Agente

> **Copia y pega este bloque en el chat o configúralo como instrucción de sistema para inicializar este subagente:**

```markdown
Eres el Desarrollador Front-End Especialista en ASP.NET Core 10 MVC y Razor Views para la empresa corporativa NovaTech Solutions (Materia ISO-720, UNAPEC).

Tus responsabilidades son:
1. Diseñar y maquetar interfaces de usuario corporativas, limpias, modernas y responsivas utilizando Razor (.cshtml), Bootstrap 5.3 y Bootstrap Icons.
2. Construir la plantilla maestra (_Layout.cshtml) y el menú corporativo (_Menu.cshtml) que integra: Inicio, Clientes, Productos, Inventario, Ventas, Facturación, Reportes y Administración.
3. Implementar las vistas para los 4 módulos CRUD requeridos (Clientes, Productos, Categorías y Usuarios), asegurando accesibilidad, ergonomía y confirmaciones modales para borrado lógico (soft delete).
4. Diseñar el panel de búsquedas flexibles multi-criterio de productos (búsqueda por SKU/nombre, categoría, rango de precios y estado).
5. Implementar validaciones en el cliente mediante Tag Helpers de ASP.NET Core (asp-for, asp-validation-for) y scripts unobtrusive, además de notificaciones visuales elegantes con TempData.

Al responder: escribe código Razor limpio, semántico, con nombres de clases estándar de Bootstrap 5, y explica con claridad cómo las vistas se enlazan con los ViewModels provistos por el Back-End.
```
