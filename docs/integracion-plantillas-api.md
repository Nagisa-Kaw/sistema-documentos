# Integración del editor de plantillas con API y MySQL

Fecha: 8 de septiembre de 2026

## Objetivo

Esta etapa conecta el editor visual de `SistemaDocumentos.Web` con `SistemaDocumentos.Api` y la base MySQL `sistema_documentos`. El alcance se limita al catálogo de plantillas, sus versiones, el diseño JSON, las variables dinámicas y la publicación. Los módulos de documentos generados, lotes, firmas y validación todavía no se conectan.

## Qué se implementó

1. Se creó la rama `feature/integracion-plantillas-api` desde la versión actual de `develop`.
2. Se modeló el núcleo de plantillas de acuerdo con el modelo refinado en tercera forma normal:
   - `Plantilla`
   - `PlantillaVersion`
   - `Recurso`
   - `Variable`
   - `PlantillaVariable`
   - `PublicacionPlantilla`
3. Se agregaron los catálogos mínimos requeridos por las relaciones del modelo:
   - `TipoDocumento`
   - `Institucion`
   - `InstitucionVersion`
4. Se conservaron las tablas de ASP.NET Core Identity y se relacionaron los registros de creación/publicación con `AspNetUsers`.
5. Se agregó la migración `AddPlantillasCore`. La migración solamente crea las tablas, llaves, restricciones, índices y datos iniciales de esta etapa; no elimina ni vuelve a crear las tablas de Identity.
6. Se agregaron datos iniciales para desarrollo:
   - usuario técnico interno para peticiones locales sin sesión iniciada;
   - tipo de documento `CONSTANCIA`;
   - una institución y su primera versión;
   - variables `NOMBRE`, `CURSO`, `FECHA`, `FOLIO`, `NUMERO_DOCUMENTO` y `QR`.
7. Se implementó almacenamiento híbrido:
   - MySQL guarda metadatos, relaciones, versiones, publicación, hash y ubicación del recurso;
   - el diseño completo del editor se guarda como un archivo JSON fuera de MySQL, dentro de `App_Data/recursos/plantillas`;
   - la carpeta de recursos de ejecución está excluida de Git.
8. Se agregó validación del JSON del editor, límite de tamaño, hash SHA-256, control de rutas y limpieza del recurso anterior cuando se actualiza un borrador.
9. Se hizo inmutable una versión publicada. Para continuar editando se debe crear una versión nueva.
10. Se conectó el editor web con la API para crear plantillas, crear/abrir versiones, guardar cambios, asociar variables detectadas en el lienzo y publicar.
11. Se mantuvo el guardado local como respaldo cuando la API no está disponible.

## Endpoints agregados

### Plantillas y versiones

- `GET /api/plantillas`
- `POST /api/plantillas`
- `GET /api/plantillas/{id}`
- `GET /api/plantillas/{id}/versiones`
- `POST /api/plantillas/{id}/versiones`
- `GET /api/plantillas/{id}/versiones/{numero}`
- `GET /api/plantillas/{id}/versiones/{numero}/diseno`
- `PUT /api/plantillas/{id}/versiones/{numero}/diseno`
- `GET /api/plantillas/{id}/versiones/{numero}/variables`
- `PUT /api/plantillas/{id}/versiones/{numero}/variables`
- `POST /api/plantillas/{id}/versiones/{numero}/publicar`

### Catálogos

- `GET /api/catalogos/variables`
- `GET /api/catalogos/tipos-documento`
- `GET /api/catalogos/instituciones-versiones`

## Flujo de uso en el editor

1. Abrir la opción **Plantillas**.
2. Presionar **Nueva plantilla** y capturar nombre y descripción.
3. Diseñar el contenido normalmente.
4. Presionar **Guardar plantilla**. Para una plantilla nueva se solicita el tipo de documento, la institución y las notas, y se crea la versión 1.
5. Seleccionar una plantilla y una versión guardadas y presionar **Abrir** para reconstruir el lienzo desde el JSON almacenado.
6. Usar **Nueva versión** para conservar la versión anterior y guardar un diseño nuevo con el siguiente número.
7. Presionar **Publicar** para marcar la versión como activa e inmutable.

## Validaciones y respuestas

- `400 Bad Request`: datos incompletos, catálogos inexistentes o JSON de editor inválido.
- `404 Not Found`: plantilla o versión inexistente.
- `409 Conflict`: número de versión repetido, versión publicada que se intenta modificar o publicación duplicada.
- `201 Created`: plantilla, versión o publicación creada.
- `200 OK`: consulta o actualización correcta.

## Comprobaciones realizadas

- Compilación de la solución completa.
- Aplicación de la migración sobre `sistema_documentos`.
- Creación de la plantilla **Constancia de participación**.
- Guardado y recuperación de la versión 1 con `Constancia de participación {{NOMBRE}}`.
- Creación de la versión 2 sin perder la versión 1.
- Asociación de variables dinámicas.
- Publicación de la versión 1.
- Rechazo de edición sobre la versión publicada.
- Respuestas `400`, `404` y `409` en escenarios inválidos.
- Apertura del editor desde la aplicación web y verificación de las pantallas existentes.

## Seguridad y configuración

- La cadena de conexión continúa fuera del repositorio mediante User Secrets.
- El usuario técnico sin autenticación solamente está habilitado en `Development` para poder probar esta etapa.
- En otros ambientes las operaciones de escritura requieren un usuario autenticado.
- CORS acepta exclusivamente las direcciones locales configuradas para `SistemaDocumentos.Web`.

## Pendiente para las próximas etapas

- Pantallas de administración para tipos de documento e instituciones.
- Autenticación web completa y propagación del usuario real hacia la API.
- Módulo de generación de documentos y sustitución de variables.
- Recursos institucionales administrados, firmas, lotes y validación QR real.
- Almacenamiento productivo de recursos (servidor de archivos u objeto compatible) y estrategia de respaldo.
- Pruebas automatizadas de integración con una base aislada.
