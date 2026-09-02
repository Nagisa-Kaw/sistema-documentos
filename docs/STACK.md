# Stack tecnológico

Este proyecto utilizará un stack basado principalmente en TypeScript para reducir la complejidad entre frontend, backend y aplicación móvil.

## Frontend web
- React
- Vite
- TypeScript
- Fabric.js para el editor visual tipo Canva

## Backend / API
- Node.js
- NestJS
- TypeScript
- JWT para autenticación
- bcrypt para contraseñas

## Base de datos
- PostgreSQL
- Prisma ORM

## Aplicación móvil
- React Native
- Expo

## Generación y procesamiento
- SheetJS (`xlsx`) para importación de Excel
- `qrcode` para códigos QR
- `pdf-lib` como primera opción para generación/manipulación de PDF
- Puppeteer se evaluará cuando sea necesario renderizar documentos complejos desde HTML

## Infraestructura de desarrollo
- Docker Desktop
- Docker Compose para PostgreSQL y servicios auxiliares
- Git y GitHub
- GitHub Desktop recomendado para integrantes nuevos en Git
- Visual Studio Code
- DBeaver o Prisma Studio para revisar la base de datos

## Flujo de integración
- `main`: versión estable
- `develop`: integración del equipo
- `feature/*`: trabajo individual por funcionalidad

## Objetivo del MVP
El primer entregable funcional debe permitir:

1. Iniciar sesión.
2. Seleccionar o crear una plantilla básica.
3. Definir variables dinámicas.
4. Cargar datos desde Excel.
5. Previsualizar un documento.
6. Generar el documento en PDF.
7. Asignar un folio único.
8. Generar un QR único.
9. Registrar el documento en PostgreSQL.
10. Validarlo mediante una página pública.

Las funciones avanzadas del editor, historial completo, generación a gran escala, PDF como plantilla base y estadísticas avanzadas se implementarán progresivamente después de tener completo este flujo de punta a punta.
