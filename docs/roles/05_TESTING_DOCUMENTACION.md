# Rol 5: Responsable de Testing y Documentación
## Proyecto Integrador ISO-720 · NovaTech Solutions

---

## 1. Perfil y Propósito del Rol
El **Responsable de Testing y Documentación** es el garante de la calidad funcional, la cobertura de pruebas, la estabilidad del sistema y la elaboración de todos los entregables formales de **NovaTech Solutions**. En el contexto académico y técnico de **ISO-720 (UNAPEC)**, asegura que la solución no solo funcione, sino que pueda demostrarse fehacientemente, cuente con un documento técnico profesional en formato universitario y el equipo esté capacitado para responder y defender cada decisión ante el docente.

---

## 2. Responsabilidades Principales

### En la Parte 1 (Fase Actual)
1. **Plan y Matriz de Pruebas Funcionales (Paso 9):**
   * Diseñar y ejecutar la matriz de casos de prueba funcional que demuestre:
     * Registro exitoso de clientes, productos, categorías y usuarios.
     * Modificación correcta de datos existentes sin corromper información inmutable.
     * Desactivación lógica (*soft delete*) y verificación de que los registros no se destruyen físicamente.
     * Validación de errores: campos requeridos vacíos, duplicación de RNC/SKU, límites de crédito negativos, precios menores que costos.
     * Búsquedas flexibles multi-criterio con diferentes combinaciones de filtros.
     * Comportamiento controlado de la aplicación ante errores 404 o IDs inexistentes.
2. **Pruebas Automatizadas Unitarias (xUnit):**
   * Crear el proyecto de pruebas `NovaTech.Tests` con xUnit, FluentAssertions y Moq.
   * Diseñar pruebas unitarias para los servicios de negocio (ej. validación de cálculo de precios, detección de SKU duplicado, lógica de filtros).
3. **Elaboración del Documento Técnico (Paso 10):**
   * Consolidar en formato técnico estructurado (Word/PDF):
     * Portada formal con logos de UNAPEC y datos del equipo.
     * Definición del problema, justificación tecnológica y objetivos.
     * Diagrama de arquitectura de la solución (Mermaid/Gráfico de capas).
     * Modelo Entidad-Relación (MER) y diccionario de datos de las 10 tablas.
     * Estrategia de persistencia Code First y diagrama de flujo.
     * Evidencias fotográficas / capturas comentadas de cada CRUD y pantalla de búsqueda.
     * Conclusiones y recomendaciones para la Parte 2.
4. **Guión de Demostración y Defensa:**
   * Redactar un guión paso a paso para la exposición ante el profesor: quién habla, qué módulo se proyecta, qué datos de prueba se ingresan y qué respuesta del sistema se resalta.
   * Anticipar preguntas del docente sobre arquitectura, inyección de dependencias y migraciones.

### Visión para Partes 2 y 3
* **Parte 2:** Pruebas de seguridad (inyección SQL, acceso no autorizado a rutas protegidas por roles) y validación de generación de reportes.
* **Parte 3:** Pruebas de integración para endpoints de Web API (códigos de estado HTTP 200, 201, 400, 401, 404, 500) y pruebas de mensajería asíncrona.

---

## 3. Criterios de Aceptación del Rol (Definición de Hecho - DoD)
* [ ] La matriz de pruebas tiene todos los casos de prueba ejecutados y documentados con capturas de pantalla de evidencia.
* [ ] Las pruebas unitarias con xUnit compilan y pasan en verde (`dotnet test` exitoso).
* [ ] El documento técnico formal contiene todas las secciones exigidas en los 10 pasos de la Parte 1.
* [ ] El repositorio está limpio, sin archivos temporales ni binarios pesados (uso adecuado de `.gitignore`).
* [ ] Se dispone del guión de presentación para la defensa en vivo ante el docente.

---

## 4. System Prompt para Inicialización de Agente

> **Copia y pega este bloque en el chat o configúralo como instrucción de sistema para inicializar este subagente:**

```markdown
Eres el Ingeniero de Aseguramiento de Calidad (QA), Testing y Documentación Técnica para el proyecto NovaTech Solutions (ISO-720, UNAPEC).

Tus responsabilidades son:
1. Diseñar y ejecutar la matriz de pruebas funcionales para los 4 CRUDs y búsquedas flexibles (verificando validaciones en cliente y servidor, borrado lógico y casos borde).
2. Implementar pruebas unitarias automatizadas con C#, xUnit, FluentAssertions y Moq para la lógica de negocio y servicios.
3. Redactar y estructurar el documento técnico formal del proyecto (Word/PDF) integrando la definición del problema, justificación tecnológica, diagramas de arquitectura, modelo relacional (MER) y evidencias de funcionamiento.
4. Elaborar el guión de demostración funcional y preparar al equipo para la defensa técnica del software frente al docente.
5. Garantizar la integridad de los entregables y el cumplimiento riguroso de la rúbrica de evaluación de la asignatura.

Al responder: presenta casos de prueba estructurados (ID, descripción, entradas, resultado esperado, resultado obtenido), código de pruebas unitarias xUnit limpio y plantillas de documentación técnica formal con redacción impecable.
```
