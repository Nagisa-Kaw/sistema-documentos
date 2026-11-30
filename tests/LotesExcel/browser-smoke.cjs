// QA local: usa cuentas Development desde User Secrets y deja artefactos fuera del repo.
// Requiere Playwright/Chrome del entorno de pruebas; no agrega dependencias al producto.
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const assert = require('node:assert/strict');
const { execFileSync } = require('node:child_process');
const { chromium } = require(process.env.PLAYWRIGHT_MODULE_PATH || 'playwright');
const repo = path.resolve(__dirname, '../..');
const output = path.resolve(process.argv[2]);
assert(!output.startsWith(repo + path.sep), 'Los artefactos deben quedar fuera del repo');
const mode = process.argv[3] || '5';
const api = 'http://localhost:5139';
const web = 'http://localhost:5161';
const secrets = Object.fromEntries(execFileSync('dotnet', ['user-secrets', 'list', '--project', path.join(repo, 'backend/SistemaDocumentos.Api')], { encoding: 'utf8' })
    .trim().split(/\r?\n/).map(line => { const i = line.indexOf(' = '); return [line.slice(0, i), line.slice(i + 3)]; }));
const credentials = key => ({ email: secrets[`DevelopmentUsers:${key}:Email`], password: secrets[`DevelopmentUsers:${key}:Password`] });
const headers = { 'X-SistemaDocs-Request': '1' };
async function json(request, route, method = 'GET', data) {
    const response = await request.fetch(api + route, { method, data, headers });
    if (!response.ok()) throw new Error(`${method} ${route.split('/').slice(0, 5).join('/')} HTTP ${response.status()}: ${(await response.text()).slice(0, 500)}`);
    return response.status() === 204 ? null : response.json();
}
(async () => {
    fs.mkdirSync(output, { recursive: true });
    const browser = await chromium.launch({ channel: 'chrome', headless: true });
    try {
        const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
        const page = await context.newPage();
        const jsErrors = [];
        page.on('pageerror', error => jsErrors.push(error.message));
        if (mode === 'setup') {
            await json(context.request, '/api/auth/login', 'POST', credentials('Admin'));
            const name = 'Constancia Excel - QA local 2026-09-18';
            const templates = await json(context.request, '/api/plantillas');
            let template = templates.find(x => x.nombre === name);
            if (!template) {
                const published = await json(context.request, '/api/documentos/publicaciones');
                const source = published.find(x => x.plantilla === 'Constancia QR - prueba de ciclo');
                assert(source, 'Falta la plantilla QR de pruebas existente');
                const version = await json(context.request, `/api/plantillas/${source.plantillaId}/versiones/${source.version}`);
                const design = await json(context.request, `/api/plantillas/${source.plantillaId}/versiones/${source.version}/diseno`);
                const variables = await json(context.request, '/api/catalogos/variables');
                const date = variables.find(x => x.clave === 'FECHA');
                assert(date && date.tipo.toUpperCase() === 'FECHA');
                design.canvas.objects.push({ type: 'IText', text: 'Fecha: {{FECHA}}', left: 80, top: 490, fontSize: 16, fill: '#1e293b', originX: 'left', originY: 'top', data: { kind: 'variable', layerName: 'Fecha' } });
                template = await json(context.request, '/api/plantillas', 'POST', { nombre: name, descripcion: 'Plantilla local para pruebas de lote Excel. No producción.' });
                await json(context.request, `/api/plantillas/${template.id}/versiones`, 'POST', { numero: 1, tipoDocumentoId: version.tipoDocumentoId, institucionVersionId: version.institucionVersionId, anchoPt: version.anchoPt, altoPt: version.altoPt, notasCambio: 'QA lotes con fecha obligatoria', diseno: design, variables: [...version.variables.map(x => ({ variableId: x.id, obligatoria: x.obligatoria })), { variableId: date.id, obligatoria: true }] });
                await json(context.request, `/api/plantillas/${template.id}/versiones/1/publicar`, 'POST');
            }
            const publications = await json(context.request, '/api/documentos/publicaciones');
            const publication = publications.find(x => x.plantillaId === template.id);
            assert(publication);
            fs.writeFileSync(path.join(output, 'publication.json'), JSON.stringify(publication, null, 2));
            console.log(JSON.stringify({ setup: true, templateId: template.id, publicationId: publication.id }));
            return;
        }
        const publication = JSON.parse(fs.readFileSync(path.join(output, 'publication.json')));
        const cred = credentials('Emisor');
        await page.goto(web + '/Cuenta/Login');
        await page.locator('#Email').fill(cred.email);
        await page.locator('#Password').fill(cred.password);
        await page.getByRole('button', { name: 'Entrar', exact: true }).click();
        await page.waitForURL(web + '/');
        const manifestFile = path.join(output, `run-${mode}.json`);
        const baselineBeforeRun = (await json(context.request, '/api/documentos')).length;
        let initiallyIssued = 0;
        let createBody, lotId, beforeCount, start;
        let concurrentReplay = null;
        let concurrentCreate = null;
        if (mode === '100') await page.route(api + '/api/documentos/lotes', async route => {
            if (route.request().method() === 'POST' && !concurrentCreate)
                concurrentCreate = json(context.request, '/api/documentos/lotes', 'POST', route.request().postDataJSON());
            await route.continue();
        });
        if (mode === '25') await page.route('**/api/documentos/lotes/*/iniciar', async route => {
            if (!concurrentReplay) concurrentReplay = json(context.request, new URL(route.request().url()).pathname, 'POST', route.request().postDataJSON());
            await route.continue();
        });
        if (fs.existsSync(manifestFile)) {
            const saved = JSON.parse(fs.readFileSync(manifestFile));
            ({ lotId, createBody, beforeCount } = saved);
            initiallyIssued = (await json(context.request, `/api/documentos/lotes/${lotId}`)).exitosas;
            await page.goto(`${web}/Documentos/Masiva?lote=${lotId}`);
            await page.locator('#batchResult').waitFor({ state: 'visible' });
            start = Date.now();
            if (await page.locator('#batchResume').isVisible()) await page.locator('#batchResume').click();
        } else {
            await page.goto(web + '/Documentos/Masiva');
            await page.locator(`#batchPublication option[value="${publication.id}"]`).waitFor({ state: 'attached' });
            await page.locator('#batchPublication').selectOption(String(publication.id));
            await page.locator('#batchFile').setInputFiles(path.join(output, `lote-${mode}.xlsx`));
            await page.locator('#batchUpload').click();
            await page.locator('#batchMappingPanel').waitFor({ state: 'visible' });
            if (mode === 'errores') {
                await page.locator('[data-batch-variable="NOMBRE"]').selectOption('0');
                await page.locator('[data-batch-variable="FECHA"]').selectOption('1');
            } else {
                assert.equal(await page.locator('[data-batch-variable="NOMBRE"]').inputValue(), '0');
                assert.equal(await page.locator('[data-batch-variable="FECHA"]').inputValue(), '1');
            }
            beforeCount = (await json(context.request, '/api/documentos')).length;
            await page.locator('#batchPreview').click();
            await page.locator('#batchPreviewPanel').waitFor({ state: 'visible' });
            const countText = await page.locator('#batchCounts').innerText();
            assert(countText.includes(`Filas válidas: ${mode === 'errores' ? 1 : mode}`), countText);
            if (mode === 'errores') {
                assert(countText.includes('Filas con errores: 3'), countText);
                await page.locator('#batchGenerate').click();
                assert((await page.locator('#batchNotice').innerText()).includes('Confirma generar'));
                await page.locator('#batchOnlyValid').check();
            }
            assert.equal((await json(context.request, '/api/documentos')).length, beforeCount, 'El preview emitió documentos');
            await page.screenshot({ path: path.join(output, `preview-${mode}.png`), fullPage: true });
            page.on('request', request => { if (request.url() === api + '/api/documentos/lotes' && request.method() === 'POST') createBody = request.postDataJSON(); });
            start = Date.now();
            await page.locator('#batchGenerate').evaluate(button => { button.click(); button.click(); });
            await page.waitForURL(/\?lote=/, { timeout: 30000 });
            lotId = new URL(page.url()).searchParams.get('lote');
            fs.writeFileSync(manifestFile, JSON.stringify({ lotId, createBody, beforeCount }));
        }
        let lot;
        for (let tries = 0; tries < 600; tries++) {
            lot = await json(context.request, `/api/documentos/lotes/${lotId}`);
            if (process.argv[4] === '--interrupt' && lot.exitosas >= 2 && lot.exitosas < lot.total) {
                await page.locator('#batchPause').click();
                await page.locator('#batchResume').waitFor({ state: 'visible', timeout: 30000 });
                lot = await json(context.request, `/api/documentos/lotes/${lotId}`);
                if (concurrentReplay) await concurrentReplay;
                console.log(JSON.stringify({ mode, lotId, paused: true, successes: lot.exitosas, pending: lot.total - lot.exitosas - lot.fallidas }));
                return;
            }
            if (!['Preparado', 'Procesando'].includes(lot.estado)) break;
            if (tries % 10 === 0) console.log(`Lote ${mode}: ${lot.exitosas}/${lot.total}`);
            const notice = await page.locator('#batchNotice').innerText();
            if (notice.startsWith('Proceso pausado:')) throw new Error(notice);
            await page.waitForTimeout(500);
        }
        lot = await require('../LotesBackground/client.cjs').completeLot(context.request, api, lotId, headers);
        const elapsed = (Date.now() - start) / 1000;
        const seconds = lot.finalizadoEn && lot.iniciadoEn ? (Date.parse(lot.finalizadoEn) - Date.parse(lot.iniciadoEn)) / 1000 : elapsed;
        const expected = mode === 'errores' ? 1 : Number(mode);
        if (concurrentCreate) assert.equal((await concurrentCreate).id, lotId);
        if (concurrentReplay) assert.equal((await concurrentReplay).id, lotId);
        assert.equal(lot.exitosas, expected, JSON.stringify(lot));
        assert.equal(lot.fallidas, mode === 'errores' ? 3 : 0);
        const afterCount = (await json(context.request, '/api/documentos')).length;
        assert.equal(afterCount, baselineBeforeRun + expected - initiallyIssued);
        // Doble creación, confirmación repetida y refresh del lote ya confirmado.
        if (createBody) {
            const duplicate = await Promise.all([json(context.request, '/api/documentos/lotes', 'POST', createBody), json(context.request, '/api/documentos/lotes', 'POST', createBody)]);
            assert(duplicate.every(x => x.id === lotId));
        }
        const first = lot.filas.find(x => x.documentoId);
        const removed = await context.request.post(`${api}/api/documentos/lotes/${lotId}/filas/${first.fila}/confirmar`, { headers, data: { preparacionId: crypto.randomUUID() } });
        assert.equal(removed.status(), 410, 'El navegador todavía puede confirmar filas');
        const retry = await context.request.post(`${api}/api/documentos/lotes/${lotId}/reintentar`, { headers });
        assert.equal(retry.status(), 409, 'Un lote sin errores reintentables debe rechazar retry');
        const afterRetry = await json(context.request, `/api/documentos/lotes/${lotId}`);
        assert.equal(afterRetry.finalizadoEn, lot.finalizadoEn, 'Reintentar un lote finalizado cambió su fecha de finalización');
        await page.reload();
        await page.locator('#batchResult').waitFor({ state: 'visible' });
        assert.equal((await json(context.request, '/api/documentos')).length, afterCount);
        const hashes = [];
        if (mode === '5' || mode === 'errores') {
            for (const row of lot.filas.filter(x => x.documentoId)) {
                const pdf = await context.request.get(`${api}/api/documentos/${row.documentoId}/pdf`);
                assert.equal(pdf.status(), 200); const data = await pdf.body();
                assert(data.subarray(0, 5).toString() === '%PDF-');
                hashes.push(crypto.createHash('sha256').update(data).digest('hex'));
                fs.writeFileSync(path.join(output, `${row.folio}.pdf`), data);
            }
            assert.equal(new Set(hashes).size, expected, 'PDF repetido');
            const zip = await context.request.get(`${api}/api/documentos/lotes/${lotId}/pdfs.zip`);
            assert.equal(zip.status(), 200);
            fs.writeFileSync(path.join(output, `lote-${mode}.zip`), await zip.body());
        }
        await page.screenshot({ path: path.join(output, `resultado-${mode}.png`), fullPage: true });
        if (mode === '5') {
            await page.setViewportSize({ width: 390, height: 844 });
            await page.waitForTimeout(400);
            await page.screenshot({ path: path.join(output, 'resultado-mobile.png'), fullPage: true });
            assert(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth + 1), 'Overflow de página móvil');
        }
        assert.deepEqual(jsErrors, []);
        const result = { lotId, createBody, beforeCount, successes: lot.exitosas, failures: lot.fallidas, seconds, averageSeconds: seconds / expected, idempotency: 'passed', documentIds: lot.filas.filter(x => x.documentoId).map(x => x.documentoId), folios: lot.filas.filter(x => x.documentoId).map(x => x.folio), hashes };
        fs.writeFileSync(manifestFile, JSON.stringify(result, null, 2));
        console.log(JSON.stringify({ mode, ...result, createBody: undefined, hashes: undefined }));
    } finally { await browser.close(); }
})().catch(error => { console.error(error.message); process.exitCode = 1; });
