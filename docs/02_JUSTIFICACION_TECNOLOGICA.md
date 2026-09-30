# Paso 2: Selección y Justificación Tecnológica
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Contexto de Selección Tecnológica
Para el desarrollo de la aplicación corporativa distribuida de **NovaTech Solutions**, se evaluaron las dos plataformas empresariales predominantes en el mercado y contempladas en el programa académico de ISO-720:

1. **Ecosistema Microsoft / .NET:** ASP.NET Core 10 LTS con C# 13 y Entity Framework Core 10.
2. **Ecosistema Java / Jakarta EE:** Spring Boot 3.x / 4.x o Jakarta MVC 2.x con Hibernate/JPA.

---

## 2. Decisión del Equipo de Arquitectura
El equipo seleccionó **ASP.NET Core 10 MVC con C# 13 y Entity Framework Core 10**, respaldado por **Microsoft SQL Server / LocalDB / Express Edition**.

---

## 3. Matriz Comparativa de Criterios

| Criterio de Evaluación | ASP.NET Core 10 MVC (C# 13) | Spring Boot / Jakarta MVC (Java) | Justificación para NovaTech Solutions |
| :--- | :--- | :--- | :--- |
| **Soporte y Ciclo de Vida (LTS)** | **.NET 10 LTS** lanzado en nov 2025, soporte activo de nivel corporativo hasta nov 2028. | Spring Boot 3.x / 4.x con soporte extendido, pero dependiente de compatibilidad de plugins Jakarta EE 11. | .NET 10 ofrece una garantía de estabilidad y parches de seguridad de 36 meses bajo soporte oficial. |
| **Rendimiento y Consumo de Recursos** | Excelente en benchmarks TechEmpower; bajo consumo de memoria RAM gracias a Kestrel, optimizaciones JIT y tipos por valor (`struct`, `Span<T>`). | Elevado rendimiento en JVM, pero con mayor huella de memoria inicial (heap footprint) y tiempos de arranque superiores (*cold start*). | Para un sistema corporativo local o en nube, ASP.NET Core ofrece una eficiencia en tiempo de respuesta y uso de memoria óptimo. |
| **Inyección de Dependencias (IoC)** | **Nativa en el framework:** `IServiceCollection` integrada en el núcleo sin necesidad de librerías externas pesadas. | Robusta (Spring Context / CDI), pero añade mayor complejidad y sobrecarga de configuración en proyectos medianos. | Permite definir ciclos de vida (`Transient`, `Scoped`, `Singleton`) de forma directa, limpia y estandarizada en `Program.cs`. |
| **Persistencia y ORM** | **Entity Framework Core 10:** soporte nativo de Code First, migraciones incrementales, LINQ fuertemente tipado, compilación de consultas y shadow properties. | Hibernate / Spring Data JPA: muy maduro, pero la configuración de mapeos relacionales y migraciones (Flyway/Liquibase) requiere dependencias añadidas. | EF Core 10 provee una sintaxis unificada en C# para consultas complejas, evitando errores en tiempo de ejecución gracias al tipado estricto. |
| **Integración Front-End / MVC** | **Razor View Engine:** compilación previa de vistas, Tag Helpers fuertemente tipados (`asp-for`, `asp-action`), Model Binding bidireccional y validación nativa con Data Annotations. | JSP / Thymeleaf: funcional, pero con menor tipado estático y chequeo en tiempo de compilación frente a Razor Tag Helpers. | Reduce drásticamente los errores tipográficos en formularios y agiliza la sincronización de modelos de vista con entidades de dominio. |
| **Evolución hacia Servicios y Mensajería (Partes 2 y 3)** | ASP.NET Core unifica en el mismo pipeline MVC, Web APIs RESTful, gRPC, SignalR y conectividad con Azure Service Bus / RabbitMQ sin cambiar de framework. | Requiere incorporar módulos adicionales (Spring Cloud, Spring Integration, etc.) que incrementan la curva de aprendizaje. | Facilita la transición fluida hacia las entregas 2 y 3 sin reescribir la arquitectura base. |

---

## 4. Detalle de los Componentes Seleccionados

### 4.1 Lenguaje: C# 13 (.NET 10 SDK 10.0.303)
* **Tipado estricto con Nullable Reference Types (`<Nullable>enable</Nullable>`):** Previene la clásica excepción de puntero nulo (*billion dollar mistake*), garantizando estabilidad en tiempo de ejecución.
* **Pattern Matching y Switch Expressions:** Permiten evaluar estados de clientes, órdenes de compra y facturación de forma concisa y declarativa.
* **Records y Tipos Inmutables:** Utilizados para DTOs (Data Transfer Objects) y ViewModels, asegurando inmutabilidad en la transferencia de datos entre capas.
* **Asincronía Integral (`async`/`await`):** Todas las operaciones de entrada/salida (I/O hacia la base de datos) se ejecutan asíncronamente con `Task<T>`, evitando el bloqueo de subprocesos en Kestrel y maximizando el rendimiento con múltiples usuarios concurrentes.

### 4.2 Framework Web: ASP.NET Core 10 MVC
* **Arquitectura de Pipeline y Middleware:** Configuración modular y transparente en `Program.cs` para el enrutamiento (`Routing`), manejo global de excepciones, archivos estáticos (`wwwroot`) y control de sesiones.
* **Model Binding y ModelState:** Conversión automática de peticiones HTTP POST a objetos de negocio con validación instantánea mediante Data Annotations (`[Required]`, `[StringLength]`, `[Range]`, `[RegularExpression]`).

### 4.3 ORM y Persistencia: Entity Framework Core 10
* Estrategia **Code First**: Las clases del dominio definen el esquema relacional.
* **Migraciones Versionadas:** Cada modificación de modelo genera un script C# versionable en Git, asegurando que cualquier miembro del equipo o entorno de producción replique la base de datos con un simple `dotnet ef database update`.
* **Fluent API:** Centralización de restricciones avanzadas (índices únicos, llaves foráneas compuestas, borrado en cascada restringido y filtros de consulta globales para *soft delete*).

### 4.4 Motor de Base de Datos: Microsoft SQL Server / LocalDB
* Cumplimiento total de propiedades ACID (Atomicidad, Consistencia, Aislamiento y Durabilidad).
* Integración de primer nivel con las herramientas de depuración de Visual Studio, VS Code y el CLI de `dotnet`.
* Preparado para transicionar a Azure SQL o PostgreSQL según la infraestructura de despliegue.

### 4.5 Interfaz de Usuario: Razor Views + Bootstrap 5.3 + Bootstrap Icons
* Enfoque **Server-Rendered MVC**: Generación del HTML en el servidor para velocidad de carga inicial y navegación estructurada.
* Estilos responsivos corporativos compatibles con dispositivos móviles, tablets y monitores de escritorio empresariales.
