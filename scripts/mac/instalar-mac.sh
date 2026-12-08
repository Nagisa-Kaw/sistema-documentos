#!/bin/bash
# Instalador para macOS de SistemaDocumentos (entorno de desarrollo).
#
# Un solo comando, desde la Terminal:
#   /bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/Nagisa-Kaw/sistema-documentos/develop/scripts/mac/instalar-mac.sh)"
# o, si ya clonaste el repo:
#   bash scripts/mac/instalar-mac.sh
#
# Qué hace (se puede volver a correr sin problema):
#   1. Homebrew, Git y PowerShell (pwsh, para descargar el Chromium de los PDF).
#   2. .NET SDK exacto que pide global.json + ASP.NET Core Runtime 8, en ~/.dotnet.
#   3. Clona el repo en ~/Proyectos/sistema-documentos (o usa el que ya tienes).
#   4. Configura la base: Supabase (rama feature/supabase-migration) o MySQL local.
#      Las contraseñas se guardan con dotnet user-secrets, nunca en el repo.
#   5. Compila y descarga el Chromium de Playwright.
#
# Si la rama de Supabase aún no está en GitHub, se toma de ~/Downloads/sistemadocs-supabase.bundle.
# Variables opcionales: SD_BUNDLE (otra ruta del .bundle), SD_DIR (carpeta del repo), SD_BASE=mysql (base de pruebas local en vez de Supabase).
# Solo prepara desarrollo local. No instala servicios ni toca sistemadocs.com.

set -euo pipefail

REPO_URL="https://github.com/Nagisa-Kaw/sistema-documentos.git"
RAMA_SUPABASE="feature/supabase-migration"
DOTNET_DIR="$HOME/.dotnet"
MARCA="# SistemaDocumentos (instalar-mac.sh)"

azul()  { printf '\n\033[1;34m==> %s\033[0m\n' "$*"; }
ok()    { printf '\033[32m    ✓ %s\033[0m\n' "$*"; }
aviso() { printf '\033[33m    ! %s\033[0m\n' "$*"; }
falla() { printf '\n\033[31mERROR: %s\033[0m\n' "$*" >&2; exit 1; }
preguntar() { # preguntar "Texto" VARIABLE [valor por defecto]
    local respuesta
    read -r -p "    $1${3:+ [$3]}: " respuesta </dev/tty || true
    printf -v "$2" '%s' "${respuesta:-${3:-}}"
}
preguntar_secreto() { # preguntar_secreto "Texto" VARIABLE
    local respuesta
    read -r -s -p "    $1: " respuesta </dev/tty || true
    echo
    printf -v "$2" '%s' "$respuesta"
}
agregar_a_perfil() { # agrega una línea a ~/.zprofile una sola vez
    local linea="$1" perfil="$HOME/.zprofile"
    touch "$perfil"
    grep -qxF "$linea" "$perfil" || { grep -qxF "$MARCA" "$perfil" || echo "$MARCA" >> "$perfil"; echo "$linea" >> "$perfil"; }
}

escribir_iniciar() {
cat <<'EOF_INICIAR'
#!/bin/bash
# Arranca la API y la web de SistemaDocumentos en macOS (perfil http de Development).
#   sistemadocs                      (atajo que deja instalar-mac.sh)
#   bash scripts/mac/iniciar-mac.sh  (desde el repo)
# Ctrl + C apaga las dos. El registro de la API queda en $TMPDIR/sistemadocs-api.log.

set -euo pipefail
REPO="${SD_REPO:-$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)}"
cd "$REPO"
[ -d "$HOME/.dotnet" ] && export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"

API_URL="http://localhost:5139"
WEB_URL="http://localhost:5161"
LOG="${TMPDIR:-/tmp}/sistemadocs-api.log"

for puerto in 5139 5161; do
    if lsof -nP -iTCP:"$puerto" -sTCP:LISTEN >/dev/null 2>&1; then
        echo "El puerto $puerto ya está en uso: ¿hay otra copia corriendo? Ciérrala primero." >&2; exit 1
    fi
done

echo "==> Compilando..."
dotnet build SistemaDocumentos.slnx -v quiet -nologo

echo "==> Arrancando la API (registro: $LOG)"
dotnet run --no-build --project backend/SistemaDocumentos.Api --launch-profile http >"$LOG" 2>&1 &
API_PID=$!
trap 'echo; echo "==> Apagando..."; kill "$API_PID" 2>/dev/null || true; wait "$API_PID" 2>/dev/null || true' EXIT INT TERM

for _ in $(seq 1 90); do
    curl -fs "$API_URL/health/live" >/dev/null 2>&1 && break
    kill -0 "$API_PID" 2>/dev/null || { echo "La API se detuvo. Últimas líneas del registro:" >&2; tail -20 "$LOG" >&2; exit 1; }
    sleep 1
done
curl -fs "$API_URL/health/live" >/dev/null 2>&1 || { echo "La API no respondió en 90 s. Revisa $LOG" >&2; exit 1; }
for _ in $(seq 1 30); do curl -fs "$API_URL/health/ready" >/dev/null 2>&1 && break; sleep 1; done
if curl -fs "$API_URL/health/ready" >/dev/null 2>&1; then
    echo "    API lista ($API_URL)"
else
    echo "    ! La API arrancó pero no está 'ready' (¿base de datos o Chromium?). Revisa $LOG"
fi

echo "==> Arrancando la web: $WEB_URL  (Ctrl + C para apagar todo)"
( for _ in $(seq 1 60); do curl -fs -o /dev/null "$WEB_URL" && { command -v open >/dev/null && open "$WEB_URL"; break; }; sleep 1; done ) &
dotnet run --no-build --project web/SistemaDocumentos.Web --launch-profile http
EOF_INICIAR
}

main() {
# --------------------------------------------------------------------------
azul "Revisando el equipo"
[ "$(uname -s)" = "Darwin" ] || [ "${SD_PERMITIR_OTRO_SO:-}" = "1" ] || falla "Este instalador es para macOS."
ARQ="$(uname -m)"
ok "macOS $(sw_vers -productVersion 2>/dev/null || echo '?') en $ARQ"

# --------------------------------------------------------------------------
azul "1/5 Homebrew, Git y PowerShell"
if ! command -v brew >/dev/null 2>&1; then
    for b in /opt/homebrew/bin/brew /usr/local/bin/brew; do [ -x "$b" ] && eval "$("$b" shellenv)" && break; done
fi
if ! command -v brew >/dev/null 2>&1; then
    aviso "Instalando Homebrew (te pedirá la contraseña de tu Mac)..."
    /bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)" </dev/tty
    for b in /opt/homebrew/bin/brew /usr/local/bin/brew; do [ -x "$b" ] && eval "$("$b" shellenv)" && break; done
fi
command -v brew >/dev/null 2>&1 || falla "No se pudo instalar Homebrew."
agregar_a_perfil "eval \"\$($(command -v brew) shellenv)\""
ok "Homebrew $(brew --version | head -1 | awk '{print $2}')"

command -v git >/dev/null 2>&1 && git --version >/dev/null 2>&1 || brew install git
ok "$(git --version)"

if ! command -v pwsh >/dev/null 2>&1; then
    aviso "Instalando PowerShell (puede pedir la contraseña de tu Mac)..."
    brew install --cask powershell
fi
ok "PowerShell $(pwsh -NoProfile -Command '$PSVersionTable.PSVersion.ToString()')"

# --------------------------------------------------------------------------
azul "2/5 Repositorio"
DIR_SCRIPT="$(cd "$(dirname "${BASH_SOURCE[0]:-$0}")" 2>/dev/null && pwd || true)"
if [ -n "$DIR_SCRIPT" ] && [ -f "$DIR_SCRIPT/../../SistemaDocumentos.slnx" ]; then
    REPO="$(cd "$DIR_SCRIPT/../.." && pwd)"
    ok "Usando el repo donde está este script: $REPO"
else
    REPO="${SD_DIR:-$HOME/Proyectos/sistema-documentos}"
    if [ -d "$REPO/.git" ]; then
        ok "Ya existe $REPO"
    else
        mkdir -p "$(dirname "$REPO")"
        git clone "$REPO_URL" "$REPO"
        ok "Clonado en $REPO"
    fi
fi
cd "$REPO"

# --------------------------------------------------------------------------
azul "3/5 Base de datos"
# Por defecto Supabase (la base de sistemadocs.com). MySQL local solo con SD_BASE=mysql.
BASE="${SD_BASE:-supabase}"
[ "$BASE" = "mysql" ] && ok "Modo MySQL local (SD_BASE=mysql)" || ok "Base: Supabase (la misma de sistemadocs.com)"

if [ "$BASE" = "supabase" ]; then
    git fetch origin --prune >/dev/null 2>&1 || true
    BUNDLE="${SD_BUNDLE:-$HOME/Downloads/sistemadocs-supabase.bundle}"
    if ! git show-ref --verify --quiet "refs/heads/$RAMA_SUPABASE" && \
       ! git show-ref --verify --quiet "refs/remotes/origin/$RAMA_SUPABASE" && [ -f "$BUNDLE" ]; then
        git fetch "$BUNDLE" "$RAMA_SUPABASE:$RAMA_SUPABASE" && ok "Rama de Supabase tomada de $BUNDLE"
    fi
    if git show-ref --verify --quiet "refs/heads/$RAMA_SUPABASE"; then
        git checkout "$RAMA_SUPABASE"
    elif git show-ref --verify --quiet "refs/remotes/origin/$RAMA_SUPABASE"; then
        git checkout -b "$RAMA_SUPABASE" --track "origin/$RAMA_SUPABASE"
    else
        aviso "La rama $RAMA_SUPABASE no está en GitHub ni en esta copia."
        aviso "Pídele a Nagisa el archivo sistemadocs-supabase.bundle, ponlo en Descargas"
        aviso "y vuelve a correr este instalador: lo toma de ahí solo."
        falla "Sin esa rama el sistema no sabe hablar con Supabase. (Para una base local de pruebas: SD_BASE=mysql)"
    fi
else
    git checkout develop 2>/dev/null || aviso "Sigo en la rama $(git branch --show-current)."
fi
ok "Rama: $(git branch --show-current)"

# --------------------------------------------------------------------------
azul "4/5 .NET"
SDK="$(sed -nE 's/.*"version"[[:space:]]*:[[:space:]]*"([0-9][0-9.]*)".*/\1/p' global.json | head -1)"
[ -n "$SDK" ] || falla "No pude leer la versión del SDK en global.json."
export DOTNET_ROOT="$DOTNET_DIR"
export PATH="$DOTNET_DIR:$DOTNET_DIR/tools:$PATH"
INSTALADOR="$(mktemp -d)/dotnet-install.sh"
curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$INSTALADOR"
if ! dotnet --list-sdks 2>/dev/null | grep -q "^$SDK "; then
    aviso "Instalando .NET SDK $SDK (el repo exige esta versión exacta)..."
    bash "$INSTALADOR" --version "$SDK" --install-dir "$DOTNET_DIR" --no-path
fi
if ! dotnet --list-runtimes 2>/dev/null | grep -q '^Microsoft.AspNetCore.App 8\.'; then
    aviso "Instalando ASP.NET Core Runtime 8 (lo usa la web)..."
    bash "$INSTALADOR" --channel 8.0 --runtime aspnetcore --install-dir "$DOTNET_DIR" --no-path
fi
rm -rf "$(dirname "$INSTALADOR")"
agregar_a_perfil "export DOTNET_ROOT=\"\$HOME/.dotnet\""
agregar_a_perfil "export PATH=\"\$HOME/.dotnet:\$HOME/.dotnet/tools:\$PATH\""
ok "SDK $(dotnet --version), runtime ASP.NET Core $(dotnet --list-runtimes | awk '/^Microsoft.AspNetCore.App 8\./{print $2}' | tail -1)"

# --------------------------------------------------------------------------
azul "5/5 Compilar, Chromium y conexión"
dotnet build SistemaDocumentos.slnx -v minimal -nologo
ok "Compilación correcta"
pwsh -NoProfile -File backend/SistemaDocumentos.Api/bin/Debug/net10.0/playwright.ps1 install chromium --no-shell
ok "Chromium de Playwright listo"

API="backend/SistemaDocumentos.Api"
secreto() { dotnet user-secrets --project "$API" set "$1" "$2" >/dev/null; }

if [ "$BASE" = "supabase" ]; then
    echo
    echo "    Datos de Supabase (pídeselos a Nagisa; la contraseña va por privado):"
    echo "    Supabase > Connect > Session pooler. Pega la cadena tal cual, con [YOUR-PASSWORD]."
    preguntar "Cadena postgresql://..." CADENA
    if [[ "$CADENA" =~ ^postgres(ql)?://([^:@/]+)(:[^@]*)?@([^:/?]+) ]]; then
        USUARIO="${BASH_REMATCH[2]}"; HOST="${BASH_REMATCH[4]}"
    else
        falla "Eso no parece una cadena postgresql:// de Supabase."
    fi
    [[ "$HOST" == *pooler.supabase.com ]] || falla "Usa la cadena de \"Session pooler\" (termina en pooler.supabase.com), no la Direct connection."
    preguntar "Ruta del certificado prod-ca-2021.crt" CERT "$HOME/Downloads/prod-ca-2021.crt"
    CERT="${CERT/#\~/$HOME}"
    [ -f "$CERT" ] || falla "No encuentro $CERT. Descárgalo en Supabase > Project Settings > Database > SSL Configuration."
    mkdir -p "$HOME/.sistemadocs" && cp "$CERT" "$HOME/.sistemadocs/prod-ca-2021.crt"
    preguntar_secreto "Contraseña de la base de Supabase (no se muestra)" CLAVE
    [ -n "$CLAVE" ] || falla "La contraseña está vacía."
    case "$CLAVE" in *\;*|*\"*|*\'*) falla "La contraseña tiene ; o comillas. Pídele a Nagisa una sin esos caracteres." ;; esac
    secreto "Database:Provider" "PostgreSql"
    secreto "ConnectionStrings:DefaultConnection" "Host=$HOST;Port=5432;Database=postgres;Username=$USUARIO;Password=$CLAVE;SSL Mode=VerifyFull;Root Certificate=$HOME/.sistemadocs/prod-ca-2021.crt;Maximum Pool Size=2;Minimum Pool Size=0;Timeout=30;Command Timeout=120;Keepalive=30"
    unset CLAVE
    ok "Conexión a Supabase guardada en user-secrets (fuera del repo)."
    aviso "Es la base REAL de sistemadocs.com: no corras --sd-migrate ni --sd-bootstrap-* contra ella."
    aviso "Entra con la cuenta que Nagisa te cree en sistemadocs.com."
else
    if ! brew list mysql@8.4 >/dev/null 2>&1; then brew install mysql@8.4; fi
    MYSQL_BIN="$(brew --prefix mysql@8.4)/bin"
    agregar_a_perfil "export PATH=\"$MYSQL_BIN:\$PATH\""
    export PATH="$MYSQL_BIN:$PATH"
    brew services start mysql@8.4 >/dev/null
    for _ in $(seq 1 30); do mysqladmin -uroot ping >/dev/null 2>&1 && break; sleep 1; done
    mysqladmin -uroot ping >/dev/null 2>&1 || falla "MySQL no arrancó. Si tu root de MySQL tiene contraseña, crea la base a mano (ver la guía)."
    CLAVE="Sd-$(LC_ALL=C tr -dc 'A-Za-z0-9' </dev/urandom | head -c 20)-1a"
    mysql -uroot <<SQL
CREATE DATABASE IF NOT EXISTS sistema_documentos CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
CREATE USER IF NOT EXISTS 'sdapp'@'localhost' IDENTIFIED BY '$CLAVE';
ALTER USER 'sdapp'@'localhost' IDENTIFIED BY '$CLAVE';
GRANT ALL ON sistema_documentos.* TO 'sdapp'@'localhost';
SQL
    dotnet user-secrets --project "$API" remove "Database:Provider" >/dev/null 2>&1 || true
    secreto "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=sistema_documentos;User ID=sdapp;Password=$CLAVE"
    unset CLAVE
    ok "Base local sistema_documentos lista; conexión guardada en user-secrets."
    (cd "$API" && ASPNETCORE_ENVIRONMENT=Development dotnet run --no-build --no-launch-profile -- --sd-migrate | tail -1)
    ok "Tablas creadas o actualizadas."
    preguntar "¿Crear tu usuario administrador ahora? (s/n)" CREAR "s"
    if [ "$CREAR" = "s" ] || [ "$CREAR" = "S" ]; then
        preguntar "Correo del administrador" CORREO
        echo "    La contraseña debe tener 12+ caracteres con mayúscula, minúscula, número y símbolo."
        preguntar_secreto "Contraseña temporal (no se muestra)" ADMIN_CLAVE
        (cd "$API" && SISTEMADOCS_BOOTSTRAP_EMAIL="$CORREO" SISTEMADOCS_BOOTSTRAP_PASSWORD="$ADMIN_CLAVE" \
            ASPNETCORE_ENVIRONMENT=Development dotnet run --no-build --no-launch-profile -- --sd-bootstrap-admin | tail -1) \
            || aviso "No se creó el administrador (¿contraseña débil o ya existía?)."
        unset ADMIN_CLAVE
    fi
fi

# --------------------------------------------------------------------------
azul "Atajo para arrancar"
mkdir -p "$HOME/.sistemadocs"
escribir_iniciar > "$HOME/.sistemadocs/iniciar-mac.sh"
chmod +x "$HOME/.sistemadocs/iniciar-mac.sh"
agregar_a_perfil "alias sistemadocs='SD_REPO=\"$REPO\" bash \"\$HOME/.sistemadocs/iniciar-mac.sh\"'"
ok "Comando 'sistemadocs' listo (arranca API + web)."

# --------------------------------------------------------------------------
azul "¡Listo!"
echo "    Para arrancar el sistema cuando quieras:"
echo "      sistemadocs"
echo "    Luego abre http://localhost:5161"
echo "    (Abre una Terminal nueva para que se carguen los cambios de PATH.)"
}

# Todo va dentro de main(): bash lee el script completo antes de cambiar de rama.
main "$@"
