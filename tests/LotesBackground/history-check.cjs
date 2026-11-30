const {fs,path,out,sql,save,assert}=require('../Produccion/helpers.cjs');const crypto=require('node:crypto');
const backup=path.resolve(out,'../../RespaldosBD/pre-lotes-background_20260929'),baseline=JSON.parse(fs.readFileSync(path.join(backup,'baseline.json')));
const storage=path.resolve(__dirname,'../../backend/SistemaDocumentos.Api/App_Data/recursos');
for(const r of baseline.resources){const bytes=fs.readFileSync(path.join(storage,r.uri));assert.deepEqual(bytes,fs.readFileSync(path.join(backup,'App_Data/recursos',r.uri)));assert.equal(crypto.createHash('sha256').update(bytes).digest('hex'),r.sha.toLowerCase());
 const row=sql(`SELECT Uri,Sha256,Bytes FROM Recurso WHERE Id=${Number(r.id)}`).split('\t');assert.equal(row[0],r.uri);assert.equal(row[1].toLowerCase(),r.sha.toLowerCase());assert.equal(Number(row[2]),r.bytes);}
const docs=Number(sql('SELECT COUNT(*) FROM Documento'));assert.equal(docs,baseline.counts.Documento,'La prueba de volumen no debe llenar la base principal');
const dump=fs.readFileSync(path.join(backup,'mysql.sql'),'utf8');
function dumpRows(table){let count=0;for(const line of dump.split(/\r?\n/).filter(x=>x.toLowerCase().startsWith('insert into `'+table.toLowerCase()+'` values '))){let quoted=false,escaped=false,depth=0;for(const char of line.slice(line.toLowerCase().indexOf(' values ')+8)){if(escaped){escaped=false;continue;}if(quoted&&char==='\\'){escaped=true;continue;}if(char==="'"){quoted=!quoted;continue;}if(quoted)continue;if(char==='('){if(depth===0)count++;depth++;}else if(char===')')depth--;}}return count;}
const lots=dumpRows('Lote'),rows=dumpRows('LoteDetalle');assert.equal(Number(sql('SELECT COUNT(*) FROM Lote')),lots);assert.equal(Number(sql('SELECT COUNT(*) FROM LoteDetalle')),rows);
for(const table of ['EmisionDocumento','DocumentoDato','DocumentoFirma'])assert.equal(Number(sql('SELECT COUNT(*) FROM '+table)),baseline.counts[table]);
save('history-result.json',{documents:docs,historicalResources:baseline.resources.length,lots,lotRows:rows,byteForByte:true,mainDatabaseNotUsedForVolume:true});
console.log(JSON.stringify({documents:docs,historicalResources:baseline.resources.length,lots,lotRows:rows,byteForByte:true}));
