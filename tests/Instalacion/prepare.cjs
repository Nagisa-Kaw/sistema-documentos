// Windows QA only. Secrets remain in memory or machine-DPAPI files outside the repository.
const h=require('../Oficios/helpers.cjs'),crypto=require('node:crypto');
const pwsh=process.env.SISTEMADOCS_QA_PWSH || 'C:/Program Files/PowerShell/7/pwsh.exe';
const root=h.out,pkg=h.path.join(root,'package-01'),configRoot=h.path.join(root,'configuration');
const keyRoot=h.path.join(process.env.LOCALAPPDATA,'ASP.NET/DataProtection-Keys');
const db='sistema_documentos_restore_qa_20261005',fresh='sistema_documentos_install_qa_20261005';
const password=()=> 'Qa!'+crypto.randomBytes(24).toString('base64url')+'9a';
const mysql={Host:'127.0.0.1',Port:3306,User:h.config['user id']||h.config.user,Password:h.config.password,BinDirectory:h.mysql};
function script(name,args=[],env={}) {try{return h.execFileSync(pwsh,['-NoProfile','-File',h.path.join(h.repo,'scripts',name),...args],{encoding:'utf8',windowsHide:true,env:{...process.env,...env},maxBuffer:10*1024*1024});}catch(e){h.fs.writeFileSync(h.path.join(root,'command-failure-private.log'),String(e.stdout||'')+String(e.stderr||''));throw new Error('Installation script failed: '+name);}}
function protectedConfig(name,value) {const p=h.path.join(configRoot,name+'.sdc');if(!h.fs.existsSync(p))script('Operations/New-Config.ps1',['-Path',p],{SISTEMADOCS_CONFIG_JSON:JSON.stringify(value)});return p;}
function dirs(...names){for(const n of names)h.fs.mkdirSync(n,{recursive:true});}
const connection=(database,user,pass)=>`Server=127.0.0.1;Port=3306;Database=${database};User Id=${user};Password=${pass};`;
const manifestFile=h.path.join(root,'installation-manifest.json');
function finish(m){
 const before=h.sql('SELECT COUNT(*) FROM AspNetUsers',fresh);
 script('Installation/Invoke-ApiCommand.ps1',['-PackageRoot',pkg,'-ConfigPath',m.configs.freshApi,'-Operation','Bootstrap'],{SISTEMADOCS_BOOTSTRAP_EMAIL:'ignored-repeat@sistema.test',SISTEMADOCS_BOOTSTRAP_PASSWORD:password()});
 h.assert.equal(h.sql('SELECT COUNT(*) FROM AspNetUsers',fresh),before);
 h.assert.equal(h.sql("SELECT COUNT(*) FROM AspNetUserRoles ur JOIN AspNetRoles r ON r.Id=ur.RoleId WHERE r.Name='Administrador'",fresh),'1');
 h.assert.equal(h.sql("SELECT DebeCambiarPassword FROM AspNetUsers WHERE Email='installation-admin@sistema.test'",fresh),'1');
 h.save('installation-manifest.json',m);
 h.save('prepare-result.json',{backupFiles:JSON.parse(h.fs.readFileSync(h.path.join(m.backup,'manifest.json'))).files.length,restoreCounts:h.sql('SELECT (SELECT COUNT(*) FROM Documento),(SELECT COUNT(*) FROM Recurso),(SELECT COUNT(*) FROM Plantilla),(SELECT COUNT(*) FROM AspNetUsers),(SELECT COUNT(*) FROM AspNetRoles)',db),freshMigrations:Number(h.sql('SELECT COUNT(*) FROM __EFMigrationsHistory',fresh)),firstAdminCreated:true,repeatedBootstrapNoDuplicate:true,passwordChangeRequired:true,runtimeUser:m.runtimeUser,structuralUserSeededByExistingMigration:true});
 console.log('Joint backup verified, isolated restore completed; clean DB migrated and one first Admin bootstrapped safely.');
}
try{
 h.assert(!h.fs.existsSync(manifestFile),'Preparation runs only once; previous QA never overwritten');
 if(h.fs.existsSync(h.path.join(configRoot,'fresh-api.sdc'))){
   const configs=Object.fromEntries(['restoreApi','restoreWeb','serviceApi','serviceWeb','freshApi','freshWeb'].map(k=>[k,h.path.join(configRoot,k.replace(/(Api|Web)$/,s=>'-'+s.toLowerCase())+'.sdc')]));
   configs.migrations=h.path.join(configRoot,'migrations.sdc');configs.qaCredentials=h.path.join(configRoot,'qa-test.sdc');
   const backupRoot='C:/Users/Jorge/Documents/SistemaDocumentos/RespaldosBD',backup=h.fs.readdirSync(backupRoot).filter(n=>/^backup_20261005_\d{6}_[a-f0-9]{8}$/.test(n)).sort().at(-1);
   finish({database:db,freshDatabase:fresh,package:pkg,backup:h.path.join(backupRoot,backup),backupConfig:h.path.join(configRoot,'backup-main.sdc'),configs,certificate:h.path.join(root,'tls'),lan:'192.168.1.33',api:'https://192.168.1.33:7443',web:'https://192.168.1.33:7444',freshApi:'https://192.168.1.33:7543',freshWeb:'https://192.168.1.33:7544',runtimeUser:'sd_install_app',migrationUser:'sd_install_migrate',restoredKeys:h.path.join(root,'restored/DataProtection'),serviceKeys:h.path.join(root,'service-keys'),storage:h.path.join(root,'restored/Storage')});
   return;
 }
 const backupConfig=protectedConfig('backup-main',{backup:{Root:'C:/Users/Jorge/Documents/SistemaDocumentos/RespaldosBD',Database:'sistema_documentos',Storage:h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos'),Keys:keyRoot,Version:'e4c6c9a46e49852f8e3615bfc759f82770a7ed16',ProtectionMode:'Dpapi',Services:[],MySql:mysql,Retention:{Daily:7,Weekly:4,Monthly:3}}});
 const backup=JSON.parse(script('Operations/Backup.ps1',['-ConfigPath',backupConfig]));
 const restored=JSON.parse(script('Operations/Restore-QA.ps1',['-BackupPath',backup.backup,'-ConfigPath',backupConfig,'-Database',db,'-Destination',h.path.join(root,'restored')]));
 const lan='192.168.1.33',certPassword=password(),certificate=h.path.join(root,'tls');
 script('Installation/New-QaCertificate.ps1',['-Destination',certificate,'-LanAddress',lan],{SISTEMADOCS_QA_CERT_PASSWORD:certPassword});
 const browser=h.path.join(pkg,'Browser/chrome-win64/chrome.exe');
 const appUser='sd_install_app',migrationUser='sd_install_migrate',appPassword=password(),migrationPassword=password();
 for(const database of [db,fresh]){
   const i=protectedConfig('mysql-'+database,{installation:{Database:database,AppUser:appUser,MigrationUser:migrationUser,AppPassword:appPassword,MigrationPassword:migrationPassword,AdminMySql:mysql}});
   script('Installation/Initialize-MySql.ps1',['-ConfigPath',i]);
 }
 function settings(storage,keys,logs,apiPort,webPort,mode){dirs(storage,keys,logs);return {'AllowedHosts':lan+';localhost;sistemadocs-qa.local','DataProtection:KeysPath':keys,'DataProtection:ProtectionMode':mode,'Operations:LogDirectory':logs,'Kestrel:Certificates:Default:Path':h.path.join(certificate,'server-qa.pfx'),'Kestrel:Certificates:Default:Password':certPassword,'Documentos:PublicBaseUrl':`https://${lan}:${webPort}`,'Cors:AllowedOrigins:0':`https://${lan}:${webPort}`,'Storage:RootPath':storage,'Rendering:ExecutablePath':browser,'Rendering:MaxConcurrency':'2','Api:BaseUrl':`https://${lan}:${apiPort}`};}
 const restoredKeys=restored.keys,productionKeys=h.path.join(root,'service-keys');dirs(productionKeys);
 const configs={};
 for(const [label,database,storage,keys,mode,apiPort,webPort] of [
   ['restore',db,restored.storage,restoredKeys,'Dpapi',7443,7444],
   ['service',db,restored.storage,productionKeys,'DpapiMachine',7443,7444],
   ['fresh',fresh,h.path.join(root,'fresh-storage'),h.path.join(root,'fresh-keys'),'DpapiMachine',7543,7544]]) {
   const common=settings(storage,keys,h.path.join(root,'logs-'+label),apiPort,webPort,mode);
   configs[label+'Api']=protectedConfig(label+'-api',{settings:{...common,'urls':`https://0.0.0.0:${apiPort}`,'ConnectionStrings:DefaultConnection':connection(database,appUser,appPassword),'Operations:ServiceName':'SistemaDocumentos-QA.Api'}});
   configs[label+'Web']=protectedConfig(label+'-web',{settings:{...common,'urls':`https://0.0.0.0:${webPort}`,'Operations:ServiceName':'SistemaDocumentos-QA.Web'}});
   if(label==='fresh') configs.migrations=protectedConfig('migrations',{settings:{...common,'urls':`https://0.0.0.0:${apiPort}`,'ConnectionStrings:DefaultConnection':connection(database,migrationUser,migrationPassword)}});
 }
 const bootstrapEmail='installation-admin@sistema.test',bootstrapPassword=password();
 configs.qaCredentials=protectedConfig('qa-test',{qa:{email:bootstrapEmail,password:bootstrapPassword}});
 script('Installation/Invoke-ApiCommand.ps1',['-PackageRoot',pkg,'-ConfigPath',configs.migrations,'-Operation','Migrate']);
 script('Installation/Invoke-ApiCommand.ps1',['-PackageRoot',pkg,'-ConfigPath',configs.freshApi,'-Operation','Bootstrap'],{SISTEMADOCS_BOOTSTRAP_EMAIL:bootstrapEmail,SISTEMADOCS_BOOTSTRAP_PASSWORD:bootstrapPassword});
 const m={database:db,freshDatabase:fresh,package:pkg,backup:backup.backup,backupConfig,configs,certificate,lan,api:`https://${lan}:7443`,web:`https://${lan}:7444`,freshApi:`https://${lan}:7543`,freshWeb:`https://${lan}:7544`,runtimeUser:appUser,migrationUser,restoredKeys,serviceKeys:productionKeys,storage:restored.storage};
 finish(m);
}catch(e){h.reportFailure(e);}
