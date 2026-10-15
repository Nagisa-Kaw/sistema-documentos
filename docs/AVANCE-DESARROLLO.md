# Avance de desarrollo y configuración del entorno

Este documento registra los pasos realizados durante la configuración inicial del proyecto para que todos los integrantes del equipo puedan conocer el estado actual, reproducir el entorno y continuar trabajando sobre la misma base.

> Rama de integración utilizada: `develop`.

## Fase local actual — auditoría y unificación de interfaz Web (12–14 de octubre de 2026)

Base publicada `26cfcd8805f092ea5d6f78e5071a425aea3b2ca8`. Se unificaron tablas,
formularios, modales, encabezados, estados, foco y menú móvil conservando el diseño
SistemaDocs. Botones del editor con contraste corregido; acciones de gestión de
plantillas visibles solo para Administrador/Diseñador conforme a las políticas
existentes. Mensajes de red comprensibles y listas sin resultados obsoletos al fallar.
Configuración no presenta límites/defaults como reales si no se pudo consultar la API.
Iconografía de acciones sin emojis; ejemplos del editor explícitamente identificados.

Navegación real HTTPS, 19 pantallas, escritorio/móvil y smoke de laptop; detalles,
historiales, modales, vista previa, lote existente, filtros vacíos, fallos de red y
cuatro roles. Sin emisiones ni cambios de datos documentales. Build completo 0/0;
sin migración ni cambios en API/BD/renderer. Cambios previos Android/API conservados
y excluidos de los commits Web. Solo commits locales: sin push ni cambios en main.
Alcance, resultados y límites: [auditoria-interfaz.md](auditoria-interfaz.md).

Segunda pasada cerrada el 14 de octubre: secciones desplegables, recursos,
Código QR, variables, propiedades y controles de Oficios uniformados. Corregida
la columna implícita del grid que causaba desbordamiento a 1350 px, sin ocultarlo
con overflow global; también el vacío excesivo del selector en móvil. Capturas
1920×1080, 1366×768 y 390×844 revisadas; 50 comprobaciones de interacción del
editor/Oficios y regresión de navegación/roles/errores sin excepciones JS.
Chrome al 125 % comprobado manualmente por el usuario: Plantillas y Oficios sin
cortes, superposiciones ni scroll horizontal de página. Health HTTPS 200 Healthy
y build completo 0 errores/0 advertencias. Un único commit local adicional,
sin API/Android/BD, emisiones, push ni cambios en main; auditoría no equivalente
a certificación WCAG ni a cobertura de todos los navegadores.

Cierre final del 14 de octubre: Validación QR usa el panel con sesión válida y
layout público sin sesión, reutilizando controller/formulario/resultados y sin
cambiar QR históricos, permisos, antiforgery ni rate limiting. Apariencia aprobada
conservada; contraste de «consulta manual» elevado a 7.58:1. Corregido únicamente
el `step` del interlineado para permitir el `1.16` nativo de Fabric que bloqueaba
guardar. 50 interacciones repetidas y 68 comprobaciones adicionales; borrador
«QA cierre interfaz 2026-10-14», v1, guardado y reabierto por API, sin publicación
ni emisión. Datos y 99 recursos históricos intactos. Resoluciones/overflow
reverificados, 125 % conserva confirmación manual previa; Dashboard y QR interno/
público comprobados, health 200 y build 0/0. Último commit exclusivamente Web/docs,
local sin push; Android/API/`.gitignore` siguen separados. Detalle en la auditoría.

## Fase local actual — backups e instalación Windows (5 de octubre de 2026)

Base inicial local/remota: `e4c6c9a46e49852f8e3615bfc759f82770a7ed16`; clonado,
versiones y firmantes ya publicados al comenzar. Esta nueva fase queda **solo local**
en develop: sin push, PR, ramas ni cambios a main. El apartado anterior es histórico.

Scripts de backup conjunto MySQL/Storage/Data Protection, manifiesto UTC/versión/bytes/
SHA, verificación, retención 7 diarios/4 semanales/3 mensuales **separada por BD**,
Task Scheduler SYSTEM y restore QA de destino nuevo. Ventana sin escrituras mediante
pausa de API/Web; MySQL80 nunca detenido. Trigger programado real terminado con código0.
Tarea diaria QA de02:00 registrada deshabilitada, no se afirma protección diaria real
activada del proyecto habitual. QA corrigió mezcla de BD/orden de retención; el backup
nuevo de esta fase eliminado por el primer algoritmo fue reconstruido desde principal
intacta. Backups anteriores no afectados. Fixtures negativas/path safeguards verificadas.

Publish self-contained API/Web win-x64, App_Data excluida, configuración externa DPAPI/
ACL, usuarios MySQL runtime DML/migración separados, migración y bootstrap one-shot
desde artefacto, primer Administrador idempotente con cambio obligatorio. WindowsServices
nativo, cuentas virtuales, restart y logs JSONL externos. Key ring DpapiMachine compartido
para servicios; restore CurrentUser original probado aparte bajo Jorge, sin recifrar XML.

Alternativa de browser explícita y reproducible: Chrome for Testing153.0.8010.12 fijado
por Microsoft.Playwright1.63.0, descarga oficial limpia/manifest SHA, sandbox activo.
Managed Chromium de caché aún reproduce spawn UNKNOWN sin causa demostrada; no dependencia
del Chrome Development ni fallback. PowerShell portable7.6.5 con SHA oficial para tareas.
No fuentes comerciales ni browser binarios versionados. Quill advisory sigue pendiente.

Restore QA:65 documentos/99 recursos/9 plantillas/9 usuarios/4 roles; migraciones/Identity/
PDFSHA/QR/firmantes/keys. Instalación limpia desde publish y17 checks; servicios QA91 checks,
siete documentos solo en base aislada (visual,Oficio,lote5), PNG/JPG/ZIP/XLSX/folios,
editores/UI. Siete QR nuevos y uno histórico físicamente decodificados y páginas visuales
inspeccionadas. Restart de servicios real conserva cookies,key XML y siete SHA PDF.
Principal: baseline completo16 tablas y99 archivos permanece idéntico.

HTTPS QA temporal y firewall únicamente dos puertos/LocalSubnet/Wi-Fi, sin abrir3306 ni
alterar perfil de red. Prueba física en otra PC confirmada por el usuario: login/cambio
de contraseña/Dashboard, HTTPS, PDF/descarga, QR público, código manual, buscador y emisión.
Folio LAN `CQAN-2026-000097` registrado solo en restoreQA, con datos y firma institucional.
No se probó escaneo físico con teléfono. Sin reboot
de máquina ni ensayo completo de upgrade/rollback: procedimiento documentado. Build0/0,
EF sin diferencias y sin migración nueva; NuGet sin vulnerabilidades reportadas.

Detalles y comandos: `docs/backups-restauracion.md`, `docs/instalacion-windows.md` y
`docs/despliegue-checklist.md`. Linux/dominio/certificado real/cifrado off-site y operación
definitiva siguen pendientes. No se inicia móvil ni deployment público.

## Fase local actual — clonado, restauración y cambio masivo de firmantes (5 de octubre de 2026)

Base inicial local/remota verificada: `ec5880c7e4e4415f9cf96da364257b70b8596093`.
Trabajo exclusivamente local en `develop`: sin push, PR, nuevas ramas ni cambios
a `main`. No se inicia instalación, backups periódicos, despliegue ni móvil.

Historial de plantillas con número, autor, fecha, estado y observaciones; duplicación
de una versión específica hacia una plantilla independiente y v1 en borrador;
restauración histórica como nueva versión, sin borrar ni sobrescribir versiones
posteriores y sin publicación automática. Se conserva el DesignJson completo y las
variables tanto del editor visual como de Oficios, con JSON privado independiente,
verificación de bytes/SHA y referencias institucionales canónicas.

Documentos añade **Duplicar / Usar como base**: precarga datos editables y vuelve a
la generación oficial existente, con nueva identidad, folio, QR y código. No copia
el PDF ni crea una relación de reemisión/sustitución. Administrador/Emisor pueden
usarlo conforme a los permisos de consulta; Administrador/Diseñador gestionan
plantillas. `/Firmantes/CambioMasivo` es exclusivamente administrativo: filtros,
impacto, selección, motivo y confirmación de cantidad; crea nuevos borradores por
plantilla, con resultados individuales, idempotencia persistida y conflictos
controlados ante trabajo concurrente. Publicar sigue siendo una acción adicional.

QA en BD/Storage separados: diez plantillas visuales/Oficio, restauración v1 a v4
con v2/v3 intactas, dos solicitudes concurrentes de cambio sobre diez plantillas,
reintento idempotente, edición independiente, permisos, UI/XSS, recurso ausente y
firma vencida. Once emisiones QA en total, incluidas cinco de lote y dos de
lifecycle; nueve QR físicos del conjunto principal comprobados. Snapshot real de
Plantilla avanzada leído sin modificar la base principal, copiado y comparado
íntegramente en QA (nueve elementos de primer nivel; solo referencias canónicas
adaptadas al cruzar bases). Persistencia comprobada después de reiniciar API/Web.

Principal: **65 documentos y 99 recursos** intactos; comparación completa de las
16 tablas documentales/institucionales revisadas y de los bytes/SHA de todos los
recursos. Regresión de 65 comprobaciones/14 pantallas/editor; Oficios, renderer,
exportaciones, búsqueda, Dashboard, validación y lifecycle conservados. Build
0 errores/0 advertencias; EF sin cambios ni migración nueva. NuGet no reporta
vulnerabilidades en las fuentes consultadas; el advisory Quill y los pendientes
de browser reproducible/Linux permanecen documentados, no resueltos por esta fase.

**Pendiente explícito:** firmante dinámico por cargo. `Cargo` es texto libre y
`PlantillaFirmante` fija `FirmaId`; no hay identidad de cargo/titularidad única que
permita resolver sin ambigüedad. Se conserva el modo fijo, sin inventar un modelo
paralelo ni activar titulares arbitrariamente. Cambio masivo acotado a 100
objetivos por confirmación; se probó diez, no cien. Matriz inicial/final, contratos,
pruebas, mediciones y límites: `docs/clonado-versiones-firmantes.md`.

## Registro de fase — Oficios y texto enriquecido (5 de octubre de 2026)

Base local/remota verificada `fd3b13fd046717003a5510c08935facf0df347a4`.
Trabajo inicialmente local sobre develop; publicado posteriormente por autorización
hasta `ec5880c7e4e4415f9cf96da364257b70b8596093`, sin cambios a main.

Se añadió `/Plantillas/Oficios`, modalidad explícita `editorMode: oficio-v1` del
DesignJson, sin migración. Quill 2.0.3 local (BSD-3-Clause), párrafos/formatos,
listas, justificado, enlaces HTTP(S), spacing en pt, variables libres/canónicas,
borrador/JSON, versiones/publicación y preview sin emisión. Membrete/logo privado,
destinatario/asunto/cierre, firma/sello institucional, pie/QR, papel/orientación y
márgenes reutilizan servicios existentes. Sin modificar el editor visual histórico.

DOM/paginación compartidos con el mismo Chromium/IDocumentPdfRenderer server-side;
PDF textual nativo multipágina y links clicables, datos/folio/QR/firma canónicos,
SHA/inmutabilidad/idempotencia/worker/lifecycle conservados. Validación Delta cerrada
server-side, sin HTML canónico/embeds arbitrarios; requests red/file bloqueados,
sandbox, fuentes verificadas, concurrencia/timeout existentes. Hasta 60 páginas,
100000 caracteres de cuerpo; tablas e imágenes libres siguen en el editor visual.

QA aislado: tres emisiones de 1/2/5 páginas, lote background de cinco y dos sucesores;
10 QR físicos/firmas/SHA tras reinicio. Once casos sintéticos incluyen 20 páginas y
500/2000/5000 palabras. 41 checks de renderer Oficios, 33 de integración repetida,
156 de persistencia, renderer compartido 29 y regresión principal 65/14 pantallas.
17 páginas preview/PDF revisadas sin OCR; tres muestras visuales históricas idénticas.
Principal 65 documentos/99 recursos y QA previa 1211/1220 intactos. Build 0/0, EF sin
diferencias, ninguna migración nueva; emisiones y evidencias fuera de la base/repo principal.

Importante: auditoría frontend encontró un aviso Quill de HTML export y tres en el
mínimo declarado de lodash-es. Formats afectados excluidos, serializer clipboard
propio, Delta estricto y alcance inspeccionado; **no se declara cero vulnerabilidades
ni un parche upstream**. Bundle transitivo sin SBOM resuelto, browser reproducible,
Linux/fuentes y viudas/huérfanas completos siguen pendientes. NuGet no reporta
vulnerabilidades. QA usa Chrome vía User Secrets, sin hardcodear path ni distribuirlo.
Detalles, matriz inicial/final, métricas/limitaciones: `docs/editor-oficios.md`.

## Registro de fase — cierre del editor visual (2 de octubre de 2026)

Base inicial local/remota verificada `2ed61f70c59051eaafe0133fb7303b6392bb0609`;
exportaciones ya publicadas por autorización anterior. Esta nueva fase queda
fue publicada posteriormente por autorización hasta
`fd3b13fd046717003a5510c08935facf0df347a4`, sin cambios a main.

Se conservó el editor avanzado: no reescritura de capas, selección, grupos,
firmantes, QR ni historial. Se añadieron Oficio **216 × 340 mm** (no Legal),
personalizado en mm, orientación no destructiva, aviso fuera de hoja, grid
configurable/snap independiente y controles tipográficos agrupados. AutoFit
con mínimo/base, wrap y centro dentro de caja comparte módulo entre editor,
preview y el Chromium oficial. JSON opt-in, sin migración ni cambios masivos
a diseños anteriores. Variables y PDF siguen siendo canónicos del servidor.

QA aislada: siete papeles/orientaciones con MediaBox/QR y cinco nombres en
lote background. Guardado/reapertura API y 73 checks tras reinicio; cinco
cajas de nombre coinciden pixel a pixel con sus PDF oficiales. Tres diseños
antiguos rasterizados idénticos; baseline principal **65 documentos/99
recursos** y baseline QA **1199/1201** preservados. Regresión: 65 checks/14
pantallas/editor, roles, exports, PDF, QR/manual, health/diagnóstico. Renderer:
concurrencia, caída/recuperación y errores controlados. Build 0 errores/0
advertencias, JS correcto y EF sin diferencias. Fallos TCP MySQL 10013 se
repitieron hasta obtener resultado capturado; no se alteró seguridad local.

Se corrigieron redondeo metadata decimal(10,2)/JSON físico y un falso
positivo `/JS` en PNG comprimido: PDFsharp existente inspecciona objetos
reales y conserva rechazo de contenido activo. Nuevos textos tienen fallback
de fuentes explícito; históricos no se sustituyen silenciosamente. No se
añadieron librerías ni fuentes. Chrome local sigue en User Secrets; Linux y
browser reproducible permanecen pendientes, instalación reproducible pausada.
Matriz inicial/final, rangos, mediciones, evidencias y límites:
`docs/editor-plantillas.md`. En esa fase no se implementó editor Word/Oficios;
la modalidad Oficios se incorpora en la nueva fase local descrita arriba. Sin móvil/despliegue.

## Registro de fase — exportaciones y descargas (1 de octubre de 2026)

Base inicial y origin/develop verificados:
`ea7eb52802fbd5a2e0ebce7369efcc1e9c61b014` (Buscador/Dashboard ya publicados
por autorización anterior). Esta fase fue publicada posteriormente hasta
`2ed61f70c59051eaafe0133fb7303b6392bb0609`; el cierre del editor y la fase Oficios
se registran arriba. Sin cambios a main.

PDF individual oficial conservado; ZIP incremental de PDFs, combinado desde
páginas históricas, listado CSV UTF-8, reporte XLSX ClosedXML y PNG/JPG a 150
DPI rasterizados desde el PDF oficial. API autorizada, dueño del lote intacto,
temporales privados eliminables, SHA verificado, límites/rate/concurrencia,
auditoría y UI que distingue oficial/derivado/parcial. PDFsharp 6.2.4 MIT y
PDF.js 5.4.624 Apache-2.0 locales; ninguna migración ni emisión nueva.

QA reutiliza lotes existentes de 10/100/1000 en BD/Storage aislados: combinado
1000 páginas, ZIP 1000 entradas/hash, CSV/XLSX 1000 filas/folios; lotes cancelado
y con errores, roles/404 ajeno, timeout/Chromium caído, interrupción y cleanup,
integridad 409/404 sobre copia privada. 31 QR físicos y comparación visual,
Excel nativo/programático, regresión de 65 comprobaciones/14 pantallas/editor.
65 documentos/99 recursos principales y 1199/1201 QA intactos. Build cero
errores/advertencias, EF sin diferencias. Memoria combinada acotada, no
streaming puro; browser reproducible/Linux y simulación física de disco lleno
pendientes. Detalle/matriz/mediciones: `docs/exportaciones-descargas.md`.

Arquitectura vigente: Web ASP.NET Core MVC (.NET 8) y API .NET 10; PDF oficial
Chromium/Fabric/jsPDF server-side. Las decisiones iniciales de stack que
aparecen más abajo son registro histórico, no reemplazan este estado actual.

## Registro de fase — lotes persistentes (29 de septiembre de 2026)

Base inicial `64f5d9c9d719926045d96cb2b55854b724e2e706`.
La generación masiva evoluciona a un BackgroundService con cola en MySQL,
reservas por fila, recuperación, pausas/cancelación/reintentos, PDF oficial
server-side y UI paginada. Soporta XLSX y XLS BIFF real; CSV queda deseable
pendiente. Límite por defecto: 2,000 filas, configurable y acotado.
Detalle y matriz de evidencia en `docs/generacion-masiva-background.md`.
La prueba de volumen usa BD/Storage/keys QA separados, no `sistema_documentos`.
Pruebas capturadas: 10/50/100/1,000 documentos, XLSX/XLS real, cierre de pestaña,
Web detenido, API interrumpida y recuperada, pausa/cancelación, dos lotes/réplicas,
errores y reintentos. Lote 1,000: 31 min 14 s, 32.01 docs/min, cero duplicados;
1,000 PDF/SHA/ZIP verificados y 20 QR físicos públicos. Históricos: 65 documentos
y 99 recursos intactos. Build 0 errores/0 advertencias. CSV deseable pendiente;
no se declara benchmark de producción ni lote mayor de 1,000 probado.
Esta fase fue publicada por autorización posterior hasta `3d2cfb98...`.
Instalación reproducible sigue pausada; no se inicia despliegue.

## 1. Stack confirmado

Se decidió utilizar:

- Backend/API: C# con ASP.NET Core Web API.
- Framework del proyecto: .NET 10.0 LTS.
- ORM: Entity Framework Core.
- Base de datos: MySQL Server.
- Administración de base de datos: MySQL Workbench.
- Frontend web: React + Vite + TypeScript.
- Editor visual: Fabric.js.
- Aplicación móvil: React Native + Expo + TypeScript.
- Excel: ClosedXML.
- PDF: QuestPDF.
- QR: QRCoder.

La descripción completa del stack se encuentra en `docs/STACK.md`.

## 2. Creación inicial del backend en Visual Studio

Se creó un proyecto ASP.NET Core Web API con el nombre:

```text
SistemaDocumentos.Api
```

Configuración seleccionada al crear el proyecto:

- Framework: `.NET 10.0 (Compatibilidad a largo plazo)`.
- Autenticación: Ninguno por el momento.
- HTTPS: habilitado.
- Compatibilidad con contenedores: deshabilitada inicialmente.
- OpenAPI: habilitado.
- Instrucciones de nivel superior: habilitadas (no se marcó la opción para desactivarlas).
- Controladores: habilitados.
- Aspire: deshabilitado.

En esta fase inicial no se configuró autenticación. Posteriormente se integró ASP.NET Core Identity con cookies y autorización por roles; no se añadió JWT.

## 3. Primera ejecución de la API

Se ejecutó el proyecto desde Visual Studio y se instaló/confió en el certificado HTTPS de desarrollo de ASP.NET Core para `localhost`.

La aplicación inició correctamente en el entorno Development y quedó escuchando localmente en:

```text
https://localhost:7005
http://localhost:5139
```

Estos puertos corresponden al entorno local actual y pueden ser diferentes en las computadoras de otros integrantes.

La especificación OpenAPI se comprobó correctamente mediante:

```text
https://localhost:7005/openapi/v1.json
```

Por el momento no se agregó Swagger UI. OpenAPI funciona correctamente y la interfaz visual podrá incorporarse posteriormente si resulta necesaria.

## 4. Configuración inicial de MySQL

En MySQL Workbench se configuró una conexión local con los siguientes parámetros generales:

```text
Hostname: 127.0.0.1
Port: 3306
Username: root
```

Cada integrante debe utilizar su propia contraseña local de MySQL. Las contraseñas NO deben agregarse a GitHub.

Se creó la base de datos principal mediante:

```sql
CREATE DATABASE sistema_documentos
CHARACTER SET utf8mb4
COLLATE utf8mb4_unicode_ci;
```

Se verificó su creación mediante:

```sql
SHOW DATABASES;
```

La base `sistema_documentos` fue creada correctamente. En este punto todavía no se han creado las tablas del sistema.

## 5. Entity Framework Core y proveedor MySQL

Para mantener compatibilidad entre Entity Framework Core y el proveedor de MySQL, se instalaron las siguientes versiones en `SistemaDocumentos.Api`:

```text
Pomelo.EntityFrameworkCore.MySql       9.0.0
Microsoft.EntityFrameworkCore.Design   9.0.0
Microsoft.EntityFrameworkCore.Tools    9.0.0
Microsoft.AspNetCore.Identity.EntityFrameworkCore 9.0.0
```

Aunque la aplicación utiliza .NET 10, los paquetes relacionados con Entity Framework se mantienen actualmente en la familia 9.0 para alinearlos con `Pomelo.EntityFrameworkCore.MySql 9.0.0`.

No se deben actualizar individualmente estos paquetes a EF Core 10 sin verificar primero la compatibilidad del proveedor de MySQL.

## 6. Estado de la configuración inicial

Hasta este punto está completado:

- [x] Definición del stack tecnológico.
- [x] Creación del proyecto ASP.NET Core Web API.
- [x] Configuración del proyecto en .NET 10 LTS.
- [x] Primera compilación y ejecución correcta.
- [x] Certificado HTTPS local configurado.
- [x] OpenAPI funcionando.
- [x] MySQL Server accesible desde MySQL Workbench.
- [x] Base `sistema_documentos` creada.
- [x] Pomelo para MySQL instalado.
- [x] Entity Framework Core Design instalado.
- [x] Entity Framework Core Tools instalado.
- [x] Configurar cadena de conexión de forma segura mediante User Secrets.
- [x] Crear y registrar `ApplicationDbContext`.
- [x] Crear la entidad inicial `ApplicationUser` con ASP.NET Core Identity.
- [x] Crear la primera migración de Entity Framework (`InitialIdentity`).
- [x] Aplicar la migración a MySQL.
- [x] Comprobar comunicación API -> MySQL.
- [x] Implementar autenticación y roles mediante ASP.NET Core Identity (fase QR/seguridad integrada en `develop`).

## 7. Esquema inicial de identidad

La API ahora usa ASP.NET Core Identity como base para usuarios y roles. La migración `InitialIdentity` creó las tablas estándar de Identity en `sistema_documentos`, incluidas `AspNetUsers`, `AspNetRoles`, sus relaciones, claims, tokens y el historial de migraciones.

El código fuente de la API se integra en el monorepo en:

```text
backend/SistemaDocumentos.Api/
```

Las contraseñas de MySQL siguen siendo locales: se cargan desde User Secrets y nunca se incluyen en el repositorio.

## 8. Autenticación aplicada en la fase QR/seguridad

Se reutilizó ASP.NET Core Identity y sus tablas existentes. La API y la Web comparten una cookie de aplicación protegida; se implementó acceso y cierre de sesión, y políticas para `Administrador`, `Diseñador`, `Emisor` y `Consulta`. No se añadió JWT ni un segundo sistema de usuarios. Las cuentas de prueba se crean únicamente en `Development` desde User Secrets locales. El aprovisionamiento y la configuración de cookies entre hosts para un despliegue real siguen pendientes.

## 9. Importante para el equipo

No subir al repositorio:

- Contraseñas de MySQL.
- Tokens JWT.
- Secretos de desarrollo.
- Archivos `.env` con credenciales.
- Cualquier llave o credencial personal.

Los valores sensibles se configurarán mediante mecanismos locales/seguros y se documentarán utilizando ejemplos sin credenciales reales.

## 10. Avance de la interfaz web `SistemaDocumentos.Web`

Se creó y revisó la interfaz administrativa antes de iniciar la integración con la API y MySQL. El trabajo se encuentra en la rama:

```text
feature/web-ui-review
```

La interfaz conserva un estilo institucional uniforme e incluye las siguientes pantallas:

- **Dashboard:** tarjetas de resumen, actividad reciente, últimos documentos, accesos rápidos y distribución de documentos por estado.
- **Documentos:** el prototipo inicial usaba datos simulados; desde septiembre de 2026 lista y genera documentos reales mediante la API y MySQL.
- **Usuarios:** tabla de usuarios simulados, estados, acciones visuales y modal de registro.
- **Validación QR:** la interfaz inicial simulada evolucionó a consulta pública real por token QR o código manual, con auditoría en MySQL.
- **Configuración:** pantalla inicial de preferencias institucionales, notificaciones y seguridad.

También se mejoraron elementos compartidos:

- Sidebar con opción activa según la pantalla y navegación móvil desplegable.
- Topbar y botones con etiquetas accesibles.
- Ajustes responsive para tablas, filtros, panel de QR, tarjetas y modales.
- Estados visuales diferenciados para documentos vigentes, vencidos, cancelados y usuarios inactivos.

### Alcance actual de la web

Este apartado describe el alcance inicial de la Web. El editor, la generación de documentos y la validación pública ya consultan datos reales mediante la API y MySQL. Desde la fase 19, Usuarios también administra cuentas reales de Identity y Auditoría consulta MySQL. Dashboard y Configuración todavía conservan datos o acciones simuladas donde no existe integración real.

### Preparación para la integración real

Antes de conectar la interfaz, se necesitan contratos y endpoints para:

1. Resumen del dashboard, actividad reciente y últimos documentos.
2. Consulta, registro, estados, descarga y código QR de documentos.
3. Consulta, alta, roles, estado y restablecimiento de contraseña de usuarios.
4. Validación de documentos por folio o código QR.
5. Preferencias institucionales y notificaciones.

La integración deberá incluir autenticación, autorización por roles, validación de datos, manejo de errores y paginación/filtros en las listas.

## 11. Unificación del editor y recuperación de la plantilla avanzada

El 8 de septiembre de 2026 se comparó el repositorio oficial con las copias sueltas que se utilizaban desde Visual Studio. Se confirmó que el repositorio contiene el editor y la API más recientes, mientras que el único avance exclusivo de la copia suelta era un diseño guardado en `localStorage`.

El diseño se respaldó fuera de Git, se adaptó únicamente para añadir las dimensiones físicas requeridas por la API y se importó a MySQL como `Plantilla avanzada`. Se crearon y probaron dos versiones independientes sin modificar la plantilla de integración que ya existía.

También se agregó `SistemaDocumentos.slnx` en la raíz del repositorio para abrir la API y la Web oficiales en una sola solución. El procedimiento, las rutas de respaldo, las diferencias encontradas y las pruebas se documentan en `docs/unificacion-editor-2026-09-08.md`.

## 12. Editor de plantillas y generación documental (etapa funcional actual)

**Editor de plantillas: funcional para la etapa actual.** Permite diseñar visualmente una hoja Carta o A4, orientar el papel, insertar texto y variables dinámicas, imágenes, firmas, sellos, códigos QR, figuras y tablas. Incluye capas, orden, bloqueo y visibilidad, selección múltiple, agrupación, alineación, snapping, zoom, deshacer/rehacer, vista previa y exportación PDF. Los diseños se guardan por la API en MySQL y archivos JSON de `App_Data`, con versiones independientes y publicación de versiones.

El módulo Documentos ya genera documentos reales desde versiones publicadas y activas. Captura variables, asigna folio y código de validación únicos, sustituye datos en el diseño y almacena el PDF y los datos de emisión en MySQL y `App_Data`. Véase `docs/generacion-documentos.md` para el flujo, la migración y las pruebas.

Quedan como módulos posteriores:

- Endurecimiento y despliegue público definitivo de la validación QR.
- Ampliaciones del ciclo de vida documental; cancelación, revocación y reemisión individual ya implementadas localmente (véase sección 17).
- Firmas documentales avanzadas.
- Ampliación de lotes Excel más allá de la etapa local de 100 filas y renderizado sin depender de una pestaña abierta (véase sección 15).
- Despliegue y almacenamiento compartido.

La UI y la API actuales son una etapa funcional local, no un despliegue público. No se deben subir `App_Data`, respaldos SQL/ZIP ni User Secrets.

## 13. Validación pública

La fase iniciada en `feature/validacion-documentos`, ahora integrada en `develop`, añade consulta anónima por token QR o código, resultado institucional de solo lectura, auditoría de intentos en MySQL y límites de solicitudes. Véase `docs/validacion-publica.md` para endpoints, migración, pruebas y límites de despliegue.

## 14. Ciclo QR y autorización administrativa

En `feature/validacion-qr-seguridad` se creó y publicó localmente una plantilla de prueba con texto, `{{NOMBRE}}`, `{{FOLIO}}` y QR dinámico. El documento de Carlos Hernández se generó desde esa versión; su PDF Carta vertical contiene un QR que se decodificó a la URL pública exacta y devuelve «Documento válido» sin iniciar sesión. Los PDF históricos de Elena García y Miguel Santos no se modificaron.

La API exige Identity para plantillas, documentos, catálogos, PDFs administrativos por ID y OpenAPI; las únicas rutas anónimas funcionales son inicio de sesión y validación por token/código. La Web tiene acceso/cierre de sesión y muestra navegación según rol. Se verificaron los permisos de los cuatro roles y la auditoría de consultas. No se creó migración nueva para roles, pues las tablas de Identity ya existían. La documentación técnica, matriz de permisos, pruebas y riesgos están en `docs/validacion-qr-seguridad.md`.

La prueba final se hizo en la Web con una sesión real `Emisor`: produjo una sola emisión adicional desde la plantilla QR publicada (`CONSTANCIA-2026-000006`), con `Documento`, datos, emisión y PDF persistidos. El QR del PDF fue leído por dos decodificadores y validó sin sesión antes y después de reiniciar API/Web; el código manual y la auditoría también persistieron. `localhost` solo sirve desde la misma computadora, no desde un teléfono; `Documentos:PublicBaseUrl` queda configurable para una IP LAN o dominio HTTPS posterior. El nombre «Institución por configurar» pertenece a una versión institucional compartida, no a un seed exclusivo de Development, y no se modificó retroactivamente.

El código de `feature/validacion-qr-seguridad` se integró en `develop` mediante merge; no se mezcló con `main`. Las cuentas, plantillas, emisiones y respaldos de prueba permanecen solo en la laptop: `App_Data`, User Secrets y respaldos no forman parte del repositorio.

## 15. Generación masiva desde Excel — integrada en develop

En `feature/generacion-masiva-excel` se implementó `/Documentos/Masiva`: carga `.xlsx`, selección de hoja/publicación, mapeo sugerido y manual, preview, validación por tipo y confirmación explícita de filas válidas. Admite hasta 100 filas por hoja y 5 MB. Usa ClosedXML 0.105.1 (MIT).

La API conserva `Lote`/`LoteDetalle` mediante la migración local `20260918133021_AddLotesExcel`. Un procesamiento híbrido reutiliza el renderizador PDF individual en el navegador y el núcleo transaccional de emisión en servidor. Incluye folio/QR por documento, idempotencia, progreso, pausa/reanudación, errores por fila, recuperación después de reiniciar y ZIP autorizado. Requiere Administrador o Emisor; no abre accesos administrativos anónimos.

Se probaron lotes de 5, 25 y 100 documentos, un archivo con tres filas inválidas y una válida, solicitudes concurrentes, reinicio, generación individual, QR, PDF, móvil y permisos. El lote de 100 terminó con 100 éxitos, sin fallos, en aproximadamente 74 segundos. Los datos QA de volumen se respaldaron y retiraron; permanecen seis muestras y los documentos anteriores intactos.

El 21 de septiembre de 2026 se integró la fase en `develop` mediante merge normal, sin conflictos, para su publicación expresamente autorizada. La solución compiló con 0 errores y 0 advertencias; migraciones al día. Se repitieron pruebas de acceso, mapeo/preview, idempotencia y autorización sin emitir documentos adicionales. El código queda integrado, pero la ejecución y los datos siguen locales: no es un despliegue ni un servicio de generación desatendido; hay que mantener abierta la pestaña o reanudar después. Arquitectura, límites, pruebas, seguridad, respaldos y pendientes: `docs/generacion-masiva-excel.md`.

---

## 16. Firmantes institucionales — integrada en develop

El 21 de septiembre de 2026 se implementó en `feature/firmantes-documentos` el catálogo administrativo `/Firmantes`, identidad personal histórica, nombramientos con cargo/institución/vigencia, versiones de firma/sello, activación y reemplazo hacia futuro. Reutiliza los conceptos Persona, PersonaVersion, Firmante, Firma, DocumentoFirma y Bitacora del modelo 3FN, además de InstitucionVersion y Recurso existentes. La migración local `20260921143850_AddFirmantesInstitucionales` crea siete tablas sin modificar destructivamente Identity ni datos anteriores.

El editor distingue imágenes decorativas de espacios institucionales `data.kind = "firmante"`. Cada publicación fija una versión exacta de firma; para cambiarla se publica otra versión de plantilla. La generación individual y Excel comparten la resolución y el registro transaccional de DocumentoFirma. Cambiar persona/imagen no modifica documentos históricos. Es firma visual controlada, **no firma electrónica avanzada ni criptográfica**.

Se probaron dos documentos individuales con firma antigua/nueva y un lote de cinco; sus PDF y QR se revisaron visualmente y se decodificaron. El PDF anterior conservó el mismo SHA-256 y los diez PDF preexistentes coincidieron con el respaldo. Pasaron las pruebas de permisos 401/403, errores sin documentos parciales, persistencia tras reinicio, editor/JSON, generación individual sin firma, Excel, ZIP e idempotencia. Solución compilada con 0 errores y 0 advertencias; migraciones aplicadas y modelo sin cambios pendientes.

La administración/originales se restringen a Administrador; Diseñador y Emisor consultan opciones mínimas. Las firmas no son públicas ni se incluyen en el DTO de validación anónima. Firmas y evidencias permanecen en App_Data y carpetas locales fuera de Git. La institución definitiva y la selección dinámica por cargo siguen pendientes; la vista previa del editor muestra el marcador, mientras la firma real se resuelve al emitir. Véase `docs/firmantes-documentos.md` para modelo, endpoints, seguridad, pruebas y límites del renderizado cliente.

El 21 de septiembre de 2026 se integró la fase mediante merge normal en `develop`, sin conflictos, con autorización expresa para publicar develop y retirar las ramas de trabajo ya integradas. Se comprobó individualmente que las puntas de las 15 ramas feature locales y las 4 remotas eran alcanzables desde develop; no fue necesario integrar código antiguo adicional. El punto `backup/develop-pre-unificar-20260908` se conserva mediante el tag local `backup-develop-pre-unificar-20260908`. No se modifica main ni se publican tags o datos locales.

Antes de publicar se repitieron compilación (0 errores/advertencias), estado de migraciones, login/logout, navegación, editor/JSON, lectura individual/PDF, historial de firmantes, códigos públicos, lotes/ZIP y reintentos idempotentes usando los documentos existentes, sin nuevas emisiones. Se corrigió únicamente una espera del smoke automatizado para abrir el historial después de que termine la carga de miniaturas. Los diez PDF anteriores siguen coincidiendo con el respaldo y App_Data, secretos y evidencias permanecen fuera de Git.

---

## 17. Ciclo de vida documental — implementado localmente en develop

El 22 de septiembre de 2026 se implementaron cancelación, revocación, historial y reemisión individual/sustitución, directamente sobre `develop` y sin publicar. La lógica de estados es compartida por administración, QR y código manual. Solo Administrador puede invalidar/reemitir; no se permite reactivar ni cancelar/revocar vencidos sin una regla futura aprobada.

La migración local `20260923031910_AddCicloVidaDocumentos` añade DocumentoEstadoHistorial, DocumentoRelacion y ReemisionSolicitud; generaliza la cancelación conceptual sin crear duplicados y conserva Bitacora. Se hicieron respaldos SQL y App_Data antes de migrar. Una sustitución confirma nuevo documento + relación + cancelación del original en la misma transacción; preparaciones y confirmaciones son recuperables e idempotentes. Las firmas se resuelven nuevamente, sin modificar firmas ni PDF históricos.

Se probaron cancelación, revocación concurrente, reemisión con firmante actualizado, sustitución fallida/exitosa, duplicados, recarga y reinicio real; permisos 401/403/409, QR y código idénticos, historial privado y público, modales en escritorio/móvil. Los cuatro SHA de documentos QA originales no cambiaron; los 18 PDF previos coinciden con el respaldo y el ZIP conserva sus cinco PDF históricos. Solo hubo tres nuevas emisiones QA, sin repetir volumen. Editor, publicación, firmantes, Excel/ZIP, login/roles y pantallas anteriores pasaron regresión; compilación sin errores/advertencias y migraciones al día.

No se implementó cancelación masiva, firma criptográfica/e.firma ni despliegue. Persisten las limitaciones de renderizado cliente, recuperación ante apagado abrupto, localhost e institución definitiva pendiente. Reglas, endpoints, evidencias, hashes y límites: `docs/ciclo-vida-documentos.md`. El trabajo termina con commits locales sobre develop, sin cambios en main; el push queda pendiente de autorización.

El 28 de septiembre se cerró la verificación pendiente de recuperación tras reiniciar y carga/mapeo/preview de Excel sin nuevas emisiones. Se confirmó la expiración de la preparación QA anterior (409 correcto), se corrigió la referencia del manifiesto usada por el script y se repitieron las 64 comprobaciones de ciclo de vida, los hashes/QR, compilación y migraciones. Todo permanece exclusivamente local.

---

## 18. Instituciones, tipos documentales y folios — implementación local en develop

El 28 de septiembre de 2026 se partió de `f9eec848152fd2f0c5b667288bfee640d5fc4d94`, sincronizado con origin/develop (incluye la publicación autorizada del ciclo de vida anterior). Esta nueva fase permanece **local**, sin push, PR ni cambios en main.

Se añadieron `/Instituciones` y `/TiposDocumento` para Administrador: creación, búsqueda, estado, historial y edición mediante versiones; logos PNG con Recurso, controles de integridad y archivos privados en App_Data. Institucion conserva identidad estable e InstitucionVersion conserva datos históricos; TipoDocumento se asocia a una institución y TipoDocumentoVersion concentra nombre/descripcion/prefijo/formato. PublicacionPlantilla congela la configuración del tipo junto a su versión institucional. La institución histórica «Institución por configurar» no se renombró.

Folios controlados `{PREFIJO}-{AAAA}-{CONSECUTIVO:N}` con N de 1 a 12; secuencia atómica por `(TipoDocumentoId, Anio)`, sin reinicios ni folios repetidos. Cambiar prefijo requiere nueva publicación para aplicarse y conserva el contador. Desactivar institución/tipo impide nuevas publicaciones y confirmaciones, sin cambiar documentos ni QR históricos. El editor filtra tipos por institución, conserva la selección de origen y añade variables automáticas INSTITUCION, SIGLAS_INSTITUCION y TIPO_DOCUMENTO. Individual, Excel y reemisión reutilizan el mismo dominio; los firmantes viejos no se reasignan.

La migración local `20260928192613_AddInstitucionesTiposDocumentoConfig` copia datos antes de retirar columnas versionadas, mantiene Identity/documentos/folios y exige respaldo conjunto para revertirse. Se respaldaron MySQL + App_Data fuera del repo antes de aplicar. El `.mwb` original se conserva como referencia; las migraciones contienen el esquema efectivo actualizado.

Se verificaron institución v1/v2/logo v3, prefijo CQA→CQAN, contador RQA independiente, emisiones simultáneas, 5 filas Excel/ZIP, reemisión, bloqueos por inactividad, permisos/errores, auditoría y reinicio. Se generaron 15 muestras QA; sus 15 QR se decodificaron y validaron. Los 21 PDF anteriores coinciden byte por byte con el respaldo. Pasaron 137 comprobaciones de seguridad de catálogos, 57 de persistencia/UI, 64 de ciclo de vida, 83 de firmantes, 56 de lotes y regresión del editor; compilación con 0 errores/advertencias, migraciones aplicadas y modelo EF sin cambios pendientes.

Pendiente expresamente: logo institucional semántico dentro del editor (no se mezcló con imágenes decorativas), institución definitiva, despliegue HTTPS/almacenamiento compartido y las demás fases no autorizadas. Documentación completa, modelo, endpoints, folios QA y límites: `docs/instituciones-tipos-documento.md`. Respaldos, PDF, PNG QA, Excel, capturas y User Secrets permanecen fuera de Git.

---

## 19. Usuarios, roles, seguridad de cuentas y auditoría central — local en develop

El 28 de septiembre de 2026 se partió de `0ba8d0c349a3b5bf1039d3d0b1edc3de9a91d4f8`, limpio y sincronizado con origin/develop tras el push autorizado de Instituciones/Tipos/Folios. Esta fase posterior permanece **solo local**, sin push, PR, ramas nuevas ni cambios en main.

`/Usuarios` sustituye la maqueta: listado/filtros/detalle, creación Identity, rol principal entre los cuatro existentes, activación/desactivación, último acceso y restablecimiento controlado. Contraseña temporal criptográfica de una sola visualización; cambio obligatorio antes de acceder a funciones privadas y cambio propio en `/Cuenta/CambiarPassword`. Password mínimo 12 con complejidad, lockout estándar, verificación de SecurityStamp/estado en cada solicitud y revocación de sesiones tras reset/cambio de rol/desactivación. Último Admin protegido (409), confirmación explícita y concurrencia 200/409. No se vinculan cuentas con Persona/Firmante ni se borran usuarios históricos.

`/Auditoria`, solo Admin, combina Bitacora, emisiones, publicaciones y Validacion sin duplicarlos. Filtros/paginación 25/50/100 en servidor, fechas UTC, corte temporal, detalle sanitizado y snapshot prospectivo del identificador del actor. No devuelve secretos ni permite editar/borrar eventos. Policies nuevas CanManageUsers/CanViewAudit; permisos de los módulos previos se conservan. El seed Development deja de reponer roles de cuentas existentes al reiniciar.

Migración local `20260929014247_AddUsuariosAdministracionAuditoria`: cuatro propiedades administrativas de ApplicationUser y campos/índices de Bitacora; respaldos SQL + App_Data externos antes de aplicar. Los 36 PDF anteriores coinciden con el respaldo. Una única emisión QA nueva: `CQAN-2026-000019`, con PDF y consulta pública conservados después del reinicio; no se repitió volumen.

Pasaron 177 controles iniciales de cuentas (175 en repetición sin emitir), 22 de cierre/persistencia/UI, 64 de ciclo de vida, 57 de catálogos, 56 de lotes, recuperación de reemisión/Excel preview, editor completo y 56 pruebas aisladas de estados/folios/Excel. Modales y tablas revisados en escritorio/móvil, sin errores JS. Solución completa con 0 errores/0 advertencias, migraciones aplicadas y modelo sin diferencias pendientes.

Arquitectura, endpoints, matriz de permisos, privacidad, resultados, respaldos y limitaciones: `docs/usuarios-roles-auditoria.md`. No se implementó email/MFA/SSO, despliegue ni exportación/purga de auditoría. Se esperan revisión y autorización antes de publicar o comenzar otra fase.

---

## 20. Preparación para producción, seguridad y observabilidad — local en develop

El 29 de septiembre de 2026 se inició desde `4db55c848c76a015764fff959ce9796ed66bbb2e`, limpio y sincronizado con origin/develop tras el push autorizado de Usuarios/Roles/Auditoría. Esta fase se mantiene solo local, sin ramas nuevas, push, PR, cambios en main o despliegue.

Development/Production separados, configuración crítica validada, URLs sin fallback local fuera de Development, Options por responsabilidad, cookies Secure/HttpOnly/Lax, expiración, claves persistentes externas con Dpapi/certificado, proxy allowlist y CORS explícito. Fallback de autenticación protege nuevas superficies por defecto; permisos existentes, antiforgery MVC y cabecera API se conservan. Headers compatibles, errores seguros/correlación y logs JSON sanitizados sin request paths/scopes con tokens.

Health live/ready, comprobación MySQL/migraciones/storage/claves y Configuración/Diagnóstico real solo Administrador, sin modificar appsettings ni aplicar migraciones. Raíz de recursos única, límites coherentes, controles de traversal/enlaces y hashes de PDF al descargar; imágenes nuevas incrustadas sin URLs externas/SVG, temporales propios con limpieza acotada. Identity/EF se actualizaron por parche a 9.0.20, OpenAPI a 10.0.12, herramienta EF local fijada, sin migración ni cambio de frameworks.

Recepción PDF reforzada: MIME/Base64/tamaño, sobre mínimo jsPDF, dimensiones, expiración/actor/publicación/firmantes y transacción. Folio en metadata informativa. Una prueba de bytes manipulados demuestra que estos controles no verifican correspondencia visual; se recomienda worker Chromium/Fabric server-side para siguiente fase autorizada. API sigue net10.0 y Web net8.0; runtimes/plan de soporte y licencias deben revisarse antes del despliegue.

Backup SQL + recursos + claves y restauración aislada de 37 documentos/63 recursos; Identity/PDF/QR/auditoría recuperados. Única emisión QA nueva `CQAN-2026-000020` (38 documentos al final); recursos históricos idénticos. Pruebas de PDF inválido sin registros parciales, configuración/ACL/storage/DB/proxy/429, HTTPS local compartido, roles/CSRF, editor, Excel/ZIP y ciclo de vida tras reinicio; compilación 0 errores/advertencias y modelo/migraciones al día. La caída de DB se simuló de forma controlada; Windows denegó detener MySQL80 real, que sigue activo. No se afirma completada esa prueba literal de stop/start.

Documentación operativa, inventario/IDOR, renderer/licencias, resultados y límites: `docs/preparacion-produccion-seguridad.md`; requisitos de instalación: `docs/despliegue-checklist.md`. Pendientes antes de producción real: bootstrap Admin, infraestructura HTTPS/proxy/permisos, parches/soporte, logs/backups operativos, CSP completa, stop/start MySQL con permisos y garantía server-side del PDF. Se espera revisión; no se inicia otra fase.

---

## 21. PDF oficial server-side — implementado y validado localmente

La fase anterior de Preparación para Producción fue publicada explícitamente en origin/develop hasta `64e5f6a29065024a29e2b243a1b75fa8156bf07f`. Esta fase posterior permanece exclusivamente local en develop, sin ramas feature, push ni cambios a main.

El navegador dejó de controlar los bytes oficiales. Confirmación individual, lote y reemisión/sustitución reciben únicamente preparación/idempotencia; campos extra PDF/folio/QR/firma/HTML se rechazan. IDocumentPdfRenderer + Microsoft.Playwright .NET 1.63.0 generan en Chromium con Fabric/jsPDF/QR locales y renderer JS compartido. Se releen diseño/recursos privados y se resuelven datos, folio, QR y firmantes en servidor; PDF validado, SHA y persistencia transaccional. Auditoría prospectiva del motor/versión, sin migración nueva ni metadata inventada para históricos.

Browser reutilizable, contextos aislados offline, bloqueo de URLs externas/file/SVG/prototype/tipos/fuentes no permitidas, sandbox activo, concurrencia 2/cola 20/timeout 30 s configurables, cleanup y recuperación. Readiness incluye el motor y Diagnóstico Admin muestra métricas sin paths. Fuentes actuales Arial/Times New Roman; no se copiaron comerciales. Chromium descargado no arrancó en esta laptop; Chrome instalado se configuró explícitamente solo en User Secrets (sin desactivar sandbox ni fallback cliente). Linux/browser de instalación reproducible pendientes del operador.

Pruebas: generación mediante Web sin función PDF cliente, cinco ataques rechazados, plantilla compleja/Carta/A4/ambas orientaciones con comparación visual RMS=0; cinco filas Excel/ZIP, diez confirmaciones concurrentes con folios/QR distintos, capacidad aislada peak 2, reemisión/replay, sustituciones con motor ausente/timeout sin cancelar origen y recuperación tras reinicio, fuentes/SSRF, roles y regresión completa. 29 QR leídos y consultados (27 QA nuevos más dos históricos). Se corrigió un error de origen en la fixture QA y se emitieron cuatro muestras adicionales sin reescribir ninguna emisión.

Respaldo conjunto SQL/App_Data/Data Protection externo antes de cambios. Baseline real: 38 documentos y 64 recursos; todas las filas históricas de Documento/Emisión/Datos/Firmas y los 64 bytes/sha/uri/longitudes permanecen iguales. Total tras QA: 65 documentos; backups y evidencias fuera de Git. Build cero errores/advertencias; nueve migraciones al día, modelo sin diferencias y auditoría NuGet directa/transitiva sin alertas reportadas.

Límites honestos: PDF rasterizado, sin firma criptográfica; preparación/replay individuales en memoria no sobreviven reinicio; lotes siguen orquestados por pestaña abierta y no son desatendidos; locks de BD pueden serializar publicación, semáforo por proceso y reconciliación de finales ante apagado abrupto pendientes. No despliegue ni siguiente fase. Detalles y resultados en `docs/renderizado-pdf-servidor.md`.

---

## 22. Buscador documental + Dashboard/estadísticas reales — publicado

El 1 de octubre de 2026 se publicaron por autorización explícita los tres commits anteriores de lotes background hasta `3d2cfb98ec4f72e4ac70130f1c4f4fdaaee39b02`. Esa fase ya está en origin/develop. A partir de ese SHA se desarrolló esta fase nueva solo localmente sobre develop, sin push nuevo, feature branches, PR ni modificaciones de main.

Actualización: el push posterior autorizado publicó esta fase hasta
`ea7eb52802fbd5a2e0ebce7369efcc1e9c61b014`, confirmado al iniciar Exportaciones.
La fase de Exportaciones descrita al principio permanece local.

`/Documentos/Buscar` consulta MySQL con filtros combinables de persona/folio/curso/evento/año de emisión/firmante/tipo/lote/día o rango UTC/institución/estado. Paginación 25/50/100, orden fecha/folio, aliases configurables de variables libres y referencias históricas; tres SELECT por página, sin cargar recursos/PDF/diseños ni N+1. Detalle/historial/PDF y redirección autorizada a validación reutilizan las políticas vigentes. Administrador/Emisor/Consulta, Diseñador 403 y anónimo 401.

Dashboard sin cifras simuladas: total/constancias/vigentes/vencidos/cancelados/revocados/documentos únicos validados QR, intentos/éxitos QR separados; agrupación SQL por tipo/curso/evento/año/firmante, Top10+Otros y barras nativas. Periodos recalculados en servidor, últimos documentos reales, actividad reducida por rol y cero datos soportados. Constancias por códigos explícitos de tipo, no por nombre; histórico de tipo/institución/firmante conservado. Lecturas consistentes RepeatableRead, sin cache ni librería nueva.

Única migración: `20261001062826_AddConsultaEmisionesIndex`, índice de fecha de EmisionDocumento. Respaldos externos conjuntos SQL/Storage/claves antes de aplicarla. QA reutilizó los 1199 documentos aislados previos (incluido lote de 1000), sin generar otro lote; 94 comprobaciones HTTP/UI, 15 fixtures SQL de aliases/eventos/versiones/fechas/Top10, cero datos y XSS almacenado escapado. Regresión de 65 comprobaciones/14 pantallas/editor, PDF y ZIP existentes, QR/manual y readiness. 65 documentos/99 recursos principales y 1199 documentos/1201 recursos QA siguen idénticos en bytes/hashes/metadatos; 20 QR físicos históricos coinciden. Compilación cero errores/advertencias, EF al día.

Limitaciones: aliases/clasificación configurables requieren decisiones institucionales; no fuzzy/fulltext ni SLA. El listado sencillo de generación se conserva compatible y el buscador paginado es la vía para consultas grandes. Evento positivo probado en fixtures porque el lote canónico no lo contiene. No se retoma instalación reproducible, móvil ni despliegue. Detalles, matriz de requerimientos, permisos y mediciones en `docs/buscador-estadisticas.md`.

Este archivo debe actualizarse conforme avance la configuración técnica para mantener un registro comprensible del estado del proyecto y distinguir fases locales de integradas.
