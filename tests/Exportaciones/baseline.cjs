// Snapshot privado de SOLO LECTURA; no imprime tokens ni valores personales.
const h=require('../Produccion/helpers.cjs'),crypto=require('node:crypto');
const digest=value=>crypto.createHash('sha256').update(value).digest('hex');
const target=h.path.join(h.out,'export-baseline.json');
const qa='sistema_documentos_lotes_qa_20260929';
const tables=['Documento','EmisionDocumento','DocumentoDato','DocumentoFirma','Recurso','Lote','LoteDetalle','FolioSecuencia','DocumentoEstadoHistorial','DocumentoRelacion'];
const snapshots=[];
for(const [database,storage] of [['sistema_documentos',h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos')],[qa,h.path.resolve(h.out,'../2026-09-29-lotes-background/storage')]]) {
 const rows={};for(const table of tables){const result=h.sql('SELECT * FROM '+table+' ORDER BY 1',database);rows[table]={count:result?result.split(/\r?\n/).length:0,sha:digest(result)};}
 const files=h.sql('SELECT Id,Uri,Sha256,Bytes FROM Recurso ORDER BY Id',database).split(/\r?\n/).filter(Boolean).map(line=>{const[id,uri,sha,size]=line.split('\t');const raw=h.fs.readFileSync(h.path.join(storage,uri));h.assert.equal(digest(raw),sha.toLowerCase());h.assert.equal(raw.length,Number(size));return {id:Number(id),sha:digest(raw),bytes:raw.length};});
 snapshots.push({database,rows,files});
}
if(h.fs.existsSync(target)){h.assert.deepEqual(snapshots,JSON.parse(h.fs.readFileSync(target)));console.log('Baseline: DB, recursos, PDFs, firmas, QR, folios y lotes idénticos.');}
else {h.fs.writeFileSync(target,JSON.stringify(snapshots,null,2),{flag:'wx'});console.log('Baseline creado fuera de Git: '+snapshots.map(x=>x.database+': '+x.rows.Documento.count+' documentos / '+x.files.length+' recursos').join('; '));}
