# Guion de Demostración y Defensa Técnica
## Proyecto Integrador ISO-720 · NovaTech Solutions (Parte 1)

Asignatura: Desarrollo de Software con Tecnología Open Source II (ISO-720) · Profesor: Arnaldo Abreu

---

## 1. Equipo y roles

| Integrante | Matrícula | Rol |
| :--- | :--- | :--- |
| Yessel Encarnacion | A00117375 | Líder o coordinador del proyecto |
| Emmanuel Tejeda | A00117713 | Responsable de Front-End |
| Saul Enrique | A00117028 | Responsable de Back-End |
| Jose Vasquez | A00115558 | Responsable de base de datos |
| Kevin Alejandro De Los Santos Rosario | A00116290 | Responsable de testing y documentación (testing) |
| Railinzon Amansio | A00113580 | Responsable de testing y documentación (documentación) |

El rol de testing y documentación se reparte entre dos integrantes: Kevin responde por las pruebas y la ejecución de la matriz, y Railinzon por el documento técnico, la presentación y este guion.

---

## 2. Preparación antes de entrar al salón

Hacerlo 15 minutos antes, con la laptop que se va a proyectar.

1. **Base de datos limpia** (para que los datos de la demo no choquen con los existentes):
   ```powershell
   dotnet ef database drop -f -p src/NovaTech.Infrastructure -s src/NovaTech.Web
   dotnet ef database update -p src/NovaTech.Infrastructure -s src/NovaTech.Web
   ```
2. **Credenciales del administrador**: el correo es `admin@novatech.com` y la clave está en user-secrets de la máquina. Si es una máquina nueva, ejecutar `./scripts/setup-dev.ps1 -GenerarPassword` y anotar la clave que muestra (solo la muestra una vez).
3. **Levantar la aplicación** (cerrar cualquier instancia anterior; una instancia abierta bloquea `bin/`):
   ```powershell
   dotnet run --project src/NovaTech.Web --launch-profile https
   ```
   Abrir `https://localhost:7180`, iniciar sesión una vez para comprobar que funciona y cerrar sesión.
4. **Plan B sin internet**: Bootstrap y jQuery se cargan desde CDN con SRI. Si el salón no tiene internet, abrir antes la aplicación una vez con conexión para que el navegador guarde los recursos, o usar las capturas del Anexo A del documento técnico.
5. Tener abiertos: el navegador en el login, la presentación (`Presentacion_NovaTech_ISO720.pptx`) y una terminal en la raíz del proyecto (por si piden `dotnet test`).
6. Zoom del navegador al 110 % o 125 % para que se lea en el proyector.

Los datos de prueba que se crean durante la demo son siempre los mismos, para que el resultado sea predecible:

| Dato | Valor |
| :--- | :--- |
| RNC del cliente | `131000002` (dígito verificador válido) |
| Nombre completo | María Fernández Peña |
| Razón social | Distribuidora Caribe SRL |
| Correo / teléfono | `contacto@caribe.com.do` / `8095551234` |
| Límite de crédito | `50000` (y `-5000` para el error) |
| SKU nuevo | `SKU-TC05-01`, precio `2500`, costo `1800` |
| SKU con error | `SKU-TC06-01`, precio `100`, costo `150` |
| Búsqueda por SKU | `SKU-SRV-01` |
| Usuario de prueba | rol Almacén, clave `NovaPass2026*` |

---

## 3. Orden de la presentación (aprox. 15 minutos)

| Min | Diapositiva | Habla | Qué dice (idea central) |
| :-: | :--- | :--- | :--- |
| 0:00 | 1. Portada | Yessel | Saludo, nombre del sistema (NovaTech Enterprise Core System) y orden de la exposición. |
| 0:45 | 2. El problema | Yessel | Las cuatro deficiencias de NovaTech Solutions y cómo la Parte 1 sienta la base. |
| 2:00 | 3. Arquitectura | Saul | Cuatro proyectos, flujo vista, controlador, servicio, DbContext y base de datos. |
| 3:30 | 4. Base de datos | Jose | MER de 10 tablas, Code First, integridad y soft delete. |
| 5:00 | 5. CRUDs y búsqueda | Emmanuel | Cuatro módulos, buscador y paginación. |
| 6:00 | 6. Validaciones | Saul | Validación en cliente y servidor, y reglas de negocio. |
| 7:00 | 7. Seguridad | Saul | Cookie, política AdminOnly y PBKDF2. |
| 8:00 | 8 y 9. Calidad y matriz | Kevin | 331 pruebas, 11 de 11 casos aprobados. |
| 9:00 | 10. Equipo | Railinzon | Roles y entregables. |
| 9:45 | 11. Demostración en vivo | Kevin conduce | Ver sección 4. |
| 14:00 | 12. Cierre y preguntas | Yessel | Parte 2 y preguntas. |

---

## 4. Demostración en vivo, paso a paso

Cada paso indica quién habla, qué se proyecta, qué se ingresa y qué respuesta del sistema hay que resaltar.

### Paso 1. Inicio de sesión y menú (Yessel o Kevin)
- **Proyectar:** `/Account/Login`.
- **Ingresar:** `admin@novatech.com` y la clave del administrador.
- **Resaltar:** el dashboard y el menú lateral con los módulos; los de la Parte 2 dicen "Próximamente".

### Paso 2. Alta de cliente, TC-01 (Emmanuel)
- **Proyectar:** Clientes, botón Nuevo Cliente.
- **Ingresar:** tipo RNC, `131000002`, María Fernández Peña, Distribuidora Caribe SRL, `contacto@caribe.com.do`, `8095551234`, límite `50000`.
- **Resaltar:** redirección al listado con la alerta verde "Cliente creado exitosamente" y el registro en la tabla.

### Paso 3. Documento duplicado, TC-02 (Saul)
- **Ingresar:** el mismo RNC `131000002` con otros datos.
- **Resaltar:** alerta roja "El número de documento ya se encuentra registrado". Explicar que lo valida el servicio, además del índice único en la base de datos.

### Paso 4. Límite de crédito negativo, TC-03 (Emmanuel y Saul)
- **Ingresar:** un RNC nuevo (`131000010`) y límite `-5000`.
- **Resaltar:** el mensaje "El límite de crédito debe ser ≥ 0". Emmanuel explica la validación en el navegador (Data Annotations con jQuery Validate) y Saul que el servidor la repite.

### Paso 5. Desactivar un cliente, TC-04 (Emmanuel)
- **Hacer:** botón rojo de la fila, confirmar en el modal.
- **Resaltar:** el cliente desaparece de Activos y aparece con el filtro Inactivos. Jose explica que no se borra de la base: `IsActive = 0`.

### Paso 6. Producto y regla de precio, TC-05 y TC-06 (Saul)
- **Ingresar primero:** `SKU-TC05-01`, categoría Redes y Telecomunicaciones, precio `2500`, costo `1800`. Resaltar que el producto aparece con stock 0 (Jose: el inventario se crea en la misma transacción).
- **Ingresar después:** `SKU-TC06-01`, precio `100`, costo `150`.
- **Resaltar:** "El precio de venta no puede ser inferior al costo unitario".

### Paso 7. Búsquedas, TC-07 y TC-08 (Emmanuel)
- **Ingresar:** `SKU-SRV-01` en el buscador: solo aparece el servidor. Luego limpiar y filtrar categoría Redes y Telecomunicaciones, precio mínimo `500`, máximo `3000`.
- **Resaltar:** solo productos de esa categoría dentro del rango. Si se creó `SKU-TC05-01` en el paso 6, también aparece (su precio, 2500, está dentro del rango).

### Paso 8. Categoría protegida, TC-09 (Jose)
- **Hacer:** desactivar Redes y Telecomunicaciones.
- **Resaltar:** "No se puede desactivar una categoría con productos asignados".

### Paso 9. Usuarios, hash y roles, TC-10 (Jose y Kevin)
- **Ingresar:** Administración, Usuarios, nuevo usuario con rol Almacén y clave `NovaPass2026*`.
- **Resaltar en SSMS o `sqlcmd`:** `PasswordHash` con formato `v1:600000:<sal>:<hash>`, nunca la clave.
  ```powershell
  sqlcmd -S "(localdb)\MSSQLLocalDB" -d NovaTechDb -E -Q "SELECT Email, PasswordHash FROM Usuarios"
  ```
- **Luego (Saul):** cerrar sesión, entrar con el usuario de rol Almacén y abrir `/Usuarios`: lo redirige a Acceso denegado (política AdminOnly).

### Paso 10. Error controlado, TC-11 (Emmanuel)
- **Ingresar en la barra de direcciones:** `/Productos/Edit/99999`.
- **Resaltar:** la página corporativa "Recurso no encontrado", sin trazas ni pantalla amarilla de ASP.NET.

### Paso 11. Pruebas automatizadas (Kevin, opcional)
```powershell
dotnet test src/NovaTech.slnx
```
Resultado esperado: 331 aprobadas y 0 fallidas. Los nombres de las pruebas empiezan con el ID del caso (`TC01_` a `TC11_`).

---

## 5. Si algo falla durante la demo

| Situación | Qué hacer |
| :--- | :--- |
| La aplicación no abre en el puerto 7180 | Revisar que `dotnet run` siga activo; si dice que `bin/` está bloqueado, cerrar `NovaTech.Web.exe` y repetir. |
| "No se puede conectar a LocalDB" | `sqllocaldb start MSSQLLocalDB` y repetir `dotnet ef database update`. |
| El RNC de la demo ya existe | Se hizo la demo antes sin resetear: usar otro RNC válido o resetear la base. |
| No hay internet | Usar las capturas del Anexo A del documento técnico. |
| No recuerdan la clave del administrador | `dotnet user-secrets list --project src/NovaTech.Web`. |

---

## 6. Preguntas que puede hacer el docente, por rol

### Líder del proyecto (Yessel)
- **¿Por qué esas tecnologías?** .NET 10 LTS, ASP.NET Core MVC, EF Core 10 y SQL Server: soporte a largo plazo, un solo lenguaje de punta a punta y herramientas de migración integradas (docs/02).
- **¿Cómo se organizó el equipo?** Cinco roles (líder, front-end, back-end, base de datos, testing y documentación), con el último compartido entre dos personas.
- **¿Qué queda para la Parte 2?** Identity, auditoría con usuario real, ventas con inventario atómico, facturación, cuentas por cobrar y reportes.

### Back-End (Saul)
- **¿Qué es la inyección de dependencias y dónde se usa?** Los controladores reciben interfaces (`IClienteService`, `IProductoService`, etc.) por constructor; se registran en `Program.cs`. Permite sustituir implementaciones y probar con una base en memoria.
- **¿Por qué Application referencia a Infrastructure?** Decisión del equipo: sin capa de repositorio, el `DbContext` ya es la unidad de trabajo. Si se necesitara independencia del proveedor, se introduciría `IApplicationDbContext`.
- **¿Dónde están las reglas de negocio?** En los servicios de `NovaTech.Application`, no en los controladores. Los mensajes exactos están en `MensajesNegocio`.
- **¿Cómo se protege la aplicación?** Cookie `HttpOnly`/`Secure`/`SameSite=Strict`, `FallbackPolicy` global, política `AdminOnly` en Usuarios, token antiforgery automático en los POST y `ReturnUrl` solo local.
- **¿Qué pasa si un usuario se desactiva con sesión abierta?** `ValidacionSesionCookieEvents` revoca la sesión.

### Base de datos (Jose)
- **¿Qué es Code First y qué son las migraciones?** Las entidades C# definen el esquema; `InitialCreate` registra los cambios y `dotnet ef database update` los aplica. `docs/script.sql` es el script idempotente equivalente.
- **¿Por qué no hay borrado en cascada?** Para no perder historial financiero: las FK usan `NO ACTION` y el borrado es lógico.
- **¿Cómo funciona el soft delete?** Filtro global `IsActive` en Cliente, Producto, Categoría, Usuario y Rol; los servicios usan `IgnoreQueryFilters()` para reactivar, para validar duplicados y en consultas de historial.
- **¿Para qué sirve `RowVersion`?** Concurrencia optimista: si dos usuarios editan el mismo registro, el segundo recibe un aviso en vez de sobrescribir al primero.
- **¿Qué restricciones tiene la base?** Índices únicos (documento, SKU, correo), CHECK en precios, stock, montos y límites, y una columna calculada `CantidadDisponible` en Inventarios.

### Front-End (Emmanuel)
- **¿Cómo validan en el navegador?** Data Annotations generan atributos `data-val-*` que lee jQuery Validate; el servidor valida otra vez.
- **¿Por qué los mensajes salen en español?** `MensajesValidacionEspanol` reemplaza los textos por defecto de MVC para campos numéricos y obligatorios.
- **¿Qué es un Tag Helper?** Atributos como `asp-for` y `asp-action` que generan HTML correcto, enlaces y tokens antiforgery.
- **¿Cómo se reutiliza la interfaz?** Parciales `_BuscadorListado`, `_Paginador` y `_Notifications`, y un layout maestro.

### Testing (Kevin)
- **¿Cómo prueban?** 331 pruebas xUnit: unitarias sobre SQLite en memoria (con índices, FK y CHECK activos) e integración HTTP con `WebApplicationFactory`. Además, la matriz se ejecutó a mano contra LocalDB, con consulta directa a la base.
- **¿Por qué SQLite y no SQL Server en las pruebas?** Velocidad y aislamiento; el esquema de SQL Server se verifica aparte con un modelo de diseño (`EsquemaSqlServerTests`).
- **¿Cómo se relaciona la matriz con el código?** Cada caso TC tiene una prueba cuyo nombre empieza con su ID.

### Documentación (Railinzon)
- **¿Qué se entrega?** El documento técnico consolidado (Word) con portada, los siete documentos de diseño, conclusiones y el anexo de evidencias; la presentación; este guion.
- **¿Dónde está cada parte?** `docs/01` a `docs/07`, `docs/script.sql`, `docs/evidencias/` y `docs/entregables/`.
