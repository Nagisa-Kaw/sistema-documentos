const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const { execFileSync } = require('node:child_process');
const { request } = require(process.env.PLAYWRIGHT_MODULE_PATH || 'playwright');
const repo = path.resolve(__dirname, '../..');
const output = path.resolve(process.argv[2]);
const api = 'http://localhost:5139';
const web = 'http://localhost:5161';
const secrets = Object.fromEntries(execFileSync('dotnet', ['user-secrets', 'list', '--project', path.join(repo, 'backend/SistemaDocumentos.Api')], { encoding: 'utf8' }).trim().split(/\r?\n/).map(line => { const i = line.indexOf(' = '); return [line.slice(0, i), line.slice(i + 3)]; }));
const lot = JSON.parse(fs.readFileSync(path.join(output, 'run-5.json')));
const headers = { 'X-SistemaDocs-Request': '1' };
(async () => {
    let checks = 0;
    for (const role of ['Anonimo', 'Disenador', 'Consulta', 'Emisor', 'Admin']) {
        const client = await request.newContext();
        try {
            if (role !== 'Anonimo') {
                const login = await client.post(api + '/api/auth/login', { data: { email: secrets[`DevelopmentUsers:${role}:Email`], password: secrets[`DevelopmentUsers:${role}:Password`] } });
                assert.equal(login.status(), 200); checks++;
            }
            const prefix = '/api/documentos/lotes';
            const reads = [prefix, `${prefix}/${lot.lotId}`, `${prefix}/${lot.lotId}/pdfs.zip`];
            const writes = [prefix, `${prefix}/preview`, `${prefix}/${lot.lotId}/filas/2/preparar`, `${prefix}/${lot.lotId}/filas/2/confirmar`, `${prefix}/${lot.lotId}/reintentar`];
            if (['Anonimo', 'Disenador', 'Consulta'].includes(role)) {
                const expected = role === 'Anonimo' ? 401 : 403;
                for (const route of reads) { const r = await client.get(api + route); assert.equal(r.status(), expected); checks++; }
                for (const route of writes) { const r = await client.post(api + route, { data: {}, headers }); assert.equal(r.status(), expected); checks++; }
                const upload = await client.post(api + prefix + '/importaciones', { headers, multipart: { archivo: { name: 'archivo.xlsx', mimeType: 'application/octet-stream', buffer: Buffer.from('invalid') } } });
                assert.equal(upload.status(), expected); checks++;
                console.log(`${role}: ${expected} en lectura, ZIP, carga y operaciones del lote`);
            } else if (role === 'Admin') {
                const other = await client.get(api + `${prefix}/${lot.lotId}`);
                assert.equal(other.status(), 404); checks++;
                for (const route of ['/', '/Documentos', '/Plantillas', '/Usuarios', '/Configuracion', '/Validacion']) {
                    const r = await client.get(web + route); assert.equal(r.status(), 200); checks++;
                }
                console.log('Administrador: pantallas 200; lote de otro emisor 404');
            } else {
                for (const route of reads) { const r = await client.get(api + route); assert.equal(r.status(), 200); checks++; }
                const noHeader = await client.post(api + `${prefix}/${lot.lotId}/reintentar`);
                assert.equal(noHeader.status(), 403); checks++;
                const mismatch = structuredClone(lot.createBody); mismatch.soloValidas = !mismatch.soloValidas;
                const conflict = await client.post(api + prefix, { headers, data: mismatch });
                assert.equal(conflict.status(), 409); checks++;
                for (const name of ['archivo.xls', 'corrupto.xlsx']) {
                    const r = await client.post(api + prefix + '/importaciones', { headers, multipart: { archivo: { name, mimeType: 'application/octet-stream', buffer: Buffer.from('not-an-excel') } } });
                    assert.equal(r.status(), 400); checks++;
                }
                const tooBig = await client.post(api + prefix + '/importaciones', { headers, multipart: { archivo: { name: 'grande.xlsx', mimeType: 'application/octet-stream', buffer: Buffer.alloc(5 * 1024 * 1024 + 1) } } });
                assert.equal(tooBig.status(), 400); checks++;
                const doc = await (await client.get(api + `/api/documentos/${lot.documentIds[0]}`)).json();
                const anonymous = await request.newContext();
                try {
                    const result = await anonymous.get(api + '/api/validacion/codigos/' + doc.codigoValidacion);
                    assert.equal(result.status(), 200); assert.equal((await result.json()).folio, doc.folio); checks++;
                    const pdf = await anonymous.get(api + `/api/documentos/${doc.id}/pdf`); assert.equal(pdf.status(), 401); checks++;
                } finally { await anonymous.dispose(); }
                console.log('Emisor: lote/ZIP 200; cambio de idempotencia 409; archivos inválidos 400; código público válido');
            }
            if (role !== 'Anonimo') {
                const logout = await client.post(api + '/api/auth/logout', { headers }); assert.equal(logout.status(), 204);
                const after = await client.get(api + '/api/auth/me'); assert.equal(after.status(), 401); checks += 2;
            }
        } finally { await client.dispose(); }
    }
    console.log(`Seguridad y regresión HTTP: ${checks} comprobaciones correctas.`);
})().catch(error => { console.error(error.message); process.exitCode = 1; });
