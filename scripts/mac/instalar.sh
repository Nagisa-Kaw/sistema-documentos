#!/usr/bin/env bash
# Instalador de SistemaDocs para macOS (uso local, conectado a la base de Supabase).
#
# Un solo comando en la Terminal:
#   curl -fsSL https://raw.githubusercontent.com/Nagisa-Kaw/sistema-documentos/feature/supabase-migration/scripts/mac/instalar.sh | bash
#
# Qué hace (todo dentro de tu usuario, sin sudo):
#   1. Descarga el código de la rama a ~/SistemaDocs/app
#   2. Instala .NET (SDK 10 + runtime ASP.NET Core 8) en ~/.dotnet
#   3. Compila la API y la Web
#   4. Instala Chromium (Playwright) para generar los PDF
#   5. Pide la conexión de Supabase y la guarda en ~/SistemaDocs/config.env (solo tú puedes leerla)
#   6. Crea el acceso "SistemaDocs.command" en el Escritorio para abrir el sistema
#
# Volver a ejecutarlo actualiza el código y conserva la configuración y los datos.
set -euo pipefail

REPO="${SD_REPO:-Nagisa-Kaw/sistema-documentos}"
RAMA="${SD_RAMA:-feature/supabase-migration}"
BASE="${SD_DIR:-$HOME/SistemaDocs}"
APP="$BASE/app"
DATOS="$BASE/datos"
CONFIG="$BASE/config.env"
DOTNET_DIR="$HOME/.dotnet"

azul()  { printf '\n\033[1;34m==> %s\033[0m\n' "$*"; }
ok()    { printf '\033[1;32m✓ %s\033[0m\n' "$*"; }
aviso() { printf '\033[1;33m! %s\033[0m\n' "$*"; }
falla() { printf '\033[1;31m✗ %s\033[0m\n' "$*" >&2; exit 1; }

# Al ejecutarse con "curl | bash" la entrada estándar es el script: las preguntas se leen de la terminal.
preguntar() { local var="$1" texto="$2" valor; read -r -p "$texto" valor </dev/tty; printf -v "$var" '%s' "$valor"; }
preguntar_oculto() { local var="$1" texto="$2" valor; read -r -s -p "$texto" valor </dev/tty; echo; printf -v "$var" '%s' "$valor"; }

[ "$(uname -s)" = "Darwin" ] || falla "Este instalador es solo para macOS."
command -v curl >/dev/null || falla "Falta curl."
command -v tar  >/dev/null || falla "Falta tar."

azul "SistemaDocs para Mac ($(uname -m)) — rama $RAMA"
mkdir -p "$BASE" "$DATOS/recursos" "$BASE/logs"

# 1. Código ---------------------------------------------------------------
azul "1/6 Descargando el código"
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
curl -fsSL "https://codeload.github.com/$REPO/tar.gz/refs/heads/$RAMA" -o "$tmp/codigo.tar.gz" \
  || falla "No se pudo descargar https://github.com/$REPO (rama $RAMA)."
mkdir "$tmp/codigo"
tar -xzf "$tmp/codigo.tar.gz" -C "$tmp/codigo" --strip-components=1
[ -f "$tmp/codigo/global.json" ] || falla "La descarga no contiene el proyecto esperado."
if [ -d "$APP" ]; then rm -rf "$APP.anterior"; mv "$APP" "$APP.anterior"; fi
mv "$tmp/codigo" "$APP"
rm -rf "$APP.anterior"
ok "Código en $APP"

# 2. .NET -----------------------------------------------------------------
azul "2/6 Instalando .NET en $DOTNET_DIR"
SDK_VERSION="$(sed -n 's/.*"version"[[:space:]]*:[[:space:]]*"\([0-9.]*\)".*/\1/p' "$APP/global.json" | head -n1)"
[ -n "$SDK_VERSION" ] || falla "No se encontró la versión del SDK en global.json."
curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$tmp/dotnet-install.sh"
if ! [ -x "$DOTNET_DIR/dotnet" ] || ! "$DOTNET_DIR/dotnet" --list-sdks 2>/dev/null | grep "^$SDK_VERSION " >/dev/null; then
  bash "$tmp/dotnet-install.sh" --version "$SDK_VERSION" --install-dir "$DOTNET_DIR" --no-path
fi
# La Web usa net8.0: hace falta también el runtime de ASP.NET Core 8.
if ! "$DOTNET_DIR/dotnet" --list-runtimes 2>/dev/null | grep '^Microsoft.AspNetCore.App 8\.' >/dev/null; then
  bash "$tmp/dotnet-install.sh" --channel 8.0 --runtime aspnetcore --install-dir "$DOTNET_DIR" --no-path
fi
export DOTNET_ROOT="$DOTNET_DIR" PATH="$DOTNET_DIR:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
ok ".NET SDK $SDK_VERSION listo"

# 3. Compilar -------------------------------------------------------------
azul "3/6 Compilando (la primera vez tarda unos minutos)"
dotnet build "$APP/backend/SistemaDocumentos.Api/SistemaDocumentos.Api.csproj" -nologo -v q
dotnet build "$APP/web/SistemaDocumentos.Web/SistemaDocumentos.Web.csproj" -nologo -v q
[ -f "$APP/backend/SistemaDocumentos.Api/bin/Debug/net10.0/SistemaDocumentos.Api.dll" ] || falla "No se generó la API compilada."
[ -f "$APP/web/SistemaDocumentos.Web/bin/Debug/net8.0/SistemaDocumentos.Web.dll" ] || falla "No se generó la Web compilada."
ok "API y Web compiladas"

# 4. Chromium -------------------------------------------------------------
azul "4/6 Instalando Chromium para los PDF"
PW_DIR="$(find "$APP/backend/SistemaDocumentos.Api/bin" -type d -name .playwright | head -n1)"
[ -n "$PW_DIR" ] || falla "No se encontró el paquete de Playwright compilado."
case "$(uname -m)" in arm64) ARQ=arm64;; *) ARQ=x64;; esac
CANDIDATOS="$(find "$PW_DIR/node" -type f -name node | grep -Ei '/(darwin|mac)[^/]*/node$' || true)"
PW_NODE="$(printf '%s\n' "$CANDIDATOS" | grep -i "$ARQ" | head -n1 || true)"
[ -n "$PW_NODE" ] || PW_NODE="$(printf '%s\n' "$CANDIDATOS" | head -n1)"
[ -n "$PW_NODE" ] || falla "No se encontró el node de Playwright para macOS en $PW_DIR/node."
chmod +x "$PW_NODE"
"$PW_NODE" "$PW_DIR/package/cli.js" install chromium
ok "Chromium instalado"

# 5. Configuración --------------------------------------------------------
azul "5/6 Conexión a la base de datos (Supabase)"
if [ -f "$CONFIG" ]; then
  ok "Se conserva la configuración existente ($CONFIG). Bórrala y vuelve a ejecutar para cambiarla."
else
  cat <<'TXT'
En Supabase: proyecto > botón "Connect" > "Session pooler" > copia la URI.
Se ve así: postgresql://postgres.xxxx:[YOUR-PASSWORD]@aws-0-xx.pooler.supabase.com:5432/postgres
(Pídesela a quien administra el proyecto; no la compartas por chats públicos.)
TXT
  preguntar URI "Pega la URI: "
  URI="${URI#"${URI%%[![:space:]]*}"}"; URI="${URI%"${URI##*[![:space:]]}"}"
  case "$URI" in postgresql://*|postgres://*) ;; *) falla "La URI debe empezar con postgresql://";; esac
  resto="${URI#*://}"
  credenciales="${resto%@*}"; servidor="${resto##*@}"
  usuario="${credenciales%%:*}"
  clave=""; [ "$credenciales" != "$usuario" ] && clave="${credenciales#*:}"
  hostpuerto="${servidor%%/*}"; base="${servidor#*/}"; base="${base%%\?*}"
  host="${hostpuerto%:*}"; puerto="${hostpuerto##*:}"
  [ "$host" = "$hostpuerto" ] && puerto=5432
  [ -n "$base" ] && [ "$base" != "$servidor" ] || base=postgres
  if [ -z "$clave" ] || [ "$clave" = "[YOUR-PASSWORD]" ]; then
    preguntar_oculto clave "Contraseña de la base (no se mostrará): "
  else
    clave="$(printf '%b' "${clave//%/\\x}")"   # decodifica %XX de la URI
  fi
  [ -n "$host" ] && [ -n "$usuario" ] && [ -n "$clave" ] || falla "La URI está incompleta."
  clave_cs="${clave//\"/\"\"}"   # comillas dentro de la cadena de conexión
  conexion="Host=$host;Port=$puerto;Database=$base;Username=$usuario;Password=\"$clave_cs\";SSL Mode=Require;Channel Binding=Disable;Timeout=30;Command Timeout=120;Keepalive=30;Maximum Pool Size=4;Minimum Pool Size=0;Connection Idle Lifetime=60"
  umask 077
  {
    echo "# Configuración local de SistemaDocs (privada: contiene la contraseña de la base)."
    printf 'export ConnectionStrings__DefaultConnection=%q\n' "$conexion"
  } > "$CONFIG"
  chmod 600 "$CONFIG"
  umask 022
  ok "Guardada en $CONFIG"
fi

# Lanzador ---------------------------------------------------------------
cat > "$BASE/iniciar.sh" <<'LANZADOR'
#!/usr/bin/env bash
# Abre SistemaDocs: API en http://localhost:5139 y Web en http://localhost:5161. Ctrl+C para cerrar.
set -euo pipefail
BASE="$(cd "$(dirname "$0")" && pwd)"
export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
# shellcheck disable=SC1091
source "$BASE/config.env"
export ASPNETCORE_ENVIRONMENT=Development
export Database__Provider=PostgreSql
# Nunca crear cuentas de prueba en la base compartida.
export DevelopmentUsers__SeedEnabled=false
# Los lotes masivos los procesa el servidor principal (allí están las imágenes de las plantillas).
# Para procesarlos en la Mac (por ejemplo, con la PC apagada) agrega a config.env:
#   export SD_LOTES_EN_MAC=true
# Es seguro aunque la PC también procese: cada fila la toma una sola máquina. Los PDF quedan en la máquina que la procesó.
export Lotes__WorkerEnabled="${SD_LOTES_EN_MAC:-false}"
export Storage__RootPath="$BASE/datos/recursos"
# Los QR de los documentos emitidos desde la Mac deben apuntar al sitio público, no a localhost.
export Documentos__PublicBaseUrl="${SD_URL_PUBLICA:-https://sistemadocs.com}"
export Cors__AllowedOrigins__0="http://localhost:5161"
export Api__BaseUrl="http://localhost:5139"

for p in 5139 5161; do
  if lsof -nP -iTCP:$p -sTCP:LISTEN >/dev/null 2>&1; then
    echo "El puerto $p ya está en uso (¿SistemaDocs ya está abierto en otra ventana?)."; exit 1
  fi
done

mkdir -p "$BASE/logs"
cerrar() { kill "${API_PID:-}" "${WEB_PID:-}" 2>/dev/null || true; wait 2>/dev/null || true; echo "SistemaDocs cerrado."; }
trap cerrar EXIT INT TERM HUP

echo "Iniciando API..."
API_DIR="$BASE/app/backend/SistemaDocumentos.Api"; WEB_DIR="$BASE/app/web/SistemaDocumentos.Web"
(cd "$API_DIR" && ASPNETCORE_URLS=http://localhost:5139 exec dotnet bin/Debug/net10.0/SistemaDocumentos.Api.dll) \
  >"$BASE/logs/api.log" 2>&1 &
API_PID=$!
for _ in $(seq 1 90); do
  curl -fs http://localhost:5139/health/live >/dev/null 2>&1 && break
  kill -0 "$API_PID" 2>/dev/null || { echo "La API no arrancó. Revisa $BASE/logs/api.log:"; tail -n 30 "$BASE/logs/api.log"; exit 1; }
  sleep 1
done
if curl -fs http://localhost:5139/health/ready >/dev/null 2>&1; then echo "API lista (base de datos conectada)."
else echo "Aviso: la API arrancó pero /health/ready no está bien. Revisa la conexión a Supabase o $BASE/logs/api.log"; fi

echo "Iniciando Web..."
(cd "$WEB_DIR" && ASPNETCORE_URLS=http://localhost:5161 exec dotnet bin/Debug/net8.0/SistemaDocumentos.Web.dll) \
  >"$BASE/logs/web.log" 2>&1 &
WEB_PID=$!
for _ in $(seq 1 60); do
  curl -fs http://localhost:5161/health/live >/dev/null 2>&1 && break
  kill -0 "$WEB_PID" 2>/dev/null || { echo "La Web no arrancó. Revisa $BASE/logs/web.log:"; tail -n 30 "$BASE/logs/web.log"; exit 1; }
  sleep 1
done
open "http://localhost:5161"
echo
echo "SistemaDocs abierto en http://localhost:5161  (deja esta ventana abierta; Ctrl+C o ciérrala para salir)"
wait
LANZADOR
chmod +x "$BASE/iniciar.sh"

ESCRITORIO="$HOME/Desktop"
if [ -d "$ESCRITORIO" ]; then
  printf '#!/usr/bin/env bash\nexec "%s/iniciar.sh"\n' "$BASE" > "$ESCRITORIO/SistemaDocs.command"
  chmod +x "$ESCRITORIO/SistemaDocs.command"
fi

# 6. Comprobación ---------------------------------------------------------
azul "6/6 Comprobando la conexión con la base"
(
  # shellcheck disable=SC1090
  source "$CONFIG"
  export ASPNETCORE_ENVIRONMENT=Development Database__Provider=PostgreSql DevelopmentUsers__SeedEnabled=false \
         Storage__RootPath="$DATOS/recursos" Documentos__PublicBaseUrl="${SD_URL_PUBLICA:-https://sistemadocs.com}" \
         Cors__AllowedOrigins__0=http://localhost:5161
  # Solo lectura: compara el historial de migraciones de la base con el del código.
  cd "$APP/backend/SistemaDocumentos.Api" && dotnet bin/Debug/net10.0/SistemaDocumentos.Api.dll --sd-check-schema
) && ok "Base de datos conectada y con el esquema correcto" \
  || aviso "No se pudo comprobar la base. Revisa la URI/contraseña (borra $CONFIG y vuelve a ejecutar el instalador)."

echo
ok "Instalación terminada."
echo "Para abrir SistemaDocs: doble clic en 'SistemaDocs.command' del Escritorio"
echo "  (o en la Terminal: $BASE/iniciar.sh). La primera vez macOS puede pedir permiso: clic derecho > Abrir."
echo "Entra con tu usuario y contraseña de SistemaDocs (los mismos del sistema en línea)."
