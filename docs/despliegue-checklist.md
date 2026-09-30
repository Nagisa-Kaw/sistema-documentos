# Checklist previo a una instalación real

Esta lista no autoriza despliegue ni push. La fase de preparación fue publicada con autorización; render server-side permanece local. Ningún dominio, certificado real, proveedor cloud o servidor fue configurado.

## Plataforma y datos

- [ ] Aprobar plan de soporte de Web net8.0 y EF/Pomelo 9 antes de noviembre 2026; actualizar parches de runtime/Hosting Bundle y SO en el servidor.
- [ ] Definir hostname único Web/API o revisar cookies/CSRF si se separan en subdominios. Mantener acceso a las URLs históricas de QR.
- [ ] Configurar MySQL compatible, cuenta de aplicación con permisos mínimos y conexión TLS según topología. Cuenta de migración/backup separada cuando corresponda.
- [ ] Revisar SQL de migraciones, realizar backup conjunto y aplicar mediante operador. Ninguna migración desde la UI o arranque Production.
- [ ] Implementar/probar comando seguro de bootstrap de Admin, crear roles estructurales y retirar secretos temporales. No iniciar en Development para sembrar usuarios QA en una instalación real.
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
- [ ] `DataProtection__ProtectionMode=Dpapi` (misma identidad Windows) o `Certificate` con thumbprint, clave privada y ACL correctas. Probar cifrar/descifrar y restaurar; no asumir que copiar XML permite cambiar de máquina/cuenta.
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
- [ ] Instalar browser correspondiente a Playwright .NET 1.63.0 y dependencias del SO con script del publish, probar sandbox con cuenta del servicio. Chrome instalado fue selección explícita local, no garantiza browser reproducible de Production.
- [ ] Incluir avisos MIT (.NET/Fabric/jsPDF/QR), Apache-2.0 del driver y licencias de Chromium/terceros. No copiar fuentes comerciales sin licencia.
- [ ] Instalar/verificar Arial y Times New Roman o conjunto autorizado con golden tests; no sustitución silenciosa. Linux pendiente de pruebas.
- [ ] Configurar MaxConcurrency/MaxQueue/deadlines según memoria/CPU; probar fallos/reinicio, readiness y diagnóstico protegido. Límite por proceso; locks de BD pueden serializar publicaciones.
- [ ] Planear persistencia de preparación individual, worker durable de lotes si se exige pestaña cerrada y reconciliación de archivos finales. No son funciones implementadas.
- [ ] Diseñar firma criptográfica únicamente si se solicita; no confundir firma visual con autenticidad criptográfica.

Detalles, límites, resultados locales y decisiones: [preparacion-produccion-seguridad.md](preparacion-produccion-seguridad.md).

Contrato y operación del nuevo motor: [renderizado-pdf-servidor.md](renderizado-pdf-servidor.md). No desplegar ni publicar los commits locales del renderer sin nueva autorización.
