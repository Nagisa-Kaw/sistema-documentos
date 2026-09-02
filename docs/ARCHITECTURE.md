# Arquitectura inicial

El proyecto se organizará como un monorepo con tres clientes/capas principales y una base de datos compartida.

```text
web ---------\
              \
mobile --------> API / backend ----> database
              /
servicios ----/
```

El backend será la fuente central de reglas de negocio y seguridad. Las aplicaciones web y móvil consumirán la misma API. La generación de PDF y QR se realizará del lado del backend para mantener consistencia y control.

## Componentes

- Web: administración y operaciones desde navegador.
- Mobile: consulta y validación desde dispositivos móviles.
- Backend/API: autenticación, autorización, documentos, PDF, QR y persistencia.
- Database: usuarios, roles, documentos, estados, plantillas y registros de validación.

Esta arquitectura es preliminar y se ajustará contra los requerimientos funcionales definitivos.
