// Regresión local del flujo individual después de compartir el renderizador con lotes.
const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const { execFileSync } = require('node:child_process');
const { chromium } = require(process.env.PLAYWRIGHT_MODULE_PATH || 'playwright');
const repo = path.resolve(__dirname, '../..');
const output = path.resolve(process.argv[2]);
assert(!output.startsWith(repo + path.sep));
const manifest = path.join(output, 'individual.json');
const secrets = Object.fromEntries(execFileSync('dotnet', ['user-secrets', 'list', '--project', path.join(repo, 'backend/SistemaDocumentos.Api')], { encoding: 'utf8' }).trim().split(/\r?\n/).map(line => { const i = line.indexOf(' = '); return [line.slice(0, i), line.slice(i + 3)]; }));
(async () => {
    const browser = await chromium.launch({ channel: 'chrome', headless: true });
    try {
        const context = await browser.newContext();
        const page = await context.newPage();
        const errors = [];
        page.on('pageerror', e => errors.push(e.message));
        await page.goto('http://localhost:5161/Cuenta/Login');
        await page.locator('#Email').fill(secrets['DevelopmentUsers:Emisor:Email']);
        await page.locator('#Password').fill(secrets['DevelopmentUsers:Emisor:Password']);
        await page.getByRole('button', { name: 'Entrar', exact: true }).click();
        await page.waitForURL('http://localhost:5161/');
        await page.goto('http://localhost:5161/Documentos');
        let document;
        if (fs.existsSync(manifest)) document = JSON.parse(fs.readFileSync(manifest));
        else {
            const publication = JSON.parse(fs.readFileSync(path.join(output, 'publication.json')));
            await page.locator('#openDocumentModal').click();
            await page.locator(`#publicationSelect option[value="${publication.id}"]`).waitFor({ state: 'attached' });
            await page.locator('#publicationSelect').selectOption(String(publication.id));
            await page.locator('[data-variable-key="NOMBRE"]').fill('QA regresión individual');
            await page.locator('[data-variable-key="FECHA"]').fill('2026-09-19');
            const responsePromise = page.waitForResponse(r => r.url().endsWith('/api/documentos/generar') && r.request().method() === 'POST');
            await page.locator('#generateDocumentButton').click();
            const response = await responsePromise;
            assert.equal(response.status(), 201);
            document = await response.json();
            // Conservar solo identificadores de QA, nunca token/código ni credenciales.
            document = { id: document.id, folio: document.folio };
            fs.writeFileSync(manifest, JSON.stringify(document, null, 2));
        }
        const pdf = await context.request.get(`http://localhost:5139/api/documentos/${document.id}/pdf`);
        assert.equal(pdf.status(), 200);
        assert((await pdf.body()).subarray(0, 5).equals(Buffer.from('%PDF-')));
        await page.reload();
        await page.locator('#documentSearch').fill(document.folio);
        await page.getByText(document.folio, { exact: true }).waitFor();
        assert.deepEqual(errors, []);
        console.log(JSON.stringify({ individual: 'OK', ...document, pdf: 200, reload: 'OK' }));
    } finally { await browser.close(); }
})().catch(error => { console.error(error.message); process.exitCode = 1; });
