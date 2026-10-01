const h=require('../Produccion/helpers.cjs'),crypto=require('node:crypto');
const baselineDir=h.path.resolve(h.out,'../../RespaldosBD/pre-buscador-estadisticas_20261001'),main=JSON.parse(h.fs.readFileSync(h.path.join(baselineDir,'baseline.json')));
const qaDir=h.path.resolve(h.out,'../../RespaldosBD/pre-buscador-estadisticas-qa_20261001'),qa=JSON.parse(h.fs.readFileSync(h.path.join(qaDir,'baseline.json')));
for(const [database,baseline,storage,backupStorage] of [ ['sistema_documentos',main,h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos'),h.path.join(baselineDir,'App_Data/recursos')], [qa.database,qa,h.path.resolve(h.out,'../2026-09-29-lotes-background/storage'),h.path.join(qaDir,'storage')] ]){
 const expected=baseline.documents??baseline.counts.Documento;h.assert.equal(Number(h.sql('SELECT COUNT(*) FROM Documento',database)),expected);
 const resources=new Map(h.sql('SELECT Id,Uri,Sha256,Bytes FROM Recurso',database).split(/\r?\n/).map(line=>{const [id,...values]=line.split('\t');return [Number(id),values];}));
 for(const r of baseline.resources){const raw=h.fs.readFileSync(h.path.join(storage,r.uri));h.assert.deepEqual(raw,h.fs.readFileSync(h.path.join(backupStorage,r.uri)));h.assert.equal(crypto.createHash('sha256').update(raw).digest('hex'),r.sha.toLowerCase()); const row=resources.get(r.id);h.assert.equal(row[0],r.uri);h.assert.equal(row[1].toLowerCase(),r.sha.toLowerCase());h.assert.equal(Number(row[2]),r.bytes);}
}
for(const table of ['EmisionDocumento','DocumentoDato','DocumentoFirma','Recurso'])h.assert.equal(Number(h.sql('SELECT COUNT(*) FROM '+table)),main.counts[table]);
h.save('consulta-history-result.json',{mainDocuments:main.counts.Documento,qaDocuments:qa.documents,mainResources:main.resources.length,qaResources:qa.resources.length,byteForByte:true,hashesAndMetadataIntact:true,noHistoricalDocumentsGenerated:true});
console.log('Históricos principales y QA: bytes/SHA/metadatos intactos.');
