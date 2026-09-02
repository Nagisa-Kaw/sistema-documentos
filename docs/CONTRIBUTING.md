# Guía de colaboración

## Regla principal
No hacer cambios directamente sobre `main`.

## Flujo recomendado
1. Actualizar `develop`.
2. Crear una rama desde `develop`.
3. Realizar cambios pequeños y enfocados.
4. Hacer commits descriptivos.
5. Subir la rama.
6. Abrir Pull Request hacia `develop`.
7. Pedir revisión a otro integrante.
8. Integrar cuando los cambios estén revisados.

## Nombres de ramas

- `feature/nombre-funcionalidad`
- `fix/nombre-error`
- `docs/nombre-documentacion`

Ejemplos:

```text
feature/login
feature/generacion-pdf
feature/validacion-qr
fix/error-consulta-documento
```

## Antes de abrir un Pull Request

- El proyecto debe ejecutar sin errores conocidos relacionados con el cambio.
- No subir contraseñas, tokens, llaves ni archivos `.env`.
- Revisar que no se hayan incluido archivos generados o dependencias.
- Explicar qué se cambió y cómo probarlo.

## Pull Requests
Cada PR debe intentar resolver una sola tarea. El destino normal es `develop`; `main` queda reservado para versiones estables.
