# Auditoría y unificación de interfaz Web — 12–13 de octubre de 2026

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
