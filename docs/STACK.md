# Stack tecnológico

El proyecto utilizará C# y ASP.NET Core para el backend, MySQL como base de datos y React/TypeScript para las interfaces. El objetivo es mantener una arquitectura clara, con tecnologías conocidas por el equipo y adecuadas para los requerimientos del sistema.

## Frontend web
- React
- Vite
- TypeScript
- Fabric.js para el editor visual tipo Canva

## Backend / API
- C#
- ASP.NET Core Web API
- Entity Framework Core
- ASP.NET Core Identity
- JWT para autenticación y autorización

## Base de datos
- MySQL Server
- MySQL Workbench para diseño, administración y consulta de la base de datos
- Entity Framework Core como ORM
- Proveedor de MySQL para Entity Framework Core

## Aplicación móvil
- React Native
- Expo
- TypeScript

## Generación y procesamiento
- ClosedXML para importación y exportación de archivos Excel
- QRCoder para generación de códigos QR
- QuestPDF como primera opción para generación de documentos PDF
- Fabric.js en web para composición y edición visual de plantillas

## Infraestructura y herramientas de desarrollo
- Visual Studio 2022 para backend C# / ASP.NET Core
- Visual Studio Code para frontend y aplicación móvil
- .NET SDK
- Node.js LTS
- MySQL Server
- MySQL Workbench
- Git y GitHub
- GitHub Desktop recomendado para integrantes nuevos en Git
- Postman o Swagger/OpenAPI para probar la API
- Docker Desktop opcional; podrá utilizarse posteriormente para estandarizar servicios del proyecto

## Arquitectura general

```text
React Web
    |
    | REST API / JSON
    v
ASP.NET Core Web API -------- MySQL
    |                           ^
    | Entity Framework Core ----|
    |
    +-- Identity / JWT
    +-- ClosedXML (Excel)
    +-- QuestPDF (PDF)
    +-- QRCoder (QR)
    |
    ^
    | REST API / JSON
    |
React Native / Expo
```

## Flujo de integración en GitHub
- `main`: versión estable.
- `develop`: integración del equipo.
- `feature/*`: trabajo individual por funcionalidad.
- Los cambios se integrarán mediante Pull Requests.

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
9. Registrar el documento en MySQL.
10. Validarlo mediante una página pública.

## Funciones posteriores al MVP
Después de completar el flujo principal se incorporarán progresivamente las funciones avanzadas del editor, historial de versiones, cambio masivo de firmantes, generación a gran escala, PDF como plantilla base, estadísticas avanzadas y demás requerimientos.

## Decisión tecnológica
Se descarta para este proyecto la propuesta inicial de NestJS + PostgreSQL + Prisma. La implementación oficial partirá de ASP.NET Core + Entity Framework Core + MySQL.