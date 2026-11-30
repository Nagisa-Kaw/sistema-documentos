# Buscador documental y estadísticas reales

## Publicación y alcance

El 1 de octubre de 2026 se publicaron únicamente los tres commits aprobados de lotes background. Copia local, origin/develop y GitHub coincidieron en `3d2cfb98ec4f72e4ac70130f1c4f4fdaaee39b02`. Este es el inicio de esta fase posterior, exclusivamente local sobre develop. No push de buscador/estadísticas, ramas feature, PR ni cambios a main.

Antes: Dashboard con cifras/actividad simuladas; gestión documental con listado simple y filtros de cliente. Ahora: `/Documentos/Buscar` es la consulta administrativa central paginada SQL y el Dashboard consulta un único endpoint agregado real. Se conserva el contrato antiguo de gestión individual para no romper generación ni lifecycle; ese listado simple no es el buscador avanzado.

No se emiten documentos ni se regeneran PDFs en esta fase. Los datos de QA grande ya existían.

## Endpoints y permisos

- `GET /api/documentos/buscar`: filtros combinables, DTO de resultados y paginación.
- `GET /api/estadisticas/dashboard`: tarjetas, grupos, actividad y últimos documentos.
- `GET /api/documentos/{id}/validacion`: redirección privada a la URL pública canónica; no acepta destinos externos ni devuelve tokens en los DTO de búsqueda/estadísticas.

Los tres reutilizan CanViewDocuments: Administrador, Emisor y Consulta permitidos; Diseñador 403 y anónimo 401. Los documentos actualmente son consultables globalmente por los roles autorizados, sin introducir una nueva regla de propiedad documental. Los lotes siguen bajo su política previa de propietario/Administrador; el buscador solo indica pertenencia documental al lote y no proporciona su archivo, configuración ni administración.

PDF y detalle/historial mantienen sus endpoints y políticas normales. La Web abre el historial existente mediante `?documento=...`; no implementa otro motor de lifecycle. El Dashboard de Diseñador presenta su espacio de plantillas, sin consultar estadísticas restringidas. Actividad administrativa reducida solo para Administrador; otros roles reciben emisiones documentales permitidas, nunca actores, IP ni detalles administrativos.

DTOs pequeños: folio, nombre semántico, etiqueta histórica de tipo/institución, emisión UTC, firmantes históricos, lote y estado efectivo. No incluyen diseño JSON, PDF, hash, imagen de firma, token, código, contraseña ni ruta física. Resultados privados no-cache; HTML escapado y mensajes de error sanitizados.

## Filtros

`nombre`, `folio`, `folioExacto`, `curso`, `cursoExacto`, `evento`, `eventoExacto`, `anio`, `firmante`, `firmanteId`, `tipo`, `tipoId`, `lote` (GUID), `institucion`, `institucionId`, `fecha`, `desde`, `hasta`, `estado`, `pagina`, `tamano`, `orden`, `ascendente`.

Texto: hasta 120 caracteres; búsqueda parcial, mayúsculas/acentos insensibles según la collation real `utf8mb4_0900_ai_ci`. Los espacios exteriores se eliminan; los términos separados por espacios deben estar en el mismo valor semántico o nombre de firmante. No se intenta un algoritmo de relevancia/fuzzy. Coincidencia parcial significa que `Curso 1` puede incluir `Curso 10`; los enlaces de Curso/Evento desde estadísticas usan igualdad de valor recortado para evitarlo. `%`, comillas y contenido similar a SQL son valores parametrizados por EF, no SQL concatenado.

Fecha exacta: `fecha=2026-09-30`. Rango: `desde=2026-09-29&hasta=2026-09-30`, ambos días UTC completos; hasta se traduce a límite exclusivo del día siguiente. Fecha exacta no se combina con desde/hasta. Año significa año UTC de emisión, usando rango indexable, nunca el texto del folio. El navegador muestra fecha local junto con UTC. Rangos invertidos, año fuera del rango, GUID/paginación inválidos: 400.

Página predeterminada 1, tamaños 25/50/100, máximo de página 100000. Orden por fecha o folio, descendente por defecto, desempate por ID. Sin filtros devuelve una página; sin coincidencias devuelve total cero, no error. No se descargan todas las filas ni se filtra el dataset en memoria.

## Variables semánticas

Configuración `ConsultaDocumental` mediante Options, sin tabla ni columnas redundantes:

```json
{
  "ConsultaDocumental": {
    "Nombre": ["NOMBRE", "NOMBRE_COMPLETO", "BENEFICIARIO", "NOMBRE_BENEFICIARIO", "NOMBRE_PARTICIPANTE", "ALUMNO"],
    "Curso": ["CURSO", "NOMBRE_CURSO"],
    "Evento": ["EVENTO", "NOMBRE_EVENTO"],
    "TiposConstancia": ["CONSTANCIA"]
  }
}
```

Las claves se comparan eliminando espacios, guiones y guiones bajos, con normalización de mayúsculas y acentos. Se conserva creación libre de variables; una variable personalizada de persona/curso/evento necesita su alias en esta configuración, no se adivina por contenido. Variables Imagen/Firma/QR no se toman como personas por defecto. Cuando hay varios alias de persona, el resultado muestra el primero por VariableId; la búsqueda examina todos los valores semánticos. Curso/Evento cuentan un documento una vez por valor recortado distinto; si contiene dos cursos diferentes, contribuye a ambos, por lo que estos grupos no tienen por qué sumar el total de emisiones.

## Historia y definición de métricas

| Métrica | Definición |
|---|---|
| Generados | Documentos con emisión persistida en el periodo, incluidos cancelados/revocados/vencidos. |
| Constancias | Emisiones cuyo código estable TipoDocumento está explícitamente en TiposConstancia. No se usa Nombre.Contains. |
| Vigentes / Vencidos | Estado efectivo del ciclo de vida, incluida caducidad por VenceEl; cancelado/revocado prevalecen. |
| Revocados / Cancelados | Estados reales separados; no se mezclan. |
| Por tipo | Identidad estable + etiqueta histórica de la versión publicada. Un renombre mantiene sus etiquetas históricas separadas. Drilldown por identidad incluye sus versiones. |
| Por curso / evento | Valores reales de DocumentoDato, aliases configurados, TRIM, exclusión de null/vacío y distinct documento/valor, agrupado en SQL. |
| Por año | Año de EmitidoEn UTC. |
| Por firmante | Nombramiento histórico Firma → Firmante → PersonaVersion; una contribución por documento/firmante, no el titular actual. |
| Documentos validados QR | Documentos únicos con Resultado=Valido y Metodo=QR durante el periodo de consulta. |
| Intentos QR / éxitos QR | Todas las consultas QR / consultas QR exitosas, respectivamente; la entrada por código manual no incrementa QR. |

Para emisiones/gráficas se filtra por emisión; para Validacion y actividad por fecha de consulta/evento, respectivamente. Una consulta por token se considera canal QR, pero no permite distinguir un escaneo físico de abrir esa URL manualmente. La métrica no hace esa afirmación.

La clasificación de constancias se configura por identidad/código, no se inventa una categoría histórica. Valor predeterminado: CONSTANCIA. Otros códigos requieren declaración explícita del operador; cambiar la lista reclasifica la consulta por política de reporte, sin alterar PDFs ni versiones. QA grande declara CONSTANCIA_QA_LOTES; fixtures declaran CONSTANCIA_FIXTURE solo en su entorno. No se guardó esa configuración QA en la aplicación real.

Las etiquetas de institución proceden de PlantillaVersion.InstitucionVersion; tipo de PublicacionPlantilla.TipoDocumentoVersion; firmas del historial DocumentoFirma. No se sustituyen por la versión vigente del catálogo. Transacciones de lectura RepeatableRead evitan mezclar snapshots entre conteo/página o distintas métricas mientras un worker emite.

## SQL, índice y rendimiento

Migración `20261001062826_AddConsultaEmisionesIndex`: únicamente índice `(EmitidoEn, DocumentoId)` de EmisionDocumento. Up revisado; no altera tablas/datos de negocio ni Identity. Relaciones y filtros reutilizan índices existentes de DocumentoDato, publicación, firmas y LoteDetalle. No se añadió un índice indiscriminado sobre LONGTEXT: la búsqueda parcial requiere evaluar valores. SQL no carga Recurso, diseño ni blobs.

Buscador: 3 SELECT en una página no vacía: COUNT, proyección paginada con subconsultas de nombre/lote y carga conjunta de firmantes de esa página. No N+1. Dashboard con datos: 16 SELECT agregados/proyecciones acotadas; una petición de Web, no diez peticiones independientes. Top 10 + Otros en tipo/curso/evento/firmante; año no se recorta. Gráficas HTML/CSS, sin nueva dependencia. Sin cache para no esconder cambios.

Dataset reutilizado: `sistema_documentos_lotes_qa_20260929`, 1199 documentos, incluido el lote previo de 1000. No se generó otro lote ni se copió a sistema_documentos.

Medición HTTP observada en la repetición final en laptop con otras pruebas concurrentes (no SLA): sin filtros primera consulta 915 ms; folio exacto 140 ms; nombre 259 ms; año 94 ms; tipo 94 ms; firmante 121 ms; institución+año 113 ms; tipo+firmante 120 ms; nombre+folio 151 ms. Dashboard agregado: primera consulta 1168 ms y repeticiones calientes 551/560 ms. En una ejecución anterior sin esa carga se observaron 451 ms sin filtros y 370 ms para Dashboard. Medición directa SQL/EF en proceso nuevo: 16 consultas, arranque frío 9.13 s incluyendo construcción/compilación del modelo y consultas; repetición caliente 0.47 s. Buscador directo 92 ms y tres consultas. El arranque frío observado anteriormente fue 5.24 s. Resultados concretos están en evidencia externa; no son garantías de producción.

## QA y conservación

- Batería HTTP/browser: 94 comprobaciones, paginación sin repetidos, tamaños, orden, filtros, invalidaciones, inyección y matriz 401/403/200. DTO sin secretos; PDF autorizado y redirección pública canónica.
- Fixtures de consulta en `sistema_documentos_consulta_qa_20261001_r2`: 15 comprobaciones de aliases, Evento+Lote, Curso+Fecha, nombre+folio, institución+año, tipo+firmante, límites UTC/cambio de año, Top10+Otros, revocado/cancelado y cambios de nombres/versiones. Solo metadatos sintéticos para consultas, sin generar PDF oficial. No se modificó el dataset canónico grande. Una base de fixtures anterior conserva un ensayo fallido por expectativa de coincidencia parcial; no se eliminó automáticamente.
- Base `sistema_documentos_consulta_qa_20261001_empty`: construida mediante migraciones, sin documentos; Dashboard cero/arrays vacíos. UI probada además en intervalo sin datos.
- XSS almacenado en una variable de la base de fixtures: mostrado como texto, sin imagen ejecutable ni alertas.
- Regresión principal: 65 comprobaciones, 14 pantallas, editor local, PDF/ZIP existentes, QR/manual, roles, health/readiness/diagnóstico, historial/firmas y rechazo 409 de recancelación. Sin emitir documentos nuevos ni probar otra vez el volumen de 1000.
- Comparación de historia: 65 documentos/99 recursos principales y 1199 documentos/1201 recursos QA preservados; bytes/SHA/URI/tamaño de todos los recursos idénticos. DocumentoDato/DocumentoFirma/EmisionDocumento principales conservados. Muestra de 20 PDF históricos con QR físicamente decodificados, iguales a sus URL canónicas previas; PDF originales solo leídos.
- Compilación completa cero errores/advertencias, JavaScript revisado, modelo EF sin cambios pendientes y migración aplicada en main local y QA.

Respaldos SQL + Storage/App_Data + claves fuera de Git: `pre-buscador-estadisticas_20261001` y `pre-buscador-estadisticas-qa_20261001`. Evidencias privadas en Verificaciones/2026-10-01-buscador-estadisticas. No se versionan capturas, PDFs, SQL, secretos ni tokens.

## Matriz de requerimientos

| Requisito | Resultado |
|---|---|
| Nombre | Probado: aliases, acentos, mayúsculas y espacios; HTTP y SQL. |
| Folio | Probado: exacto, parcial, combinación y sin coincidencias. |
| Curso | Probado: aliases, igualdad/contiene y fecha. |
| Evento | Probado: alias, igualdad/contiene y lote en fixtures aisladas. |
| Año | Probado: emisión UTC y cambio de año; no se infiere del folio. |
| Firmante | Probado: referencia/nombre históricos y tipo+firmante. |
| TipoDocumento | Probado: identidad, nombre histórico y versiones. |
| Lote | Probado: lotes existentes grandes/pequeños y fixtures. |
| Fecha | Probado: día/rango, límites UTC, mismo día e intervalo inválido. |
| Institución | Probado: identidad+ año y nombres históricos. |
| Documentos generados | Probado: comparación con MySQL y cero datos. |
| Constancias generadas | Probado: códigos declarados; no todos los tipos se asumen constancias. |
| Por tipo | Probado: sumas y referencias históricas. |
| Por curso | Probado: valores reales y alias duplicado sin doble conteo. |
| Por evento | Probado: agrupación/Top10+Otros en fixtures. |
| Por año | Probado: dos años y dataset grande. |
| Por firmante | Probado: identidad y PersonaVersion histórica. |
| Validaciones QR | Probado: intentos/éxitos/únicos frente a Validacion; manual separado. |
| Revocados | Probado: estado real distinto de Cancelado, fixtures y principal. |

## Límites explícitos

No SLA, caché distribuida, índice fulltext/fuzzy, tabla precalculada ni nueva librería de gráficos. El dataset grande existente no tiene Evento: su coincidencia positiva se probó en otra base aislada, sin contaminarlo. Semántica global por aliases y clasificación por código requieren configuración institucional correcta; no existe aún un administrador visual de esa política. La gestión individual anterior conserva su listado sencillo compatible; consultas extensas deben usar Buscador. Grupos históricos de tipo con nombres distintos pueden tener la misma identidad de drilldown.

El renderer conserva su límite anterior: Chromium descargado produjo spawn UNKNOWN; QA sigue usando Chrome instalado configurado exclusivamente en User Secrets. No se tocó instalación reproducible/Linux, deployment, PDF, firmas, móvil ni la siguiente fase. Los commits nuevos permanecen locales hasta revisión y autorización de push.
