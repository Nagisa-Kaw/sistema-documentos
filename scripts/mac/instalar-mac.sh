#!/bin/bash
# Instalador de SistemaDocumentos para macOS.
#
# El instalador oficial vive en la rama feature/supabase-migration (scripts/mac/instalar.sh),
# porque es la versión que se conecta a la base de Supabase de sistemadocs.com.
# Este archivo solo lo descarga y lo ejecuta, para que el comando de develop haga lo mismo.
#
# Comando recomendado:
#   curl -fsSL https://raw.githubusercontent.com/Nagisa-Kaw/sistema-documentos/feature/supabase-migration/scripts/mac/instalar.sh | bash

set -euo pipefail
RAMA="${SD_RAMA:-feature/supabase-migration}"
URL="https://raw.githubusercontent.com/Nagisa-Kaw/sistema-documentos/$RAMA/scripts/mac/instalar.sh"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
curl -fsSL "$URL" -o "$TMP/instalar.sh" || { echo "No se pudo descargar $URL" >&2; exit 1; }
bash "$TMP/instalar.sh" "$@"
