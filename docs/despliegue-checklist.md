# Checklist previo a una instalación real

Esta lista no autoriza despliegue ni push. Las fases previas hasta clonado/versiones/firmantes
ya fueron publicadas con autorización. Backups/instalación Windows son la fase local actual.
Ningún dominio, certificado real, proveedor cloud o servidor de producción fue configurado.

## Cierre local Windows — 5 de octubre de 2026

- [x] Publish self-contained API/Web win-x64, scripts/assets/migraciones/bootstrap; sin App_Data/secretos/PFX.
- [x] Config privada externa DPAPI/ACL y fail-fast; servicios con cuentas virtuales, recovery y logs externos.
- [x] Cuenta runtime MySQL DML y cuenta de migración separada, sin root operativo ni apertura3306.
- [x] Bootstrap one-shot idempotente, un Admin inicial y cambio obligatorio probado.
- [x] Browser limpio Chrome for Testing153.0.8010.12 pinneado por Playwright1.63.0; sandbox/renderer/exportaciones bajo servicio. Managed spawn UNKNOWN sigue sin causa demostrada.
- [x] Backup conjunto verificado, retención por BD, restauración QA y un trigger real Scheduler/SYSTEM con código0.
- [x] Cookies/key XML y PDFs conservados tras reiniciar servicios; 65docs/99recursos principales intactos.
- [x] HTTPS QA temporal, dos puertos LocalSubnet sobre interfaz Wi-Fi; no es certificado/deployment real.
- [x] Otra PC real: login/cambio de contraseña/Dashboard, HTTPS confiado, buscador, PDF/descarga, enlace QR público, código manual y emisión `CQAN-2026-000097` confirmados por el usuario; registro verificado en restoreQA.
- [ ] Escaneo físico del QR con cámara de teléfono; no se infiere del enlace o decodificación automatizada.
- [ ] Activar tarea diaria para instancia oficial aprobada: la diaria QA permanece deshabilitada intencionalmente.
- [ ] Ensayo de upgrade/rollback/reboot de máquina; por ahora procedimiento y restart de servicios.
- [ ] Cifrado/custodia off-site y restore en otra máquina con contexto de descifrado correcto.
- [ ] Quill2.0.3 GHSA-v3m3-f69x-jf25/CVE-2025-15056 pendiente de producción: Delta/sanitización activas, mitigación no equivalente a parche upstream.

Guía ejecutable y límites: `instalacion-windows.md` y `backups-restauracion.md`.
Las listas siguientes conservan decisiones históricas y pendientes del servidor real;
este cierre Windows local no convierte automáticamente todos ellos en pruebas aprobadas.

## Plataforma y datos

- [ ] Aprobar plan de soporte de Web net8.0 y EF/Pomelo 9 antes de noviembre 2026; actualizar parches de runtime/Hosting Bundle y SO en el servidor.
- [ ] Definir hostname único Web/API o revisar cookies/CSRF si se separan en subdominios. Mantener acceso a las URLs históricas de QR.
- [ ] Configurar MySQL compatible, cuenta de aplicación con permisos mínimos y conexión TLS según topología. Cuenta de migración/backup separada cuando corresponda.
- [ ] Revisar SQL de migraciones, realizar backup conjunto y aplicar mediante operador. Ninguna migración desde la UI o arranque Production.
- [x] Comando seguro de bootstrap de Admin, roles estructurales y retirada de secretos temporales probado desde publish. No iniciar en Development para sembrar usuarios QA en una instalación real.
- [ ] Definir separación de datos QA y reales; aprobar plan de limpieza explícito. No borrar usuarios/documentos/versiones por heurística.
- [ ] Acordar si documentos son consultables institucionalmente por rol o necesitan aislamiento adicional por institución/beneficiario.

## Configuración externa

- [ ] `ASPNETCORE_ENVIRONMENT=Production` en ambas aplicaciones.
- [ ] `ConnectionStrings__DefaultConnection` mediante secret provider/variable protegida; no en JSON, Git o argumentos visibles.
- [ ] `Documentos__PublicBaseUrl=https://__CONFIGURE__` y `Api__BaseUrl=https://__CONFIGURE__`, sin path/query/userinfo.
- [ ] `AllowedHosts=__CONFIGURE__` explícito en ambas, sin `*`.
- [ ] `Cors__AllowedOrigins__0=https://__CONFIGURE__`, lista completa explícita sin slash final.
- [ ] `Storage__RootPath=__CONFIGURE__`, directorio externo absoluto, sin junctions ni contenido estático. Copiar todos los recursos, no solo `.cs`/JSON.
- [ ] `DataProtection__KeysPath=__CONFIGURE__`, mismo key ring privado para API/Web, externo y fuera de storage público.
- [ ] Configurar en servidor real `DataProtection__ProtectionMode=Dpapi` (misma identidad), `DpapiMachine` (cuentas virtuales misma máquina) o `Certificate` con thumbprint/clave privada/ACL. QA comprobó los dos modos DPAPI; copiar XML no permite cambiar de máquina arbitrariamente.
- [ ] `Proxy__KnownProxies__0=__CONFIGURE__` y redes/saltos reales; no /0 ni switch global de confianza.
- [ ] Elegir límites Traffic/Security/Uploads coherentes con proxy y volumen real; conservar límites funcionales.

## Host y seguridad

- [ ] Proporcionar certificado HTTPS válido/renovable y probar API/Web con validación TLS normal.
- [ ] Proxy debe sobrescribir headers del cliente. Kestrel privado; revisar firewall y configuración específica IIS/Nginx.
- [ ] HTTPS/HSTS, Secure/HttpOnly/Lax, cookie y antiforgery comprobados desde navegador real; cerrar/reabrir y comprobar sesiones.
- [ ] No servir App_Data ni keys desde static files, directorio virtual IIS, alias Nginx, backup download o OpenAPI Production.
- [ ] Cerrar CSP de scripts/estilos/CDN mediante una fase dedicada; mantener pruebas del editor/preview/descarga.
- [ ] Login, QR y health rate-limited; lockout conserva acceso del Admin y no confía en IPs arbitrarias.
- [ ] Comprobar matriz de roles e IDOR de documento/PDF/lote/imagen/usuario. Solo superficies públicas explícitas.
- [ ] Secrets scan, no SQL/PDF/Excel QA/claves/cookies/capturas en paquete público o Git.

## Operación y recuperación

- [ ] Monitorizar `/health/live` y API `/health/ready`; estados públicos simples. Diagnóstico detallado solo Administrador.
- [ ] Definir destino de logs JSON, retención, rotación, alertas y acceso; confirmar ausencia de tokens QR, headers, SQL y passwords.
- [ ] Publicar build/version identificable sin requerir Git en runtime.
- [ ] Backups cifrados de MySQL + Storage + claves/contexto de descifrado en ventana sin escrituras.
- [ ] Restaurar en copia aislada y verificar hashes, usuarios, auditoría, firma/sello, documentos/PDF/QR y versiones de plantilla.
- [ ] Repetir parada/reinicio real de MySQL con permisos de control del servicio; comprobar live 200/ready 503 y recuperación.
- [ ] Procedimiento ante disco lleno, permiso perdido, certificado vencido, key ring perdido y migración atrasada; evitar borrado automático de recursos finales.
- [ ] Revisar reconciliación de finales huérfanos ante apagado abrupto; no eliminar sin comparar con BD y backup.
- [ ] Dimensionar memoria/CPU/concurrencia y medir PDF/Excel/ZIP con carga controlada antes de escalar.

## Renderer oficial y prerrequisitos pendientes de instalación

- [x] Generar bytes oficiales server-side con IDocumentPdfRenderer/Chromium/Fabric; contratos rechazan PDF/folio/QR/firma/HTML del cliente. Sin fallback legacy.
- [x] Golden tests locales de Carta/A4/orientación, textos/imágenes/tablas/QR/firmas; históricos preservados.
- [x] Windows QA: browser por versión de Playwright .NET1.63.0 mediante descarga fija Chrome for Testing, sandbox probado bajo servicio. Linux/servidor real requiere aceptación propia; no usar Chrome Development.
- [ ] Incluir avisos MIT (.NET/Fabric/jsPDF/QR), Apache-2.0 del driver y licencias de Chromium/terceros. No copiar fuentes comerciales sin licencia.
- [ ] Instalar/verificar Arial y Times New Roman o conjunto autorizado con golden tests; no sustitución silenciosa. Linux pendiente de pruebas.
- [ ] Configurar MaxConcurrency/MaxQueue/deadlines según memoria/CPU; probar fallos/reinicio, readiness y diagnóstico protegido. Límite por proceso; locks de BD pueden serializar publicaciones.
- [ ] Preparación individual persistente y reconciliación de archivos finales pendientes; worker durable de lotes ya implementado/validado en fase anterior, no volver a declararlo dependiente de pestaña abierta.
- [ ] Diseñar firma criptográfica únicamente si se solicita; no confundir firma visual con autenticidad criptográfica.

Detalles, límites, resultados locales y decisiones: [preparacion-produccion-seguridad.md](preparacion-produccion-seguridad.md).

Contrato y operación del nuevo motor: [renderizado-pdf-servidor.md](renderizado-pdf-servidor.md). No desplegar ni publicar los commits locales del renderer sin nueva autorización.
