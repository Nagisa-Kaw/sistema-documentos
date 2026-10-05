// Main database read-only: complete table hashes, including composite primary keys.
const h=require('../Oficios/helpers.cjs'),crypto=require('node:crypto');
const sha=value=>crypto.createHash('sha256').update(value).digest('hex');
const tables=['Documento','DocumentoDato','EmisionDocumento','DocumentoFirma','DocumentoRelacion','DocumentoEstadoHistorial',
    'Recurso','Plantilla','PlantillaVersion','PlantillaVariable','PlantillaFirmante','PublicacionPlantilla','Persona','PersonaVersion','Firmante','Firma'];
const result={tables:{},files:[]};
for(const table of tables)result.tables[table]=sha(h.sql(`SELECT * FROM ${table} ORDER BY 1,2`,'sistema_documentos'));
const storage=h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos');
result.files=h.sql('SELECT Id,Uri,Sha256 FROM Recurso ORDER BY Id','sistema_documentos').split(/\r?\n/).filter(Boolean).map(row=>{
    const[id,uri,hash]=row.split('\t');h.assert.equal(sha(h.fs.readFileSync(h.path.join(storage,uri))),hash.toLowerCase());return{id,uri,hash};});
const file=h.path.join(h.out,'main-complete-baseline.json');
if(h.fs.existsSync(file)){h.assert.deepEqual(result,JSON.parse(h.fs.readFileSync(file)));console.log('Main: all 16 table hashes and all 99 resource bytes intact.');}
else{h.fs.writeFileSync(file,JSON.stringify(result,null,2),{flag:'wx'});console.log('Main: complete baseline captured (16 tables).');}
