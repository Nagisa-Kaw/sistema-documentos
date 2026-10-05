# Quill 2.0.3

Distribución local oficial de `quill@2.0.3`, descargada del registro npm, sin CDN en ejecución. Licencia BSD-3-Clause; se incluyen LICENSE y avisos del bundle. Solo quill.js y quill.snow.css, sin source maps ni binarios. Tamaño sin comprimir: 209274 y 24606 bytes.

Fuentes: https://github.com/slab/quill/releases/tag/v2.0.3 y https://quilljs.com/docs/delta . Dependencias del paquete: eventemitter3 ^5.0.1, lodash-es ^4.17.21, parchment ^3.0.0, quill-delta ^5.1.0; sus funciones necesarias ya se encuentran en el bundle distribuido, no se ejecuta npm install en producción. No se habilita syntax/highlighting, HTML activo, imágenes inline ni unsafe-eval.

Se conservan en `licenses/` los avisos de licencia de los paquetes mínimos declarados:
eventemitter3 y lodash-es (MIT), parchment (BSD-3-Clause), quill-delta (el LICENSE
del tarball 5.1.0 dice BSD-3-Clause aunque su metadata npm declara MIT; se preserva
el texto distribuido, no se sustituye por el identificador). Estas licencias no
constituyen un SBOM exacto de las versiones transitivas resueltas al compilar el bundle.

La auditoría OSV del 5 de octubre de 2026 encontró GHSA-v3m3-f69x-jf25 en Quill 2.0.3
(export HTML formula/video), y GHSA-f23m-r3pf-42rh, GHSA-r5fr-rjxr-66jc,
GHSA-xxjr-mmjv-4gpg en lodash-es 4.17.21 mínimo declarado (unset/omit/template).
La aplicación excluye formula/video, valida Delta en servidor y utiliza serializer
DOM propio para HTML de clipboard. Se inspeccionaron imports Quill cloneDeep/isEqual/
merge, no las funciones lodash afectadas. **Esto es mitigación de aplicación y alcance
observado, no una distribución upstream corregida ni auditoría libre de avisos.**
Revisar el riesgo antes de publicar/desplegar y no habilitar nuevos formatos/export
HTML/opciones desde usuarios sin repetir la evaluación. Detalles y fuentes:
`docs/editor-oficios.md` y https://github.com/advisories/GHSA-v3m3-f69x-jf25 .
