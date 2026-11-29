# Generadores de los entregables

Regeneran los entregables de la carpeta superior a partir de `docs/`, `docs/evidencias/` y `diagramas/`:

| Script | Entregable |
|---|---|
| `build_doc.js` | `Documento_Tecnico_NovaTech_ISO720.docx` (Parte 1) |
| `build_deck.js` | `Presentacion_NovaTech_ISO720.pptx` (Parte 1) |
| `build_doc_parte2.js` | `Informe_Tecnico_Parte2_NovaTech_ISO720.docx` |
| `build_deck_parte2.js` | `Presentacion_Parte2_NovaTech_ISO720.pptx` (capturas 60-93) |
| `build_doc_parte3.js` | `Informe_Tecnico_Parte3_NovaTech_ISO720.docx` |
| `build_deck_parte3.js` | `Presentacion_Parte3_NovaTech_ISO720.pptx` |

Antes de `npm install`, comprueba con `npm prefix` que apunte a esta carpeta. Si una carpeta superior tiene `package.json`, npm la modifica a ella; en ese caso instala los paquetes en otra carpeta y define `NODE_PATH` con la ruta de su `node_modules`.

```powershell
cd docs/entregables/_generador
npm install docx pptxgenjs
node build_doc.js
node build_deck.js
node build_doc_parte2.js
node build_deck_parte2.js
node build_doc_parte3.js
node build_deck_parte3.js
```

Las capturas de la Parte 2 se tomaron con los datos de demostración (`scripts/setup-dev.ps1 -DatosDemo`); si se regeneran, conviene usar la misma base para que las cifras coincidan entre diapositivas.

- Equipo y roles: arreglo `EQUIPO` y `students` en `build_doc.js`, arreglo `team` en `build_deck.js` (y la tabla de `Guion_Demostracion_NovaTech.md`).
- Los diagramas de `diagramas/` son los bloques Mermaid de `docs/03` y `docs/04` renderizados a PNG; hay que volver a renderizarlos si esos diagramas cambian.
- Después de abrir el .docx en Word, aceptar la actualización de campos para llenar la tabla de contenido.
