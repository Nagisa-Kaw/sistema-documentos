# Generación real de documentos

Fecha de implementación local: 10 de septiembre de 2026.

## Objetivo

Esta fase convierte el módulo `Documentos` en un flujo real de emisión a partir de una versión de plantilla publicada y activa. Los documentos, sus valores dinámicos, la emisión y el recurso PDF se guardan en MySQL; el archivo PDF se conserva en el almacenamiento local de `App_Data`.

No se implementaron publicación en GitHub, despliegue, correo, generación masiva, cancelación, firmas avanzadas ni validación pública completa.

## Flujo implementado

1. La Web consulta `GET /api/documentos/publicaciones`.
2. La API devuelve únicamente publicaciones activas y las variables asociadas a su versión.
3. La Web crea los controles para variables de texto, número, fecha y booleano. `FOLIO`, `NUMERO_DOCUMENTO` y `QR` son automáticas.
4. `POST /api/documentos/preparar` valida la publicación, los datos obligatorios y el JSON de la plantilla.
5. MySQL reserva el siguiente número mediante `FolioSecuencia`, separado por tipo de documento y año.
6. La API genera un código de validación aleatorio y un token QR criptográficamente seguros.
7. El resolvedor clona el JSON original y sustituye recursivamente variables incluso dentro de grupos, tablas y propiedades anidadas. La plantilla original no se modifica.
8. La Web carga el JSON resuelto en un `fabric.StaticCanvas`, regenera los elementos QR con la URL real y crea un PDF mediante jsPDF sin controles, guías, cuadrícula ni selección.
9. `POST /api/documentos/generar` valida la cabecera y tamaño del PDF, lo escribe primero como archivo temporal y abre una transacción.
10. La transacción crea `Recurso`, `Documento`, `DocumentoDato` y `EmisionDocumento`. El PDF se mueve a su ruta definitiva antes de confirmar. Ante un error se revierte la transacción y se eliminan los archivos de esa operación.
11. La Web vuelve a consultar el listado y permite abrir el PDF con `GET /api/documentos/{id}/pdf`.

## Modelo de datos y 3FN

- `Documento`: identifica la emisión lógica, su publicación de origen, autor, fecha y estado.
- `DocumentoDato`: relaciona un documento con cada variable y su valor. Su clave compuesta evita repetir una variable en el mismo documento.
- `EmisionDocumento`: extensión uno a uno que contiene folio, código de validación, token QR, vigencia y referencia al PDF.
- `FolioSecuencia`: contador técnico por tipo y año para evitar folios duplicados en concurrencia.
- `Recurso`: conserva metadatos, URI relativa, tamaño y SHA-256 del PDF.

La separación evita duplicar metadatos de plantillas, variables o recursos y coincide con el modelo refinado de Workbench. `BeneficiarioPersonaVersionId` se dejó pendiente porque el módulo Persona todavía no forma parte del modelo EF integrado; por ahora el propietario mostrado se obtiene del valor `NOMBRE`.

## Endpoints

- `GET /api/documentos/publicaciones`
- `POST /api/documentos/preparar`
- `POST /api/documentos/generar`
- `GET /api/documentos`
- `GET /api/documentos/{id}`
- `GET /api/documentos/{id}/datos`
- `GET /api/documentos/{id}/pdf`

En la rama local `feature/validacion-documentos`, la ruta Web `/Validacion/Documento/{token}` consulta la API pública y muestra el estado real. El flujo y los límites están descritos en `docs/validacion-publica.md`.

## Configuración local

La sección `Documentos` de `appsettings.json` define:

- `StoragePath`: raíz local de recursos.
- `MaxPdfBytes`: límite del PDF recibido.
- `PublicBaseUrl`: origen usado para construir la URL codificada en el QR.
- `PreparacionMinutos`: vigencia de una preparación antes de completarla.

Las credenciales de MySQL continúan en User Secrets y no se incluyen en el repositorio.

Los PDF quedan en:

`backend/SistemaDocumentos.Api/App_Data/recursos/documentos`

La carpeta completa `App_Data` permanece ignorada por Git.

## Migración y respaldos

Migración EF Core:

`20260910232039_AddDocumentosCore`

Antes de aplicarla se crearon, fuera del repositorio:

- `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\sistema_documentos_pre_generacion_20260910-172558.sql`
- `C:\Users\Jorge\Documents\SistemaDocumentos\RespaldosBD\App_Data_pre_generacion_20260910-172558.zip`

## Pruebas realizadas

- Compilación de API y Web sin errores ni advertencias.
- Consulta exclusiva de publicaciones activas.
- Generación de dos documentos con folios diferentes y valores independientes.
- Consulta individual de datos y descarga de ambos PDF.
- Verificación de una página Carta (`612 × 792 pt`) y revisión visual de las imágenes renderizadas.
- Reinicio de API y Web seguido de una nueva consulta para comprobar persistencia.
- Publicación inexistente: `404` sin crear registros.
- Variable obligatoria ausente: `400` sin crear registros.
- JSON de diseño ausente: `404` sin crear registros.
- PDF inválido: `400` sin crear registros ni temporales.
- Folio duplicado: rechazado por el índice único; la transacción de prueba no dejó registros.

## Limitaciones deliberadas

- El PDF se renderiza en el navegador. La API ya separa la preparación y el cierre transaccional para poder sustituir el render por un servicio server-side más adelante.
- Una preparación vive en memoria durante pocos minutos. Si la API se reinicia entre preparar y generar, debe prepararse de nuevo; el contador puede dejar un hueco, pero nunca reutiliza ni duplica folios.
- El texto dinámico conserva el comportamiento del objeto Fabric original. Para valores potencialmente largos, la plantilla debe usar `Textbox` con ancho apropiado.
- Variables dinámicas de archivo (`Imagen` y `Firma`) se reservan para una fase posterior. Las imágenes, firmas y sellos ya embebidos en el JSON sí se renderizan como parte del lienzo.
- El flujo administrativo de revocación/cancelación y la generación masiva siguen pendientes. La consulta pública básica se implementa en `feature/validacion-documentos`; todavía no se ha desplegado.
