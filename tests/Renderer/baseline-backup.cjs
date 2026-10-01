// Ejecutar con API/Web detenidas; respalda sin modificar ni eliminar datos activos.
const {fs,path,assert,execFileSync,repo,out,config,mysql,sql,save}=require('../Produccion/helpers.cjs');
const crypto=require('node:crypto');
assert(!fs.existsSync(path.join(out,'baseline.json')),'No sobrescribir un respaldo');
const file=path.join(out,'mysql.sql'),fd=fs.openSync(file,'wx');
try{execFileSync(mysql+'mysqldump.exe',['-h',config.server||'127.0.0.1','-P',config.port||'3306','-u',config['user id']||config.user,'--single-transaction','--routines','--triggers','--no-tablespaces','--set-gtid-purged=OFF',config.database],{windowsHide:true,env:{...process.env,MYSQL_PWD:config.password},stdio:['ignore',fd,'pipe']});}finally{fs.closeSync(fd);}
fs.cpSync(path.join(repo,'backend/SistemaDocumentos.Api/App_Data'),path.join(out,'App_Data'),{recursive:true,errorOnExist:true});
fs.cpSync(path.join(process.env.LOCALAPPDATA,'ASP.NET/DataProtection-Keys'),path.join(out,'DataProtection-Keys'),{recursive:true,errorOnExist:true});
const resources=sql('SELECT Id,Uri,Sha256,Bytes FROM Recurso ORDER BY Id').split(/\r?\n/).map(row=>{const [id,uri,sha,bytes]=row.split('\t');const local=path.resolve(out,'App_Data/recursos',uri);assert(local.startsWith(path.resolve(out,'App_Data/recursos')+path.sep));assert.equal(crypto.createHash('sha256').update(fs.readFileSync(local)).digest('hex'),sha.toLowerCase());return{id:Number(id),uri,sha,bytes:Number(bytes)};});
const fonts=new Set(),types=new Set();
function inspect(node){if(Array.isArray(node)){node.forEach(inspect);return;}if(node&&typeof node==='object'){if(node.fontFamily)fonts.add(node.fontFamily);if(node.type)types.add(node.type);Object.values(node).forEach(inspect);}}
for(const r of resources.filter(x=>x.uri.startsWith('plantillas/')&&x.uri.endsWith('.json')))inspect(JSON.parse(fs.readFileSync(path.join(out,'App_Data/recursos',r.uri),'utf8')));
const counts={};for(const table of ['Documento','EmisionDocumento','DocumentoDato','DocumentoFirma','Recurso','AspNetUsers','Bitacora','Validacion'])counts[table]=Number(sql('SELECT COUNT(*) FROM `'+table+'`'));
save('baseline.json',{createdUtc:new Date().toISOString(),head:execFileSync('git',['rev-parse','HEAD'],{cwd:repo,encoding:'utf8',windowsHide:true}).trim(),counts,resources,fonts:[...fonts],types:[...types]});
console.log(JSON.stringify({counts,resourceHashesVerified:resources.length,fonts:[...fonts],types:[...types],backup:'SQL + App_Data + keys, fuera de Git'}));
