// Respaldo coherente con API/Web detenidas. No elimina la BD activa ni backups previos.
const {fs,path,assert,execFileSync,repo,out,config,mysql,sql,save}=require('./helpers.cjs');
const manifestPath=path.join(out,'backup-manifest.json');
if(fs.existsSync(manifestPath)){console.log('Respaldo existente conservado; no sobrescrito.');process.exit(0);}
const stamp=new Date().toISOString().replace(/[^0-9]/g,'').slice(0,14),base=path.join(out,'backup-'+stamp);fs.mkdirSync(base);
const file=path.join(base,'mysql.sql'),fd=fs.openSync(file,'wx');
try{execFileSync(mysql+'mysqldump.exe',['-h',config.server||'127.0.0.1','-P',config.port||'3306','-u',config['user id']||config.user,'--single-transaction','--routines','--triggers','--no-tablespaces','--set-gtid-purged=OFF',config.database],{windowsHide:true,env:{...process.env,MYSQL_PWD:config.password},stdio:['ignore',fd,'pipe']});}finally{fs.closeSync(fd);}
fs.cpSync(path.join(repo,'backend/SistemaDocumentos.Api/App_Data'),path.join(base,'App_Data'),{recursive:true,errorOnExist:true});
const keys=path.join(process.env.LOCALAPPDATA,'ASP.NET','DataProtection-Keys');assert(fs.existsSync(keys));fs.cpSync(keys,path.join(base,'DataProtection-Keys'),{recursive:true});
const database='sistema_documentos_restore_'+stamp;assert(/^[a-z0-9_]+$/.test(database));
sql('CREATE DATABASE `'+database+'` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci');
const input=fs.openSync(file,'r');try{execFileSync(mysql+'mysql.exe',['-h',config.server||'127.0.0.1','-P',config.port||'3306','-u',config['user id']||config.user,database],{windowsHide:true,env:{...process.env,MYSQL_PWD:config.password},stdio:[input,'pipe','pipe'],maxBuffer:1024*1024});}finally{fs.closeSync(input);}
const restored=path.join(out,'restore-'+stamp);fs.mkdirSync(restored);fs.cpSync(path.join(base,'App_Data'),path.join(restored,'App_Data'),{recursive:true});fs.cpSync(path.join(base,'DataProtection-Keys'),path.join(restored,'DataProtection-Keys'),{recursive:true});
const counts={};for(const table of ['Documento','DocumentoDato','EmisionDocumento','DocumentoFirma','Recurso','AspNetUsers','Bitacora','Validacion','Firma']){const count=sql('SELECT COUNT(*) FROM `'+table+'`');assert.equal(sql('SELECT COUNT(*) FROM `'+table+'`',database),count);counts[table]=Number(count);}
const crypto=require('node:crypto');let resources=0;
for(const row of sql("SELECT Uri,Sha256 FROM Recurso WHERE Uri IS NOT NULL",database).split(/\r?\n/)){const [uri,sha]=row.split('\t');const p=path.resolve(restored,'App_Data/recursos',uri);assert(p.startsWith(path.resolve(restored,'App_Data/recursos')+path.sep));assert.equal(crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex').toLowerCase(),sha.toLowerCase());resources++;}
save('backup-manifest.json',{database,base,restored,counts,resources,createdUtc:new Date().toISOString()});console.log(JSON.stringify({backup:'SQL + App_Data + claves',restore:'BD y archivos aislados',counts,resources,activeDatabaseUntouched:true}));
