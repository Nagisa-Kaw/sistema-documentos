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
