# Orquestación de Subagentes - Proyecto Integrador ISO-720
## NovaTech Solutions · Sistema de Gestión Empresarial

Este directorio contiene las especificaciones formales, responsabilidades y *System Prompts* de los **cinco subagentes especializados** requeridos para el desarrollo exitoso del proyecto integrador.

---

## 👥 Mapa de Roles y Flujo de Interacción

```mermaid
flowchart TD
    Lider["👑 1. Líder / Coordinador de Proyecto\n(docs/roles/01_LIDER_PROYECTO.md)"]
    
    DBA["🗄️ 4. Responsable de Base de Datos\n(docs/roles/04_DBA_DATABASE.md)"]
    Backend["⚙️ 3. Responsable de Back-End\n(docs/roles/03_BACKEND_DEVELOPER.md)"]
    Frontend["🎨 2. Responsable de Front-End\n(docs/roles/02_FRONTEND_DEVELOPER.md)"]
    QA["🧪 5. Testing y Documentación\n(docs/roles/05_TESTING_DOCUMENTACION.md)"]

    Lider -->|Asigna requerimientos y arquitectura| DBA
    Lider -->|Define contratos y alcance| Backend
    Lider -->|Supervisa UX/UI y vistas| Frontend
    Lider -->|Exige criterios de aceptación y defensa| QA

    DBA -->|Expone DbContext, Entidades y Migraciones| Backend
    Backend -->|Provee ViewModels, Controladores y APIs| Frontend
    Frontend <-->|Valida experiencia de usuario y feedback| Backend
    QA -->|Valida contra matriz de pruebas| Backend
    QA -->|Valida interfaz y responsividad| Frontend
    QA -->|Genera evidencias y reporte técnico| Lider
```

---

## 📋 Resumen de Roles y Enlaces a Especificaciones

| # | Rol | Archivo de Especificación | Enfoque Principal en Parte 1 |
| :-: | :--- | :--- | :--- |
| **1** | **Líder de Proyecto** | [`01_LIDER_PROYECTO.md`](01_LIDER_PROYECTO.md) | Gobernanza del proyecto, diseño de arquitectura de solución, cumplimiento estricto de la rúbrica de ISO-720 y coordinación del equipo. |
| **2** | **Responsable Front-End** | [`02_FRONTEND_DEVELOPER.md`](02_FRONTEND_DEVELOPER.md) | Vistas Razor (.cshtml), layout maestro corporativo, menú principal, componentes de búsqueda, alertas visuales y validaciones con jQuery Validate. |
| **3** | **Responsable Back-End** | [`03_BACKEND_DEVELOPER.md`](03_BACKEND_DEVELOPER.md) | Controladores ASP.NET Core MVC, servicios de dominio, reglas de negocio, DTOs, inyección de dependencias y consultas LINQ asíncronas. |
| **4** | **Responsable Base de Datos** | [`04_DBA_DATABASE.md`](04_DBA_DATABASE.md) | Modelado MER (10 tablas), entidades C#, Fluent API, configuración de DbContext, migraciones Code First, índices y datos semilla. |
| **5** | **Testing y Documentación** | [`05_TESTING_DOCUMENTACION.md`](05_TESTING_DOCUMENTACION.md) | Matriz de pruebas funcionales (casos de prueba), pruebas unitarias con xUnit, documentación técnica en Markdown/Word y guión de demostración. |

---

## 💡 Cómo Utilizar Estos Perfiles en Futuras Sesiones o con Otros Modelos

Cada archivo `.md` de este directorio incluye una sección titulada **"System Prompt para Inicialización de Agente"**. 
Cuando inicies un nuevo chat o utilices otros modelos (Gemini, Claude, GPT, etc.), simplemente copia y pega dicho bloque como primera instrucción para que el modelo asuma de inmediato la personalidad técnica, restricciones y objetivos de dicho rol.
