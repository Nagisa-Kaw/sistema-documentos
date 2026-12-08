# Sistema de Documentos

Sistema web y móvil para la generación, gestión y validación de documentos mediante códigos QR.

## Objetivo
Centralizar la emisión, consulta y validación de documentos institucionales mediante una aplicación web, una aplicación móvil y una API compartida.

## Estructura del repositorio

- `backend/`: API, lógica de negocio, autenticación, generación de documentos y QR.
- `web/`: panel administrativo y portal web.
- `mobile/`: aplicación móvil para consulta y validación.
- `database/`: modelo de datos, migraciones y scripts.
- `docs/`: requerimientos, arquitectura, diagramas y decisiones técnicas.

## Distribución Windows

Consulta la [guía de instalación y administración](docs/distribucion-windows-1.0.md) para el instalador de servidor y las modalidades independiente y central.

## Instalación en Mac (desarrollo)

Un solo comando en la Terminal instala todo lo necesario (Homebrew, Git, PowerShell, el .NET SDK exacto de `global.json`, ASP.NET Core Runtime 8 y el Chromium de los PDF), clona el repo, compila y guarda la conexión a Supabase con `dotnet user-secrets`:

```bash
/bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/Nagisa-Kaw/sistema-documentos/develop/scripts/mac/instalar-mac.sh)"
```

Pide la cadena del *Session pooler* de Supabase, el certificado `prod-ca-2021.crt` y la contraseña de la base (no se guarda en el repo). Al terminar, el comando `sistemadocs` arranca la API y la web en `http://localhost:5161`. Para una base de pruebas local en vez de Supabase: `SD_BASE=mysql`. Detalles en [`scripts/mac/instalar-mac.sh`](scripts/mac/instalar-mac.sh).

## Flujo de trabajo

- `main`: rama estable. No se trabaja directamente aquí.
- `develop`: rama de integración del equipo.
- `feature/*`: ramas para funcionalidades nuevas.
- `fix/*`: ramas para correcciones.

Ejemplo:

```bash
git checkout develop
git pull
git checkout -b feature/login
```

Al terminar una tarea se sube la rama y se abre un Pull Request hacia `develop`.

## Convención de commits

Usaremos mensajes claros y pequeños:

- `feat: agrega inicio de sesión`
- `fix: corrige validación de QR`
- `docs: actualiza arquitectura`
- `refactor: reorganiza servicio de documentos`
- `test: agrega pruebas de autenticación`

## Equipo
Proyecto desarrollado por un equipo de 5 integrantes.

## Estado
🚧 En desarrollo.
