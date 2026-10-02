// Solo lectura. Evidencia privada externa: conserva filas y bytes previos, permite QA nueva aislada.
const h=require('../Produccion/helpers.cjs'),crypto=require('node:crypto');
const digest=v=>crypto.createHash('sha256').update(v).digest('hex');
const tables=['Plantilla','PlantillaVersion','PublicacionPlantilla','Documento','EmisionDocumento','DocumentoDato','DocumentoFirma','Recurso','Lote','LoteDetalle','FolioSecuencia','DocumentoEstadoHistorial','DocumentoRelacion'];
for(const [database,storage] of [['sistema_documentos',h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos')],['sistema_documentos_lotes_qa_20260929',h.path.resolve(h.out,'../2026-09-29-lotes-background/storage')]]){
 const file=h.path.join(h.out,'baseline-'+database+'.json'),data={tables:{},files:[]};
 for(const table of tables){data.tables[table]=Object.fromEntries(h.sql('SELECT * FROM '+table+' ORDER BY 1',database).split(/\r?\n/).filter(Boolean).map(row=>[row.split('\t')[0],digest(row)]));}
 data.files=h.sql('SELECT Id,Uri,Sha256 FROM Recurso ORDER BY Id',database).split(/\r?\n/).filter(Boolean).map(row=>{const[id,uri,sha]=row.split('\t');h.assert.equal(digest(h.fs.readFileSync(h.path.join(storage,uri))),sha.toLowerCase());return{id,uri,sha:sha.toLowerCase()};});
 if(h.fs.existsSync(file)){
  const old=JSON.parse(h.fs.readFileSync(file));for(const [table,rows]of Object.entries(old.tables))for(const[id,sha]of Object.entries(rows)){
   if(database!=='sistema_documentos'&&table==='FolioSecuencia'){h.assert(data.tables[table][id],'Secuencia existente conservada; avanza con las emisiones QA');continue;}
   h.assert.equal(data.tables[table][id],sha,table+' histórico');
  }
  for(const f of old.files)h.assert.equal(digest(h.fs.readFileSync(h.path.join(storage,f.uri))),f.sha);
  console.log(database+': filas históricas y '+old.files.length+' recursos intactos.');
 }else {h.fs.writeFileSync(file,JSON.stringify(data,null,2),{flag:'wx'});console.log(database+': baseline '+Object.keys(data.tables.Documento).length+' documentos / '+data.files.length+' recursos.');}
}
