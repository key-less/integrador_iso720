# Reparto de la exposición · NovaTech (ISO-720, Parte 1)

Tiempo total: unos 20 minutos con la demo. Cada quien también responde las preguntas de su rol.

| Integrante | Diapositivas | Tema | Tiempo |
|---|---|---|---|
| Yessel Encarnacion (líder) | 1, 2, 3, 4, 16 | Problema de NovaTech, alcance de la Parte 1, cierre y Parte 2 | 3 min |
| Railinzon Amansio (documentación) | 5, 15 | Por qué .NET 10 + EF Core + SQL Server; entregables | 2 min |
| Saul Enrique (back-end) | 6, 11 | Arquitectura por capas, inyección de dependencias, seguridad (cookie, PBKDF2) | 3 min |
| Jose Vasquez (base de datos) | 7, 8 | MER de 10 tablas, Code First, FK sin cascada, soft delete, RowVersion | 3 min |
| Emmanuel Tejeda (front-end) | 9, 10 | CRUDs, buscador, paginación, validación en navegador y servidor | 3 min |
| Kevin De Los Santos (testing) | 12, 13, 14 | 331 pruebas, matriz 11/11, demo en vivo | 6 min |

En la demo (diapositiva 14) cada paso tiene el chip de quien habla.

## Qué decir en una frase por persona
- **Yessel:** NovaTech trabajaba con Excel y sin control; la Parte 1 deja la base: datos, CRUDs, búsquedas y seguridad mínima.
- **Railinzon:** Elegimos .NET 10 LTS porque trae inyección de dependencias, Code First y un mismo pipeline para las Partes 2 y 3.
- **Saul:** El controlador valida y delega al servicio; el servicio aplica las reglas y usa el DbContext. La seguridad es cookie + PBKDF2 y Identity llega en la Parte 2.
- **Jose:** Diez tablas en 3FN; no se borra nada de verdad (IsActive), no hay cascada y RowVersion evita pisarse ediciones.
- **Emmanuel:** Cuatro módulos con buscador y paginación reutilizables; se valida en navegador, servidor y base de datos.
- **Kevin:** 331 pruebas automáticas y 11 de 11 casos manuales aprobados; los nombres de las pruebas empiezan con el ID del caso (TC01_...).

## Preguntas probables
- **Yessel/Railinzon:** ¿Por qué .NET y no Java? ¿Qué queda para la Parte 2? ¿Qué se entrega?
- **Saul:** ¿Qué es la inyección de dependencias? ¿Por qué Application referencia a Infrastructure? ¿Cómo se protege la app? ¿Qué pasa si se desactiva un usuario con sesión abierta? (se revoca la sesión)
- **Jose:** ¿Qué es Code First y una migración? ¿Por qué no hay cascada? ¿Para qué sirve RowVersion? ¿Qué restricciones tiene la base?
- **Emmanuel:** ¿Cómo validan en el navegador? ¿Qué es un Tag Helper? ¿Por qué los mensajes salen en español? ¿Cómo reutilizan la interfaz?
- **Kevin:** ¿Cómo prueban? ¿Por qué SQLite en las pruebas? ¿Cómo se relaciona la matriz con el código?

Las respuestas completas están en `docs/entregables/Guion_Demostracion_NovaTech.md` §6, y cada diapositiva tiene notas del presentador.

## Antes de entrar al salón (15 min)
1. `dotnet ef database drop -f -p src/NovaTech.Infrastructure -s src/NovaTech.Web` y luego `dotnet ef database update ...`
2. `dotnet run --project src/NovaTech.Web --launch-profile https` y probar login en https://localhost:7180
3. Clave del admin: `dotnet user-secrets list --project src/NovaTech.Web`
4. Zoom del navegador al 110–125 %.
