# PDF.js privado para derivados PNG/JPG

Distribución oficial `pdfjs-dist` **5.4.624**, licencia Apache-2.0.
Fuente: https://registry.npmjs.org/pdfjs-dist/-/pdfjs-dist-5.4.624.tgz
Integridad del archivo publicada por npm:

```
sha512-sm6TxKTtWv1Oh6n3C6J6a8odejb5uO4A4zo/2dgkHuC0iu8ZMAXOezEODkVaoVp8nX1Xzr+0WxFJJmUr45hQzg==
```

Se conservan sin modificación build/pdf.mjs y build/pdf.worker.mjs (reubicados
en esta carpeta), cmaps, standard_fonts, LICENSE y package.json. No se ejecuta
npm install desde la API. Los optionalDependencies de package.json son metadata
del paquete original y no están instalados ni se necesitan para el browser.

Solo se usa en contexto Chromium offline para rasterizar PDF oficiales
verificados. No hay endpoint estático público. Se incluyen los avisos de las
fuentes estándar libres Foxit/PDFium y Liberation (SIL OFL 1.1).
No incluir fuentes comerciales, browser binaries, rutas configuradas,
PDF/QR QA o documentos oficiales en esta carpeta.

Auditoría npm para esta versión: cero advisories aplicables al 2026-10-01.
Actualizar deliberadamente módulos, metadata/licencias y pruebas a la vez;
no descargar dependencias durante un render.
