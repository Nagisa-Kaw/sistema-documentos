# Instalación en Mac (un solo comando)

Instala SistemaDocs en una Mac (Apple Silicon o Intel, macOS 13 o superior) y lo conecta a la base de datos de Supabase que ya usa el sistema. No necesita `sudo`, Homebrew, Xcode ni Git.

## Antes de empezar

Pide a quien administra el proyecto la **URI de conexión de Supabase** (proyecto > **Connect** > **Session pooler**) y la contraseña de la base. Ten también tu usuario y contraseña de SistemaDocs (los mismos del sistema en línea).

## Instalar

Abre **Terminal** (Cmd + Espacio, escribe "Terminal") y pega:

```bash
curl -fsSL https://raw.githubusercontent.com/Nagisa-Kaw/sistema-documentos/feature/supabase-migration/scripts/mac/instalar.sh | bash
```

El instalador:

1. Descarga el código a `~/SistemaDocs/app`.
2. Instala .NET (SDK de `global.json` y el runtime de ASP.NET Core 8 que usa la Web) en `~/.dotnet`.
3. Compila la API y la Web.
4. Instala Chromium (Playwright) para generar los PDF.
5. Pide la URI y, si no la incluye, la contraseña. Las guarda en `~/SistemaDocs/config.env`, con permisos solo para tu usuario.
6. Crea **SistemaDocs.command** en el Escritorio y comprueba, solo leyendo, que la base tenga el esquema correcto.

La primera vez tarda entre 5 y 15 minutos, según la conexión.

## Usar

Doble clic en **SistemaDocs.command** del Escritorio. La primera vez macOS puede bloquearlo: clic derecho > **Abrir** > **Abrir**. Se abre una ventana de Terminal y luego el navegador en <http://localhost:5161>. Deja esa ventana abierta mientras usas el sistema; para salir, ciérrala o pulsa Ctrl+C.

También se puede abrir desde Terminal con `~/SistemaDocs/iniciar.sh`.

## Actualizar

Vuelve a ejecutar el mismo comando de instalación. Descarga el código nuevo y conserva `config.env` y `~/SistemaDocs/datos`.

## Cómo queda configurado

| Ajuste | Valor en la Mac |
| --- | --- |
| Web / API | `http://localhost:5161` / `http://localhost:5139` (solo esta Mac) |
| Base de datos | Supabase (`Database__Provider=PostgreSql`, `SSL Mode=Require`) |
| QR de documentos emitidos | Apuntan a `https://sistemadocs.com` (cámbialo con `export SD_URL_PUBLICA=...` en `config.env`) |
| Cuentas de prueba | Desactivadas (`DevelopmentUsers__SeedEnabled=false`); no se crean usuarios en la base compartida |
| Lotes masivos | El worker queda apagado en la Mac (`Lotes__WorkerEnabled=false`); los procesa el servidor principal |
| Archivos (firmas, logos, fondos) | `~/SistemaDocs/datos/recursos` |
| Registros | `~/SistemaDocs/logs/api.log` y `web.log` |

**Importante sobre las imágenes:** las firmas, logos y fondos de las plantillas no están en la base de datos, sino en la carpeta de recursos del servidor principal. Para generar en la Mac PDFs de plantillas ya existentes, copia esa carpeta en `~/SistemaDocs/datos/recursos`, conservando su estructura. Sin ella, la Mac puede consultar y buscar, pero los PDFs de esas plantillas pueden salir sin imágenes o fallar.

## Problemas comunes

- **"No se pudo comprobar la base"**: URI o contraseña incorrectas, o la red bloquea Supabase. Borra `~/SistemaDocs/config.env` y vuelve a ejecutar el instalador.
- **"El puerto 5139/5161 ya está en uso"**: SistemaDocs ya está abierto en otra ventana de Terminal.
- **No inicia sesión en la Web**: revisa `~/SistemaDocs/logs/api.log`.

## Desinstalar

```bash
rm -rf ~/SistemaDocs ~/Desktop/SistemaDocs.command
```

`~/.dotnet` y `~/Library/Caches/ms-playwright` también pueden borrarse si ningún otro programa los usa.
