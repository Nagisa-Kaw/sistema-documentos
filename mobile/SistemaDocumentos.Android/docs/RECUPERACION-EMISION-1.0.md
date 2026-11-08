# Recuperación de emisiones — implementación 1.0

La API debe actualizarse antes de utilizar la recuperación persistente del cliente nuevo. La implementación requiere la tabla `DocumentoOperacion` y la migración de aislamiento institucional; no ejecuta migraciones automáticamente. Los registros históricos sin clasificación y las cuentas sin institución conservan las restricciones descritas en `docs/aislamiento-institucional-1.0.md`.

## Protocolo

Preparar guarda el identificador original, propietario, institución derivada de la publicación, vencimiento y preparación cifrada con DataProtection. Confirmar bloquea esa fila y enlaza el documento dentro de la misma transacción de emisión. Dos solicitudes con el mismo identificador se serializan en MySQL y obtienen el mismo documento. Una respuesta de COMMIT perdida conserva el PDF y el registro para reconciliación.

`POST /api/documentos/operaciones/{id}/reconciliar` exige cuenta autorizada para emitir, propietario e institución visibles. No revela preparaciones de otra cuenta/institución. Estados: `Preparada` autoriza reintentar exclusivamente el mismo identificador; `EnProceso` conserva el bloqueo; `Confirmada` entrega el ID que debe consultarse de forma privada; `ExpiradaSinEmision` permite liberar solo con `sinEmisionDefinitiva=true` y ausencia de documento. Un estado desconocido, 404, falta de claves o fallo de transporte conserva la incertidumbre.

El cliente escribe el ID/origen/propietario y contador en almacenamiento privado sin respaldo, cifrado AES-GCM con una clave Android Keystore independiente de la sesión, antes de transmitir. Cerrar sesión no destruye ese registro ni su clave. La reconciliación consulta de forma acotada y limita las confirmaciones controladas persistidas a tres intentos, siempre con el ID original; nunca llama a preparar una nueva emisión. La renovación habitual de sesión conserva ese mismo identificador.

El botón «Consultar emisión pendiente» y la recuperación al restaurar sesión usan ese protocolo. El resultado solo se muestra como exitoso después de comprobar el documento devuelto. Cambiar de cuenta o servidor no autoriza liberar una operación anterior. Los bloqueos históricos anónimos, registros ilegibles y casos sin prueba autoritativa requieren revisión; no se borran ni se inventan IDs para desbloquearlos.

## Regresión reproducible

Las pruebas JVM `EmissionReconciliationTest` cubren respuestas confirmadas, preparación recuperable, otro usuario, API caída, ID inexistente, respuesta de otra operación, expiración autoritativa y límite persistido de reintentos. Son HTTPS simulado; no sustituyen MySQL, procesos o Keystore reales.

`NativeReconciliationQaTest` tiene cuatro invocaciones separadas, exclusivamente tras una acreditación QA firmada vigente y readiness HTTPS:

1. `loseResponseAfterRealCommitAndPreserveEncryptedIdentity`: recibe la respuesta real201, la descarta en un interceptor de prueba y comprueba UNRESOLVED/ID cifrado incluso después de logout. El ID observado se conserva únicamente como evidencia, no como entrada de recuperación.
2. Detener el proceso de la app y reiniciar solo la API acreditada, conservando SQL/Storage/claves. `recoverOriginalIdentityAfterAppProcessAndApiRestart` recupera el mismo documento y prohíbe llamadas de preparación/confirmación en su interceptor.
3. `retainOriginalWhenApiActuallyStopsBeforeConfirmation`: publica un checkpoint con PID de instrumentación; el supervisor acredita y detiene solo la API QA y crea la señal de sincronización. Se comprueba fallo real de conexión, bloqueo durante reconciliación sin API y prohibición de preparar otra emisión. Si falla el supervisor antes de transmitir, el caso conserva y reutiliza ese mismo identificador.
4. Restaurar la misma API y detener la app. `retryPersistedPreparationAfterAppAndApiRestartWithoutNewIdentity` comprueba una sola confirmación del ID persistido y ningún prepare nuevo. Completar antes de la expiración; una expiración válida no debe interpretarse como fallo de integridad ni eludirse ampliándola.

El supervisor debe conservar SHA de app/testAPK, manifiesto fuente, PID/comando/puerto, UUID/base MySQL, rutas y configuración, certificados y registros de cada paso. No activar la instrumentación con una prueba ausente, caducada o de otro APK/origen. No pasar contraseñas en argumentos ni assets: la fixture se cifra para una clave pública generada en el AVD y se guarda en su área privada.

La guarda admite solamente familias QA explícitas `sistemadocs_audit_qa_YYYYMMDD` o `sistemadocs_v1_qa_YYYYMMDD`, además de certificado, firma, hashes y readiness. La fase bootstrap rechaza sesiones y archivos de emisión pendientes, incluido `emission-pending.enc`. Ampliar una familia QA no autoriza otro servidor ni las bases protegidas.

## QR y límites de evidencia

El lector conserva ZXing3.5.3 y la validación estricta de origen/estructura de URL. Intenta primero el contraste local existente y, si no detecta el código, un único intento con contraste global. No cambia el motor de PDF ni acepta enlaces de otros servidores. La regresión debe reutilizar el PDF exacto que falló y conservar la imagen nativa de diagnóstico; reemitir otro documento no acredita la corrección.

La QA nativa del 8noviembre2026 usa un AVD nuevo SDK37 y origen127.0.0.1 con certificado válido para esa IP. `localhost` falló en la resolución dentro de la app; se conservó el rechazo de la guarda y se acreditó otra vez el origen explícito antes de instrumentar. No se cambiaron DNS, permisos, controles de seguridad ni verificación TLS para hacer pasar esa prueba. Este resultado no acredita un teléfono físico ni acceso LAN; Android17 exige evaluar y solicitar el permiso de red local para los despliegues que lo necesiten. Referencia: https://developer.android.com/privacy-and-security/local-network-permission

No existe una aplicación iOS en este repositorio. La evidencia previa de Safari/iPhone corresponde a validación Web en red local y a su fecha; no prueba una app nativa iOS ni el dominio de una futura instalación.
