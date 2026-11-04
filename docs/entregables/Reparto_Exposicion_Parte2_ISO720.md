# Reparto de la exposición · NovaTech (ISO-720, Parte 2)

Propuesta de reparto según las notas de `Presentacion_Parte2_NovaTech_ISO720.pptx` (14 diapositivas). Los tiempos son estimados. Cada quien también responde las preguntas de su área.

| Integrante | Diapositivas | Tema | Tiempo |
|---|---|---|---|
| Yessel Encarnacion (líder) | 1, 2, 14 | Qué aporta la Parte 2, alcance y cierre | 2 min |
| Saul Enrique (back-end) | 3, 4, 6 | Autenticación, permisos por rol, venta transaccional | 5 min |
| Emmanuel Tejeda (front-end) | 5, 10 | Interfaz por rol y reportes | 3 min |
| Jose Vasquez (base de datos) | 7, 8, 9 | Consistencia, cobros, bodega y anulación | 4 min |
| Railinzon Amansio (documentación) | 11 | Exportación a PDF y Excel | 2 min |
| Kevin De Los Santos (testing) | 12, 13 | Calidad y demostración en vivo | 6 min |

## Qué decir en una frase por persona
- **Yessel:** La Parte 1 dejó los datos y los CRUD; la Parte 2 define quién puede hacer qué, cómo se vende sin inconsistencias y cómo la gerencia ve los resultados.
- **Saul:** El permiso se valida en el servidor, no en el menú; la venta se hace en una transacción, con el precio de la base de datos.
- **Emmanuel:** Cada rol ve solo sus opciones, y la pantalla, el PDF y el Excel salen del mismo modelo de reporte.
- **Jose:** Un UPDATE condicionado evita vender o sacar lo que no hay, y anular una venta devuelve el inventario sin dejar datos a medias.
- **Railinzon:** Exportar es un permiso aparte, queda auditado y protege contra spreadsheet injection.
- **Kevin:** 425 pruebas automáticas en verde; la matriz relaciona cada caso, del TC-12 al TC-54, con su prueba.

## Preguntas probables
- **¿Por qué no usaron ASP.NET Core Identity?** (Saul) Migrar obligaba a reemplazar la tabla `Usuarios` y reiniciar claves; el hash ya usa PBKDF2 con 600 000 iteraciones y se agregaron bloqueo, permisos y auditoría. Falta la recuperación por correo y el 2FA.
- **¿Qué pasa si dos personas compran la última unidad?** (Saul o Jose) El UPDATE condicionado es atómico: solo una venta afecta la fila; la otra se rechaza.
- **¿Qué pasa con el doble clic?** (Saul) `ClaveOperacion` es única: la segunda solicitud devuelve la misma venta.
- **¿Por qué no se puede anular una venta con cobros?** (Jose) Habría que resolver el dinero recibido; eso corresponde a notas de crédito, fuera de esta entrega.
- **¿Por qué no hay tabla de movimientos?** (Jose) `RegistrosAuditoria` ya guarda usuario, fecha, IP y detalle. Una tabla propia haría falta para calcular kardex o costos.
- **¿Por qué no usaron triggers?** (Jose) La auditoría necesita el usuario de la aplicación, y un trigger escondería reglas de negocio.
- **¿Por qué QuestPDF y ClosedXML y no SSRS?** (Railinzon) El reporte comparte autorización, validación y auditoría con la aplicación.
- **¿Por qué pruebas con SQLite?** (Kevin) Son rápidas y respetan índices, FK y CHECK; además se recorrieron los flujos en SQL Server LocalDB.

## Antes de entrar al salón (15 min)
1. Base con datos de demostración: `dotnet ef database drop -f -p src/NovaTech.Infrastructure -s src/NovaTech.Web --framework net8.0`, y luego arrancar la aplicación para que se regenere (requiere `scripts/setup-dev.ps1 -DatosDemo` hecho antes en esa máquina).
2. `dotnet run --project src/NovaTech.Web --framework net8.0 --launch-profile https` y probar el login en https://localhost:7180.
3. Usuarios: `admin@`, `supervisor@`, `vendedor@`, `almacen@` y `facturacion@novatech.com`, con la contraseña de desarrollo (`dotnet user-secrets list --project src/NovaTech.Web`).
4. Zoom del navegador al 110–125 %.
