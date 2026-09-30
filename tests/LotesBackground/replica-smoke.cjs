// Segunda instancia accidental: mismos DB/storage, un único slot adicional acotado.
const {fs,path,out,connection,secrets,sql,start,pause,save,assert}=require('../Produccion/helpers.cjs');
const database='sistema_documentos_lotes_qa_20260929',env={ConnectionStrings__DefaultConnection:connection.replace(/database=[^;]+/i,'database='+database),
 Storage__RootPath:path.join(out,'storage'),DataProtection__KeysPath:path.join(out,'keys'),DataProtection__ProtectionMode:'Dpapi',
 Documentos__PublicBaseUrl:'http://localhost:5175',Lotes__MaxConcurrentRows:'1',Logging__LogLevel__Microsoft:'Warning'};
for(const key of Object.keys(secrets).filter(k=>/^DevelopmentUsers:[^:]+:Password$/.test(k)))if(!['Admin','Emisor','Disenador','Consulta'].includes(key.split(':')[1]))env[key.replaceAll(':','__')]='';
(async()=>{const api=await start('api',5146,env,'background-replica');try{await api.ready();
 const before=Number(sql('SELECT COUNT(*) FROM Documento',database));await pause(15000);const after=Number(sql('SELECT COUNT(*) FROM Documento',database));assert(after>before);
 assert.equal(sql('SELECT COUNT(*)-COUNT(DISTINCT DocumentoId) FROM LoteDetalle WHERE DocumentoId IS NOT NULL',database),'0');
 const log=fs.readFileSync(api.logPath,'utf8');assert(log.includes('Render success'),'La segunda instancia debe haber procesado, no solo estar encendida');
 save('replica-result.json',{twoInstances:true,secondaryRowConcurrency:1,advanced:after-before,uniqueDocumentLinks:true});console.log('Dos instancias: procesamiento compartido y enlaces sin duplicados.');
}finally{await api.stop();}})().catch(require('../Produccion/helpers.cjs').reportFailure);
