# Editor: elementos institucionales

Rama: `feature/editor-elementos-institucionales`, basada en `feature/editor-alineacion` después de integrar develop.

## Implementación

1. Se inspeccionó el editor existente y se conservaron su controlador, vista, lienzo Fabric, historial y guardado local.
2. Se añadió `plantillas-institucionales.js` como módulo complementario. Recibe una interfaz pequeña del editor para reutilizar inserción, límites de hoja, selección, capas e historial.
3. El panel izquierdo incorpora categorías Institucional, Formas y tablas y Archivo.
4. Firmas y sellos aceptan PNG, JPG y WebP hasta 5 MB. Se conserva el canal transparente del original. El nombre de capa se edita en propiedades.
5. El QR se genera realmente desde texto/URL, conserva proporción y almacena contenido y variable `{{QR}}`. El acceso anterior a la variable de texto sigue disponible.
6. Se agregó el acceso a `{{NUMERO_DOCUMENTO}}`, junto a fecha y folio existentes.
7. Encabezado y pie se crean como grupos de texto y línea. Pueden bloquearse, desagruparse y volver a agruparse con otros elementos.
8. Línea, rectángulo y círculo tienen controles de relleno, borde y grosor.
9. Las tablas permiten 1–12 filas y 1–8 columnas, con edición de celdas desde propiedades. Una línea por fila y separador `|` entre columnas.
10. Se incorporaron exportación/importación JSON y PDF cliente. Los enlaces de la última exportación permiten reintentar la descarga.
11. Se corrigió la serialización de metadatos anidados, la desagrupación compatible con Fabric 7 y las coordenadas de objetos dentro de selecciones. Shift permite extender la selección también desde capas.

## Archivos

- `web/SistemaDocumentos.Web/Views/Plantillas/Index.cshtml`: variable y carga ordenada de scripts.
- `web/SistemaDocumentos.Web/wwwroot/js/plantillas-editor.js`: interfaz de extensión, serialización y correcciones de compatibilidad.
- `web/SistemaDocumentos.Web/wwwroot/js/plantillas-institucionales.js`: elementos, propiedades, importación y exportaciones.
- `web/SistemaDocumentos.Web/wwwroot/css/site.css`: estilos limitados a los nuevos paneles.
- `web/SistemaDocumentos.Web/wwwroot/lib/qrcode/`: qrcode-generator 1.4.4 y licencia MIT.
- `web/SistemaDocumentos.Web/wwwroot/lib/jspdf/`: jsPDF 4.2.1 y licencia MIT.

Se eligió jsPDF 4.2.1 considerando las correcciones publicadas en sus [notas oficiales](https://github.com/parallax/jsPDF/releases/tag/v4.2.1). Las dependencias nuevas se sirven localmente; Fabric conserva la integración existente.

## Comprobaciones realizadas

- Compilación .NET: sin errores ni advertencias. Sintaxis de ambos JavaScript validada con Node.
- Navegador: inserción de firma y sello con PNG transparente de prueba, nombre personalizado y bloqueo.
- QR generado y actualizado a `https://sistema.local/validar/DOC-000002`; ancho y alto permanecieron en 180 al editar tamaño; bloqueo deshabilitó propiedades.
- Encabezado/pie, figuras y tabla agregados; tabla de tres filas editada y recuperada al recargar.
- Agrupación, desagrupación, duplicado, eliminación, deshacer y rehacer probados; selección extendida desde capas.
- Guardado local y recarga: nueve elementos con nombres y contenido específico recuperados. El JSON exportado incluye datos de QR, celdas, grupos y recursos.
- Importación de archivo de prueba A4 horizontal con variable y figura bloqueada; deshacer recuperó el diseño anterior.
- Vista previa inspeccionada visualmente: hoja completa, sin selección, cuadrícula ni guías.
- PDF generado en el navegador: encabezado PDF válido; MediaBox Carta 612×792 puntos y A4 horizontal 841.89×595.28 puntos. Se verificaron los bytes del enlace generado; no se confirmó una descarga automática a la carpeta Descargas del navegador integrado.
- Dashboard, Documentos, Usuarios, Validación QR, Configuración y Plantillas: HTTP 200. No se modificaron sus controladores ni su lógica.

## Límites de esta fase

- Todo continúa local: sin API, BD, almacenamiento remoto ni reemplazo real de variables.
- Firmas son imágenes visuales, no firmas digitales criptográficas ni validación de identidad.
- PDF de una hoja rasterizada a 3×: conserva tamaño y aspecto, pero el texto no es seleccionable; no incluye PDF vectorial ni generación masiva.
- El QR contiene un valor de prueba; no existe todavía el servicio de validación de la URL.
- Encabezado y pie son grupos convencionales, no zonas de flujo automático. Para cambiar su texto o incorporar recursos se desagrupan y reagrupan.
- Tablas con altura fija, sin combinar celdas ni redimensionar filas individualmente. Texto demasiado largo se rechaza. Desagrupar una tabla la convierte en figuras/textos individuales y deja de ofrecer edición conjunta de celdas.
- Guardado local sujeto a cuota del navegador. Se recomienda descargar JSON para diseños con imágenes; importación limitada a 15 MB, 1.000 objetos y recursos de imagen embebidos.
- Las pruebas de regresión de las demás pantallas son de carga HTTP, no una auditoría exhaustiva de todas sus interacciones.
