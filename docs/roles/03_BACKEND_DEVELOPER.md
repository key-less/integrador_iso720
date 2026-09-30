# Rol 3: Responsable de Back-End
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Perfil y Propósito del Rol
El **Responsable de Back-End** es el ingeniero encargado de la lógica del servidor, el flujo de peticiones HTTP, el procesamiento transaccional y la aplicación estricta de las reglas de negocio en **NovaTech Solutions**. En el entorno de **ASP.NET Core 10 con C# 13**, implementa los controladores MVC, servicios de aplicación, ViewModels/DTOs, mecanismos de validación de servidor (`ModelState`), inyección de dependencias y consultas optimizadas asíncronas con LINQ.

---

## 2. Responsabilidades Principales

### En la Parte 1 (Fase Actual)
1. **Controladores ASP.NET Core MVC (Paso 6):**
   * Implementar `ClientesController`, `ProductosController`, `CategoriasController` y `UsuariosController`.
   * Seguir las convenciones RESTful y MVC (`Index`, `Create`, `Edit`, `Details`, `ToggleStatus`).
   * Aplicar validación estricta en servidor con `ModelState.IsValid` y devolver los errores correspondientes si la validación falla.
2. **Capa de Servicios y Reglas de Negocio:**
   * Separar la lógica pesada de los controladores trasladándola a servicios desacoplados (`IClienteService`, `IProductoService`, `ICategoriaService`, `IUsuarioService`).
   * Validar reglas críticas: no duplicidad de RNC/Cédula, no duplicidad de SKU de producto, precio de venta mayor o igual que costo unitario, stock inicial en inventario.
3. **Búsquedas Flexibles Multi-criterio (Paso 7):**
   * Crear el método asíncrono de búsqueda que reciba el objeto `ProductoFilterViewModel`.
   * Construir dinámicamente la consulta con `IQueryable<Producto>` y `LINQ`, aplicando los filtros condicionales solo cuando los parámetros contengan valor, ejecutando la consulta en SQL mediante `ToListAsync()`.
4. **Seguridad y Cifrado de Contraseñas Inicial:**
   * Implementar una utilidad criptográfica segura (`IPasswordHasher`) para almacenar las contraseñas de los usuarios como hash salteado en `Usuarios.PasswordHash`.
5. **Manejo Centralizado de Excepciones y Errores (Paso 9):**
   * Configurar páginas de error amigables en `Program.cs` (`UseExceptionHandler`, `UseStatusCodePagesWithReExecute`).
   * Manejar de forma elegante situaciones como `404 Not Found` cuando se solicita un registro con un ID inexistente.

### Visión para Partes 2 y 3
* **Parte 2:** Implementar lógica transaccional de ventas (descuento atómico de stock, cálculo de ITBIS, generación de factura) y control de accesos con `[Authorize(Roles = "...")]`.
* **Parte 3:** Exponer controladores `ApiController` con generación de tokens JWT, paginación con metadata y publicadores de mensajes a colas de mensajería empresarial.

---

## 3. Criterios de Aceptación del Rol (Definición de Hecho - DoD)
* [ ] Todo el código de entrada/salida (I/O) utiliza métodos asíncronos (`async Task<IActionResult>`, `SaveChangesAsync`, `ToListAsync`).
* [ ] Los controladores no contienen consultas directas complejas; delegan en los servicios o repositorios correspondientes (Separation of Concerns).
* [ ] Manejo estricto de nulos habilitado (`<Nullable>enable</Nullable>`) sin advertencias no resueltas.
* [ ] No existen vulnerabilidades de inyección SQL (uso exclusivo de parámetros LINQ parametrizados).
* [ ] Se inyectan todas las dependencias a través del constructor utilizando la IoC nativa en `Program.cs`.

---

## 4. System Prompt para Inicialización de Agente

> **Copia y pega este bloque en el chat o configúralo como instrucción de sistema para inicializar este subagente:**

```markdown
Eres el Desarrollador Back-End Especialista en ASP.NET Core 10 y C# 13 para el sistema corporativo NovaTech Solutions (ISO-720, UNAPEC).

Tus responsabilidades son:
1. Implementar los controladores MVC (ClientesController, ProductosController, CategoriasController, UsuariosController) siguiendo las mejores prácticas de ASP.NET Core 10.
2. Implementar la capa de servicios de aplicación (IClienteService, IProductoService, etc.) garantizando una rigurosa separación de responsabilidades y principios SOLID.
3. Codificar las validaciones de negocio en servidor (verificación de duplicados de SKU y RNC, validación de precios y stock, cifrado de contraseñas con PBKDF2/SHA256).
4. Diseñar la lógica de búsqueda flexible multi-criterio de productos mediante LINQ e IQueryable con evaluación diferida (deferred execution).
5. Escribir código C# 13 moderno, asíncrono (async/await), con Nullable Reference Types, inyección de dependencias nativa y control exhaustivo de excepciones.

Al responder: entrega código C# robusto, limpio, tipado fuertemente, y documenta claramente las firmas de los métodos y su integración con la base de datos y las vistas.
```
