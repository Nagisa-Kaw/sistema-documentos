# Arranque local Web + API en Development

## Causa verificada

Con ambos proyectos en el perfil `https`, la Web inyectaba
`http://localhost:5139` desde `appsettings.Development.json`. En Chrome, la
consulta del Dashboard desde `https://localhost:7118` mostraba `Failed to fetch`:
la API HTTP respondía `307` hacia `https://localhost:7005` antes de ejecutar CORS,
sin `Access-Control-Allow-Origin`. El navegador bloqueaba la solicitud por CORS.
En esa prueba no se observó un error TLS ni un bloqueo de Mixed Content.

No se cambia CORS ni se elimina la redirección HTTPS. Se corrige el destino de
la Web mediante `Api__BaseUrl` en sus perfiles de inicio:

| Perfil de ambos proyectos | Web | API usada por Web |
| --- | --- | --- |
| `https` (recomendado) | `https://localhost:7118` | `https://localhost:7005` |
| `http` | `http://localhost:5161` | `http://localhost:5139` |

El valor HTTP de `appsettings.Development.json` permanece como fallback para
un arranque HTTP sin perfil. Las variables del perfil prevalecen sobre ese valor.
Al lanzar sin perfil en HTTPS hay que proporcionar `Api__BaseUrl` explícitamente.
Los perfiles `https` también escuchan en los puertos HTTP secundarios, pero los
redirigen a HTTPS: para comprobar HTTP puro hay que detener ambos procesos HTTPS
y arrancar ambos con `http`. No se deben mezclar perfiles.

## Visual Studio

Abrir `SistemaDocumentos.slnx` del repositorio oficial. El archivo compartido
`SistemaDocumentos.slnLaunch` contiene dos perfiles de arranque conjunto, con API
primero y Web después, ambos con acción `Start` y el mismo `DebugTarget`.

1. Seleccionar **Development HTTPS - Web + API** en el selector de arranque.
2. Iniciar con F5 o Ctrl+F5. Comprobar que hay dos procesos, no solo Web.
3. Si el perfil no aparece, recargar la solución y comprobar en **Herramientas >
   Opciones > Características de versión preliminar** la opción de perfiles de
   inicio multiproyecto; disponible desde Visual Studio 2022 17.11.
4. Alternativa: clic derecho en la solución > **Configurar proyectos de inicio**,
   seleccionar inicio múltiple y acción **Iniciar** para `SistemaDocumentos.Api`
   y `SistemaDocumentos.Web`, destino `https` en ambos. Los proyectos de pruebas
   no deben iniciarse.

Referencia: [perfiles multiproyecto de Visual Studio](https://learn.microsoft.com/visualstudio/ide/how-to-set-multiple-startup-projects).

La selección activa y los perfiles particulares pueden quedar en `.suo` o
`SistemaDocumentos.slnLaunch.user`, ignorados por Git. No se reemplaza el perfil
personal existente ni se versionan esos archivos. Usar los perfiles **Project**
`http`/`https`; este arreglo no configura IIS Express.

## Certificado y comprobaciones

Comprobar el certificado de desarrollo con `dotnet dev-certs https --check --trust`.
Si no está confiado, ejecutar `dotnet dev-certs https --trust` y aceptar personalmente
el diálogo oficial del certificado de desarrollo de localhost. Nunca desactivar
TLS, usar trust-all ni omitir advertencias del navegador.

Con ambos procesos en HTTPS:

- `https://localhost:7005/health/live`: debe responder `200`, estado `Healthy`.
- `https://localhost:7005/health/ready`: debe responder `200`, estado `Healthy`.
- `https://localhost:7118`: debe abrir login o Dashboard según la sesión.
- Revisar login/logout, Dashboard/estadísticas, Buscador, Documentos, Firmantes,
  Plantillas y validación QR con datos locales existentes, sin nuevas emisiones.
- En Network, los fetch administrativos deben ir directamente a
  `https://localhost:7005`, sin redirección HTTP, error CORS, TLS ni Mixed Content.

No existe `/health` simple: su `404` es esperado. Liveness no garantiza que MySQL,
Storage y renderer estén listos; comprobar también readiness.

Para HTTP puro repetir con ambos perfiles `http`, en sus puertos correspondientes.
Las pruebas HTTP/HTTPS deben usar sesiones independientes para no confundir
cookies Secure persistidas de una sesión HTTPS con el entorno HTTP.

Este ajuste solo afecta arranque Development. No modifica configuración Production,
instalación/servicios Windows, configuración externa, Identity, antiforgery,
políticas, CORS, PublicBaseUrl, renderer, Storage, backups ni esquema de MySQL.

## Verificación local del 12 de octubre de 2026

- Certificado de desarrollo de localhost existente y confiado; no fue necesario
  instalar otro ni desactivar validación TLS.
- Visual Studio reconoció ambos perfiles compartidos. Quedó seleccionado
  **Development HTTPS - Web + API** y se comprobó que inicia ambos proyectos.
- HTTPS: `/health/live` y `/health/ready`, `200 Healthy`; login/logout, Dashboard
  de siete tarjetas y estadísticas con conteo coincidente con los 65 documentos
  existentes en MySQL; Buscador, Documentos, Firmantes, Plantillas y Configuración
  respondieron `200`. El editor indicó **API y MySQL disponibles**.
- Consulta QR pública y código manual de una emisión existente funcionaron sin
  sesión. Endpoints documentales administrativos sin sesión respondieron `401`.
- Cookies Identity HttpOnly/SameSite Lax, Secure en HTTPS; fetch de las pantallas
  directamente a API HTTPS con CORS válido, sin `Failed to fetch`, Mixed Content
  ni errores TLS.
- HTTP puro: ambos health `200 Healthy`; se repitieron login/logout, Dashboard,
  estadísticas, Buscador, Documentos, Firmantes, Plantillas, Configuración, QR
  público y código manual con Web `http://localhost:5161` y API
  `http://localhost:5139`, sin errores CORS ni solicitudes a la API HTTPS.
  Se usó una sesión nueva; cookie HttpOnly/SameSite Lax sin Secure, conforme a
  la política existente `SameAsRequest` exclusivamente en Development.
- Compilación completa de `SistemaDocumentos.slnx`: cero errores y cero warnings.
- No se emitieron documentos ni se aplicaron migraciones. Evidencias y script QA
  quedan fuera del repositorio; las credenciales se leen de User Secrets solo en
  memoria, sin almacenarse en resultados. El cliente Node de QA utiliza únicamente
  el certificado **público** de desarrollo ya confiado como CA adicional; no emplea
  ignoreHTTPSErrors/trust-all. Chrome y .NET usan su validación TLS normal.
