# CI de SistemaDocs 1.0

El workflow ejecuta comprobaciones del candidato, build .NET Release, cuatro suites puras,
consulta NuGet, publicaciones efímeras con hashes, Android Debug/Release unsigned,
unitarias y lint. Los jobs no inician la aplicación, no usan UserSecrets, no consultan
MySQL ni emiten documentos. No se ejecutan todos los programas de tests indiscriminadamente:
algunos son guiones históricos de integración y requieren una QA acreditada.

Eventos: push a develop o ci/**, PR a develop/main y ejecución manual. Los pushes de otras
ramas se comprueban al abrir PR, evitando duplicar jobs por push y PR. La rama ci/** se
reserva a la comprobación inicial de workflows; no abrir simultáneamente un PR de esa rama.
La concurrencia cancela una ejecución anterior de la misma referencia.

Acciones fijadas por SHA completo, SDK .NET 10.0.302, Python 3.12.14, JDK 25.0.5+8,
Gradle 9.6.0 con checksum de distribución y SDK Android 37.2/build-tools37.0.0.
Las cachés contienen únicamente paquetes NuGet/Gradle, nunca configuración QA ni claves.
El token tiene contents:read y checkout no conserva credenciales. No se usa pull_request_target.
Dependabot propone actualizaciones de acciones mediante PR; no se fusionan automáticamente.

Los APKs permanecen en el runner y no se suben como artifacts ni se distribuyen. Se verifican
estructura ZIP, manifiesto, DEX, ausencia de proof/CA privada y resultados JUnit/lint.
La comprobación de secretos informa rutas/reglas, nunca valores. No sustituye un SAST integral.

La integración real, MySQL, Chromium, reconciliación y autorización institucional tienen
pruebas separadas en QA; no se afirman aprobadas por este workflow de pruebas puras.
Los nombres estables de checks son Candidate security, Dotnet pure regression y Android build unit lint.
Solo se exigirán como protección de main después de una ejecución real aprobada y de contar
con un plan GitHub que permita protección del repositorio privado.
