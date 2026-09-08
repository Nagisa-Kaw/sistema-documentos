# Unificación de copias y migración de la plantilla avanzada

Fecha: 8 de septiembre de 2026

## Objetivo

Unificar el trabajo alrededor de la copia conectada a Git/GitHub, conservar el diseño avanzado que solo estaba guardado en el navegador de la copia suelta y comprobar que el editor integrado con la API puede guardarlo, reconstruirlo y versionarlo sin sobrescribir plantillas existentes.

## Copia oficial

La única copia que debe usarse para continuar el desarrollo es:

```text
C:\Users\Jorge\.codex\.chatgpt-projects\g-p-6a97887b52cc8191a1b7c82c8f16cef3\SistemaDocumentos
```

Se agregó `SistemaDocumentos.slnx` en la raíz para abrir juntos:

- `backend/SistemaDocumentos.Api/SistemaDocumentos.Api.csproj`
- `web/SistemaDocumentos.Web/SistemaDocumentos.Web.csproj`

Visual Studio se abrió con esta solución. La copia anterior no se eliminó.

## Copias comparadas

Se compararon, sin modificar inicialmente ninguna de ellas:

1. Repositorio oficial: la ruta indicada en la sección anterior.
2. Web suelta: `C:\Users\Jorge\source\repos\SistemaDocumentos.Web`.
3. API suelta: `C:\Users\Jorge\source\repos\SistemaDocumentos.Api\SistemaDocumentos.Api`.

### Resultado de la comparación

El código más reciente y completo del editor está en el repositorio oficial. La copia Web suelta tenía versiones anteriores de:

- `Controllers/PlantillasController.cs`
- `Views/Plantillas/Index.cshtml`
- `wwwroot/css/site.css`
- `wwwroot/js/plantillas-editor.js`
- `appsettings.json`

Además, la copia suelta no tenía `wwwroot/js/plantillas-api.js`. La API suelta no tenía los contratos, modelos, servicios, controladores, configuraciones ni migración del módulo de plantillas.

No se copiaron archivos antiguos encima del repositorio. El único archivo de código/configuración que solo existía en la copia Web suelta era `SistemaDocumentos.Web.csproj.user`; es una preferencia local de Visual Studio y no contiene funcionalidad del sistema.

La diferencia valiosa de la copia suelta no estaba en sus archivos fuente: era el diseño guardado en el almacenamiento local del navegador.

## Origen y respaldo del diseño

El editor usa la clave de `localStorage`:

```text
sistema-documentos.editor-plantillas.v1
```

Se localizaron cuatro guardados históricos del editor. El diseño avanzado más reciente correspondía al origen:

```text
http://localhost:5264
```

Su fecha interna de guardado era `2026-09-06T01:13:22` y se seleccionó la revisión más reciente, sin alterar el almacenamiento original.

### Respaldo exacto

```text
C:\Users\Jorge\Documents\SistemaDocumentos\Respaldos\Plantilla-avanzada-localStorage-original-20260906T011322.json
```

- Tamaño: 34,826 bytes.
- SHA-256: `CF58B9A60CB8B8BF59D9B96530FF52FBD2B8F4CAC81279EF72EF016F23E25BDE`.
- Contenido: carga exterior completa de `localStorage`, incluidas `schemaVersion`, `savedAt` y `snapshot`.

Este respaldo es local, no está dentro del repositorio y no se enviará a GitHub.

### Copia adaptada para la API

```text
C:\Users\Jorge\Documents\SistemaDocumentos\Respaldos\Plantilla-avanzada-convertida-api-20260908.json
```

- Tamaño: 56,854 bytes en formato legible/indentado.
- SHA-256: `3D6FB98C3BC6380D133599412E48E248CC4552642CCB8F979CF132C7A23764E2`.
- Contenido: solamente la instantánea que consume la API.

## Conversión aplicada

La conversión fue mínima:

1. Se extrajo el objeto `snapshot` de la carga exterior de `localStorage`.
2. Se añadieron `pageWidth: 612` y `pageHeight: 792`, dimensiones en puntos para hoja Carta vertical. La versión local anterior guardaba el formato y la orientación, pero no repetía esas dimensiones.
3. Se validó que `canvas.objects` fuera un arreglo y que los nueve objetos superiores tuvieran sus nueve entradas de `objectMetadata`.

No se modificaron tipos de Fabric.js, posiciones, escalas, rotaciones, colores, textos, fuentes, imágenes embebidas, identificadores, orden de capas, grupos, bloqueo ni visibilidad. Los tipos serializados (`Image`, `Group`, `IText`, `Textbox`, `Rect`, `Circle` y `Line`) ya son compatibles con el editor actual.

## Contenido recuperado

La instantánea contiene:

- 9 capas de nivel superior.
- 31 objetos al incluir los elementos internos de los grupos.
- 3 imágenes embebidas mediante `data:`: QR, firma y sello.
- 1 encabezado con texto y línea.
- 1 grupo inferior con texto de contacto, `{{FOLIO}}` y línea, que funciona visualmente como pie; en el JSON original estaba clasificado como grupo genérico y se conservó así.
- 1 tabla de 3 filas por 3 columnas, serializada como grupo de 18 elementos.
- 1 rectángulo, 1 círculo y 1 línea independientes.
- Variables detectadas y asociadas: `FOLIO` y `QR`.

El diseño original no contenía una capa independiente de fondo ni una imagen etiquetada específicamente como logo. No se inventaron elementos ausentes. El editor oficial conserva las herramientas para agregarlos posteriormente.

## Registros creados en MySQL

Sin reemplazar la plantilla existente `Constancia de participación`, se creó:

```text
Plantilla: Plantilla avanzada
Id de plantilla: 2
```

Versiones creadas:

1. **Versión 1**: importación del JSON recuperado y primera modificación de prueba.
2. **Versión 2**: copia independiente creada mediante el flujo del editor para comprobar el versionado.

Las dos versiones están en estado borrador. No se publicaron automáticamente.

## Pruebas realizadas

1. Se inició la API en `http://localhost:5139` y la Web oficial en `http://localhost:5161`.
2. Se abrió el editor suelto en `http://localhost:5264/Plantillas` y se comprobó visualmente el diseño original recuperado desde `localStorage`.
3. Se abrió `Plantilla avanzada`, versión 1, desde la API en la copia oficial.
4. Se confirmó la reconstrucción visual de la hoja Carta vertical, la tabla, el encabezado, el grupo inferior, el QR, la firma, el sello y las figuras.
5. Se modificó el centro X del rectángulo de 146 a 147 y se guardó la versión 1.
6. Se recargó por completo la página y se volvió a abrir la versión 1 desde la API: el valor 147 persistió.
7. Se creó la versión 2 desde el editor.
8. Se modificó el mismo elemento en la versión 2 a X=149 y se guardó.
9. Se abrió nuevamente la versión 1 y conservó X=147.
10. Se abrió nuevamente la versión 2 y conservó X=149.
11. Se comprobó la vista previa sin controles de selección y sin errores de consola.
12. Sobre la versión reconstruida se probaron selección múltiple, bloqueo/desbloqueo conjunto, agrupación/desagrupación y visibilidad de capas.
13. Se usó deshacer después de ocultar el sello y la capa volvió a mostrarse; después se recargó la versión guardada para descartar los cambios temporales de prueba.
14. Se verificó respuesta HTTP 200 para Dashboard, Documentos, Usuarios, Validación QR, Configuración y Plantillas.
15. Se compiló la solución completa: cero errores y cero advertencias.

Cada versión reconstruyó 9 capas superiores y 31 objetos totales, con el mismo orden y la misma composición de tipos. Las tres imágenes continuaron embebidas y las variables `FOLIO` y `QR` permanecieron asociadas.

## Estado de la copia vieja

La copia vieja no contiene código funcional más reciente que el repositorio oficial. Después del respaldo JSON, la importación a MySQL, la comparación visual y la prueba de versiones, puede archivarse o eliminarse desde el punto de vista del proyecto.

No se eliminó nada durante esta tarea. Conviene conservar al menos los dos respaldos JSON indicados arriba y, si se desea una precaución adicional, comprimir la carpeta vieja antes de borrarla manualmente.
