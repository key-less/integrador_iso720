# NovaTech Solutions - Sistema de Gestión Empresarial Integrado
## Proyecto Integrador ISO-720 · Desarrollo de Software con Tecnologías Propietarias y Open Source II
### Universidad APEC (UNAPEC)

---

> ### ▶️ ¿Primera vez abriendo el proyecto?
> Sigue **[`docs/INSTRUCCIONES_APERTURA.md`](docs/INSTRUCCIONES_APERTURA.md)**: requisitos, instalación, credenciales de administrador y solución de problemas.
> Abre **`NovaTech.sln`** (en la raíz). Funciona en Visual Studio 2022 (.NET 8) y 2026 (.NET 10).

---

## 🏢 Visión General del Proyecto
**NovaTech Solutions** es una empresa corporativa que requiere modernizar de forma integral la gestión de sus procesos neurálgicos: clientes, productos, inventario, ventas, facturación y cuentas por cobrar, superando la operativa tradicional basada en procesos manuales y hojas de cálculo dispersas.

Este repositorio contiene la arquitectura, diseño de base de datos, especificaciones de roles y base conceptual para la **Parte 1** del Proyecto Integrador, sentando las bases escalables para las entregas acumulativas del cuatrimestre:

* **Parte 1 (Unidades I, II y III):** Arquitectura N-Capas/MVC, Modelo Entidad-Relación, Persistencia Code First (EF Core 10), CRUDs base y Búsquedas Multi-criterio.
* **Parte 2 (Unidades IV, V y VI):** Seguridad corporativa (Identity, RBAC), Reportería gerencial y Procesos de Negocio transaccionales.
* **Parte 3 (Unidades VII y VIII):** Servicios Web distribuidos (Web API / REST), Mensajería empresarial asíncrona e Integración final.

---

## 👥 Equipo de Subagentes Especializados

Para garantizar la máxima especialización y calidad de software, el proyecto se divide en cinco roles estructurales:

| Rol | Agente / Archivo | Responsabilidad Principal |
| :--- | :--- | :--- |
| **1. Coordinador / Líder de Proyecto** | [`docs/roles/01_LIDER_PROYECTO.md`](docs/roles/01_LIDER_PROYECTO.md) | Gestión de alcance, arquitectura global, sincronización de roles y cumplimiento de rúbrica. |
| **2. Responsable de Front-End** | [`docs/roles/02_FRONTEND_DEVELOPER.md`](docs/roles/02_FRONTEND_DEVELOPER.md) | Vistas Razor MVC, UI responsiva (Bootstrap 5), UX corporativa, navegación y validaciones del cliente. |
| **3. Responsable de Back-End** | [`docs/roles/03_BACKEND_DEVELOPER.md`](docs/roles/03_BACKEND_DEVELOPER.md) | Controladores ASP.NET Core, servicios de dominio, reglas de negocio, DTOs y validaciones de servidor. |
| **4. Responsable de Base de Datos** | [`docs/roles/04_DBA_DATABASE.md`](docs/roles/04_DBA_DATABASE.md) | Modelado relacional (MER), entidades EF Core 10, migraciones Code First, índices y datos semilla. |
| **5. Testing y Documentación** | [`docs/roles/05_TESTING_DOCUMENTACION.md`](docs/roles/05_TESTING_DOCUMENTACION.md) | Plan y ejecución de pruebas unitarias/funcionales, manual técnico, evidencias y defensa del proyecto. |

Consulte la [Guía de Subagentes](docs/roles/README.md) para conocer los prompts de activación y flujos de trabajo colaborativos.

---

## 📁 Estructura Documental y Arquitectónica

```text
ISO720_Integrador/
├── README.md                                      # Visión general y hoja de ruta
├── docs/
│   ├── 01_DEFINICION_PROBLEMA_Y_ALCANCE.md       # Paso 1: Problemática, objetivos, usuarios y alcance NovaTech
│   ├── 02_JUSTIFICACION_TECNOLOGICA.md           # Paso 2: Análisis comparativo .NET 10 LTS vs Java/Jakarta EE
│   ├── 03_DISEÑO_ARQUITECTURA.md                 # Paso 3: Arquitectura N-Capas, flujo de datos y principios SOLID
│   ├── 04_DISEÑO_BASE_DATOS_MER.md               # Paso 4: MER completo (10 tablas requeridas), tipos y restricciones
│   ├── 05_ESTRATEGIA_PERSISTENCIA.md             # Paso 5: Code First con EF Core 10, DbContext y migraciones
│   ├── 06_ESPECIFICACION_CRUDS_Y_BUSQUEDAS.md    # Pasos 6, 7 y 8: CRUDs (Clientes, Productos, Categorías, Usuarios), búsquedas y menú
│   ├── 07_MATRIZ_PRUEBAS_Y_ENTREGABLES.md        # Pasos 9 y 10: Matriz de pruebas funcionales y checklist de entrega
│   └── roles/
│       ├── README.md                              # Orquestación de subagentes
│       ├── 01_LIDER_PROYECTO.md                   # Perfil Líder de Proyecto
│       ├── 02_FRONTEND_DEVELOPER.md               # Perfil Front-End Developer
│       ├── 03_BACKEND_DEVELOPER.md                # Perfil Back-End Developer
│       ├── 04_DBA_DATABASE.md                     # Perfil Base de Datos / DBA
│       └── 05_TESTING_DOCUMENTACION.md            # Perfil QA & Documentación
└── src/                                           # Código fuente estructurado (solución en construcción)
```

---

## 🛠️ Stack Tecnológico Seleccionado (Parte 1)

* **Plataforma:** .NET 10 (LTS 2025–2028) / C# 13
* **Framework Web:** ASP.NET Core MVC (Server-Rendered con Razor Views)
* **ORM:** Entity Framework Core 10 (Estrategia Code First)
* **Motor de Base de Datos:** Microsoft SQL Server Developer / Express Edition (o Azure SQL Database)
* **Diseño Front-End:** Bootstrap 5.3, Bootstrap Icons, HTML5 Semántico, CSS3 corporativo
* **Testing:** xUnit, FluentAssertions, Moq
