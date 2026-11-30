// Evidencias y respaldos privados fuera de Git; no modifica documentos existentes.
const h = require('../Produccion/helpers.cjs'), crypto = require('node:crypto');
const qa = 'sistema_documentos_lotes_qa_20260929';
const old = h.path.resolve(h.out, '../2026-09-29-lotes-background');
const backup = h.path.resolve(h.out, '../../RespaldosBD/pre-buscador-estadisticas-qa_20261001');
h.assert(!h.fs.existsSync(backup), 'No sobrescribir un respaldo'); h.fs.mkdirSync(backup, { recursive: true });
const fd = h.fs.openSync(h.path.join(backup, 'mysql.sql'), 'wx');
try { h.execFileSync(h.mysql + 'mysqldump.exe', ['-h',h.config.server,'-P',h.config.port||'3306','-u',h.config['user id']||h.config.user,'--single-transaction','--no-tablespaces','--set-gtid-purged=OFF',qa], { windowsHide:true, env:{...process.env,MYSQL_PWD:h.config.password},stdio:['ignore',fd,'pipe'] }); } finally { h.fs.closeSync(fd); }
h.fs.cpSync(h.path.join(old,'storage'),h.path.join(backup,'storage'),{recursive:true,errorOnExist:true});
h.fs.cpSync(h.path.join(old,'keys'),h.path.join(backup,'keys'),{recursive:true,errorOnExist:true});
const resources = h.sql('SELECT Id,Uri,Sha256,Bytes FROM Recurso ORDER BY Id',qa).split(/\r?\n/).map(row=>{const [id,uri,sha,bytes]=row.split('\t'); const file=h.path.join(old,'storage',uri);h.assert.equal(crypto.createHash('sha256').update(h.fs.readFileSync(file)).digest('hex'),sha.toLowerCase());return {id:Number(id),uri,sha,bytes:Number(bytes)};});
h.fs.writeFileSync(h.path.join(backup,'baseline.json'),JSON.stringify({database:qa,head:h.execFileSync('git',['rev-parse','HEAD'],{cwd:h.repo,encoding:'utf8'}).trim(),resources,documents:Number(h.sql('SELECT COUNT(*) FROM Documento',qa))},null,2));
console.log('Respaldo QA SQL/storage/keys y hashes verificados; sin generar documentos.');
