# Auditoría y unificación de interfaz Web — 12–14 de octubre de 2026

Base: `develop`, `26cfcd8805f092ea5d6f78e5071a425aea3b2ca8`. Trabajo local,
exclusivamente Web y documentación; sin push, ramas nuevas ni modificaciones de API,
Android, Identity, permisos, renderer, BD o migraciones. Los cambios móviles/API
preexistentes se inventariaron fuera de Git para comprobar su conservación por SHA-256.

## Pantallas y componentes

| Pantalla / componente | Antes | Corrección / revisión | Resultado |
| --- | --- | --- | --- |
| Login y cambio de contraseña | Correcta | Labels, foco y viewport estrecho; no se cambió ninguna contraseña | Correcta |
| Dashboard | Correcta; error mencionaba cifras simuladas | Mensaje comprensible, sin cifras retenidas al fallar; API real | Correcta |
| Documentos y nuevo documento | Necesita ajuste | Etiqueta accesible para búsqueda, tabla y modal compartidos | Correcta |
| Detalle/historial y cambio de estado | Necesita ajuste | Espaciado, historial legible y confirmación destructiva identificable | Correcta; no se confirmó ninguna acción |
| Buscador | Correcta; mensaje de red técnico | Estados compartidos, error comprensible, filtros vacíos y recuperación | Correcta |
| Generación masiva y resultados | Necesita ajuste | Badges del lote y filas; tabla, progreso y resultados reales | Correcta; lote existente consultado |
| Plantillas / editor visual | Necesita ajuste | Botones antes blancos sobre blanco; iconografía y acciones según rol | Correcta |
| Historial, nueva plantilla y nueva versión | Necesita ajuste | Modales uniformes; duplicar/restaurar ocultos para roles sin gestión | Correcta; solo consultas |
| Oficios | Correcta | Presentación compartida y vista previa explícitamente no oficial | Correcta |
| Instituciones y tipos de documento | Necesita ajuste | Tablas, formularios, historial, carga/error y límites informativos | Correcta |
| Firmantes y cambio masivo | Necesita ajuste | Encabezados, modal con scroll, badges, error HTTP y carga controlada | Correcta; historial consultado, sin cambios masivos |
| Usuarios | Necesita ajuste | Tabla, carga/error, modal con scroll y acceso rápido preservado | Correcta; no se crearon/restablecieron cuentas |
| Auditoría | Necesita ajuste | Tabla/detalle uniformes; no conservar filas antiguas cuando falla la consulta | Correcta |
| Validación QR / manual | Correcta | Consulta pública anónima válida y código inexistente | Correcta |
| Configuración / diagnóstico | Necesita ajuste | No mostrar límites cero/default como datos reales si API falla; .xlsx/.xls | Correcta |
| Acceso denegado, error y privacidad | Correcta | Consistencia visual y navegación de regreso | Correcta; 403 de denegación esperado |
| Sesión no verificable / API apagada | Sin diseño: texto plano HTTP 503 | Vista institucional, sin permitir acceso ni cambiar el código HTTP | Corregida |
| Sidebar / topbar / accesibilidad básica | Necesita ajuste | Foco, salto al contenido, menú móvil con Escape/Tab y correo largo | Correcta |

Las vistas MVC ya tenían diseño; el mensaje del middleware de sesión no verificable
era texto plano. Los módulos administrativos estaban menos uniformados que
Dashboard/Buscador/editor. Se conserva Bootstrap,
Font Awesome y la identidad visual original; no se agregó una librería.

## Datos e iconografía

- Tres símbolos de acción (`✍`, `◉`, `▦`) sustituidos por Font Awesome, y tres
  flechas Unicode de la interfaz de historial sustituidas por texto. Búsqueda
  Unicode revisada en código Web propio: cero emojis como iconos de interfaz.
- No se encontraron tablas/estadísticas ficticias presentadas como reales en el
  código actual. Se eliminó el mensaje obsoleto sobre cifras simuladas y se impide
  presentar los defaults del diagnóstico como información verificada.
- Se conservaron ejemplos legítimos: «Texto de ejemplo», datos de ejemplo de
  vista previa de Oficios y placeholders. El QR insertable se identifica ahora
  como «QR de ejemplo»; la emisión oficial sigue resolviendo el QR en servidor.
- Las filas QA y «Institución por configurar» existentes en MySQL son datos
  persistidos: no se ocultaron, renombraron ni reemplazaron con datos inventados.
- `interfaz.js` comparte presentación de estados y mensajes de conexión sin
  alterar requests, cookies, antiforgery, contratos ni decisiones de autorización.

## Verificación y límites

- Web `https://localhost:7118`, API `https://localhost:7005`; live/ready HTTP 200
  Healthy con confianza TLS normal, sin desactivar validación.
- 19 pantallas/rutas revisadas; escritorio 1440 px y móvil 390 px. Ocho pantallas
  principales adicionales a 1366 px; tablas desplazan internamente cuando hace falta.
- Modales y detalles reales abiertos; versión visual guardada e historial cargados,
  vista previa visual y de Oficios, resultados de lote existente (cinco filas).
- Filtros sin resultados en Buscador/Usuarios y recuperación. Fallos de conexión
  inducidos solo en el navegador QA en Dashboard, Buscador, Usuarios, Auditoría,
  Instituciones y Firmantes: mensajes comprensibles, sin resultados ficticios.
- Roles Administrador, Diseñador, Emisor y Consulta probados. API Usuarios: 200
  solo Admin / 403 demás / 401 anónimo; Documentos: 403 Diseñador / 200 demás.
  Gestión de plantillas visible solo Admin/Diseñador; la API conserva autoridad.
- Cero excepciones JavaScript en las rutas/interacciones probadas. La página de
  acceso denegado devuelve 403 deliberadamente; no se considera un error de JS.
- API totalmente detenida: página institucional HTTP 503; no se permite acceder
  a datos ni se muestran límites por defecto. Se conservó la política de sesión.
- Compilación completa: cero errores y cero advertencias. Sin migración nueva.

No es una auditoría WCAG completa ni de todos los navegadores. El editor sigue
siendo principalmente de escritorio. No había una versión de Oficios guardada
en la BD principal disponible para esta prueba: se verificó su editor y vista
previa, sin crear una versión para llenar ese vacío. No se repitieron operaciones
destructivas, emisiones, volumen Excel ni cambios de contraseña. Font Awesome
continúa utilizando el CDN ya existente. El depurador de Visual Studio interrumpió
inicialmente una excepción producida durante la consulta del Dashboard; las pruebas
se completaron sin depurador, sin cambiar código API ni ajustes del depurador.

Capturas/evidencia QA permanecen fuera del repositorio. Esta fase no modifica los
PDF/diseños históricos ni publica cambios; los cambios previos Android/API quedan
fuera del commit y pendientes de su propia revisión.

Cierre del 13 de octubre: compilación y navegación HTTPS repetidas tras la
interrupción; inventario previo de 44 archivos y referencia `main` sin cambios.

## Segunda pasada de componentes — 13–14 de octubre de 2026

Continuación local desde `dbc6d3e6078423544a3583120a3de5c9c7e378ba`, sin
modificar la lógica del editor, renderer, API, Android, BD ni `.gitignore`.

### Correcciones comprobadas

- Componente compartido de secciones desplegables: encabezado, chevron Font
  Awesome, foco, borde y espaciado iguales en editor visual, Oficios y Firmantes.
  Se quitaron reglas antiguas que competían con el componente compartido.
- Acciones de recursos, formas, archivo y firmantes con botones uniformes;
  dos columnas cuando el panel tiene espacio y una cuando es estrecho. Variables
  largas ocupan una fila completa; nombres de capas y ayudas permiten envolver texto.
- La acción se llama **Código QR**. Conserva el generador y propiedades actuales;
  la ayuda distingue contenido de diseño y QR oficial resuelto por el servidor.
- Checkboxes y panel de propiedades usan controles compartidos. Importar JSON de
  Oficios tiene un botón diseñado que abre el mismo selector y manejador existentes.
- Desbordamiento horizontal: a `innerWidth = 1350`, el área útil era 1335 px
  por el scrollbar vertical, pero el documento medía 1353 px. La columna implícita
  del grid del editor adoptaba el mínimo del toolbar, mayor que el espacio
  disponible. Se fijó `minmax(0, 1fr)` y se permitió envolver grupos/controles.
  Resultado medido: `scrollWidth = clientWidth = 1335`; editor y Oficios sin
  desbordamiento de página. Se retiró además el `overflow-x: hidden` global
  preexistente: la corrección no depende de ocultar el defecto. Los scrolls internos
  necesarios de tablas/lienzo se conservan.
- En móvil, `flex-basis: 240px` de un campo de la biblioteca se convertía en altura
  al apilarse, dejando un vacío excesivo. Se corrigió su base flexible en el
  breakpoint estrecho. En laptop la barra no deja las ayudas de diseño aisladas.

### Verificación final y evidencia

- Capturas de 1920×1080, 1366×768 y 390×844 revisadas visualmente, incluyendo
  secciones abiertas/cerradas, recursos, variables, propiedades, capas y Oficios.
  Smoke en las otras pantallas: 48 comprobaciones de rutas y seis del editor;
  sin desbordamiento de página. El 403 de Acceso denegado sigue siendo deliberado.
- **Zoom real de Chrome al 125 % confirmado manualmente por el usuario el
  14 de octubre:** Plantillas y Oficios, después de recargar, sin texto cortado,
  controles superpuestos ni scroll horizontal de toda la página. No se sustituyó
  esta prueba por escalado CSS o emulación de viewport; el control nativo había
  quedado restringido y se utilizó la comprobación manual autorizada.
- 50 comprobaciones de interacción: drag, resize, rotate, selección múltiple con
  Shift, agrupación, bloqueo, undo/redo, zoom/ajuste, ayudas, variables, texto y
  propiedades; imágenes, fondo, firmas/sellos, formas, tabla, encabezado/pie, QR
  editable y marcador institucional. En Oficios: secciones, formato Quill,
  variables, historial, importación JSON y vista previa. Sin nuevas emisiones,
  publicaciones ni guardados de versiones en la API.
- Regresión de carga de versión visual e historial, modales, filtros vacíos,
  fallos de red inducidos únicamente en el navegador QA, menú/modal móvil y los
  cuatro roles. Consulta pública por QR, código válido e inexistente conservada.
  Cero excepciones JavaScript en las pruebas y sintaxis JS verificada.
- API `/health/live` y `/health/ready`, y Web `/health/live`: HTTP 200 Healthy,
  HTTPS con confianza normal. Compilación completa: cero errores y cero
  advertencias. Sin dependencia ni migración nueva.
- Búsqueda de iconos Unicode/emojis en las áreas corregidas: sin símbolos de
  acción añadidos; se conserva Font Awesome. Capturas, scripts y fixtures QA
  permanecen fuera del repositorio.

Los límites de la primera auditoría siguen vigentes: no es certificación WCAG ni
revisión de todos los navegadores; el editor sigue orientado a escritorio. La
comprobación al 125 % es evidencia manual, no una captura automatizada. No se
cambiaron documentos/diseños históricos ni se repitió QA destructivo o de volumen.
El inventario de los 44 archivos previos Android/API/`.gitignore` y la referencia
`main` se verifican antes y después del único commit adicional. Trabajo local,
sin push; se detiene para revisión del usuario.

## Cierre final y Validación QR integrada — 14 de octubre de 2026

Base local `e40c0fb80753d768ffb52e5c4396d010e76fa5dc`; remoto de seguimiento
`26cfcd8805f092ea5d6f78e5071a425aea3b2ca8`. La segunda pasada anterior ya estaba
confirmada. Este cierre incluye los ajustes Web pendientes de Validación QR y
documentación, sin mezclar los 44 archivos anteriores Android/API/`.gitignore`.

- Una misma vista/formulario de validación selecciona `_Layout` únicamente con
  sesión contrastada por `AccountCookieEvents`, sin `AuthUnavailable` ni cambio
  obligatorio de contraseña pendiente. Visitantes anónimos/tickets vencidos
  conservan `_ValidacionPublicaLayout`. Controller, GET/POST, antiforgery, rate
  limiting y DTO público permanecen iguales. No se creó ruta duplicada ni SPA.
- `/Validacion` y `/Validacion/Documento/{token}` mantienen sidebar, topbar y
  selección activa con sesión válida, incluidas consultas posteriores. El enlace
  QR oficial no cambia ni exige login. Ayuda informativa explícita, sin simular
  un lector de cámara. Apariencia aprobada por el usuario conservada.
- Único ajuste adicional de esa pantalla: «consulta manual» pasa a `#475569`
  y peso 600, con contraste medido 7.58:1 sobre blanco. No se rellenó el espacio
  inferior con contenido simulado.
- La prueba de guardar encontró `stepMismatch` en el interlineado nativo `1.16`
  de Fabric: el control HTML exigía saltos de `0.05`. Se cambió solo ese `step`
  a `any`, manteniendo rango 0.5–3 y validadores de diseño. No se cambió Fabric,
  su serialización, motor, modelo documental ni seguridad API.
- Editor/Oficios: 50 comprobaciones de interacción repetidas después del arreglo;
  68 adicionales de teclado, capas, duplicado/eliminación, persistencia y
  preservación histórica. Enter/Espacio funcionan en todos los accordions con
  encabezado, chevron y espaciado compartidos. Recursos, firmas/sellos, QR,
  cuadrícula, AutoFit, propiedades, undo/redo y previews conservados.
- Se creó únicamente el borrador «QA cierre interfaz 2026-10-14», v1, con texto,
  variable y QR de diseño; guardado/edición/reapertura mediante Web/API comprobados.
  La comparación usa la precisión serializada de Fabric, no doubles sin redondear.
  Sin publicación ni emisiones; documentos/datos/emisiones/firmas/publicaciones
  y diseños previos conservados. Los 99 archivos de recursos anteriores mantienen
  exactamente sus SHA-256. El recurso JSON nuevo pertenece únicamente al borrador QA.
- Capturas actuales 1920×1080, 1366×768 y 390×844 revisadas. Chrome a ancho nativo
  1350: `scrollWidth = clientWidth = 1335`, en visual y Oficios; no se reinstaló
  ocultación global de overflow. Zoom 100 % revisado en Chrome; 125 % conserva la
  comprobación manual previa del usuario, sin nueva automatización ni emulación.
  Desde esa aprobación no se rediseñaron los paneles del editor.
- Smoke final: Dashboard con cifras coincidentes con API/MySQL, navegación,
  validación manual interna y QR anónimo, 401 privado y 400 de antiforgery.
  API/Web arrancadas con perfiles `https` de la configuración compartida
  `Development HTTPS - Web + API`. Live/ready HTTP 200 Healthy; cero errores JS
  observados, build completo 0 errores/0 advertencias y ninguna migración nueva.

Capturas/scripts/fixtures y comparaciones privadas siguen fuera de Git. Los únicos
archivos del cierre son vistas/CSS Web y estos documentos. Un commit local, sin
push, nuevas ramas ni cambios en `main`. No se declara certificación WCAG, cobertura
de todos los navegadores ni soporte móvil completo de edición: esos límites de
alcance permanecen. Se detiene para revisión y autorización de publicación.
