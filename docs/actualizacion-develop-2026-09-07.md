# Actualización de develop — 7 de septiembre de 2026

Se incorpora el trabajo de `feature/editor-elementos-institucionales`, incluyendo los avances anteriores del editor: capas, bloqueo, visibilidad, selección múltiple, alineación, distribución, snapping, agrupación e historial; además de firmas, sellos, QR, figuras, tablas, vista previa y exportación local JSON/PDF.

Los detalles y limitaciones funcionales están en `editor-elementos-institucionales.md`. Las pantallas web continúan con datos simulados; esta actualización no conecta el editor a la API ni a la base de datos.

Se incorporan las dependencias de validación ya presentes localmente y sus licencias. Se ajusta `.gitignore` para incluir el archivo minificado de jQuery Validation utilizado por `_ValidationScriptsPartial.cshtml`, que la regla genérica `dist/` omitía.

## Verificación de esta actualización

- `dotnet build` de SistemaDocumentos.Web: cero errores y cero advertencias.
- Ejecución local temporal y respuesta HTTP 200 de Dashboard, Documentos, Usuarios, Validación QR, Configuración y Plantillas.
- HTTP 200 de los dos módulos JavaScript del editor y de las dos dependencias de validación.
- Revisión de espacios/conflictos con `git diff --check`.

Estas verificaciones comprueban compilación y carga, no repiten todas las interacciones del editor ni prueban la API contra MySQL. Los modelos de base de datos y documentos privados de Descargas no se incluyen en esta actualización. No se modifica `main`.
