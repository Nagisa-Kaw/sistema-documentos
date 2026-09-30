const {fs,path,assert,out,sql,credentials,connection,save,start,pause,httpRequest,execFileSync}=require('./helpers.cjs');
const m=JSON.parse(fs.readFileSync(path.join(out,'backup-manifest.json'))),port=5239;
const root=path.join(m.restored,'App_Data/recursos'),keys=path.join(m.restored,'DataProtection-Keys');
const restoredConnection=connection.replace(/Database=[^;]+/i,'Database='+m.database);
const env={ASPNETCORE_ENVIRONMENT:'Production',ConnectionStrings__DefaultConnection:restoredConnection,AllowedHosts:'sistemadocs.test',Documentos__PublicBaseUrl:'https://sistemadocs.test',Storage__RootPath:root,DataProtection__KeysPath:keys,DataProtection__ProtectionMode:'Dpapi',Cors__AllowedOrigins__0:'https://sistemadocs.test',Proxy__KnownProxies__0:'127.0.0.1',Proxy__KnownProxies__1:'::1',Traffic__LoginPerMinute:'5',Traffic__ApiValidationPerMinute:'5',Documentos__PreparacionMinutos:'1'};
const base='http://localhost:'+port,forward={Host:'sistemadocs.test','X-Forwarded-Proto':'https'},calls=[];
async function get(route,options={}){return httpRequest(base+route,{...options,headers:{...forward,...options.headers}});}
const expect=(condition,label)=>{assert(condition,label);calls.push(label);};
async function failure(label,changes,key){const app=await start('api',port,{...env,...changes},label);try{for(let n=0;n<70&&app.proc.exitCode===null;n++)await pause(100);expect(app.proc.exitCode!==null&&app.proc.exitCode!==0,label+' rejected');const log=fs.readFileSync(app.logPath,'utf8');expect(log.includes(key),label+' clear configuration key');}finally{await app.stop();}}
(async()=>{
 await failure('missing-connection',{ConnectionStrings__DefaultConnection:''},'ConnectionStrings:DefaultConnection');
 await failure('bad-public-url',{Documentos__PublicBaseUrl:'http://localhost:5161/path'},'Documentos:PublicBaseUrl');
 await failure('bad-cors',{Cors__AllowedOrigins__0:'*'},'Cors:AllowedOrigins');
 await failure('missing-storage',{Storage__RootPath:path.join(out,'not-created-storage')},'Storage:RootPath');
 const invalidKey=path.join(out,'not-a-key-directory.txt');fs.writeFileSync(invalidKey,'QA file, not a directory');
 await failure('bad-key-directory',{DataProtection__KeysPath:invalidKey},'DataProtection:KeysPath');
 // ACL exclusivamente en carpeta QA nueva fuera del repo; se retira el deny en finally.
 const deniedKeys=path.join(out,'keys-denied-'+Date.now());fs.mkdirSync(deniedKeys);
 const account=execFileSync('whoami.exe',[],{encoding:'utf8',windowsHide:true}).trim();
 try{execFileSync('icacls.exe',[deniedKeys,'/deny',account+':(W)'],{windowsHide:true,stdio:'pipe'});await failure('keys-not-writable',{DataProtection__KeysPath:deniedKeys},'DataProtection:KeysPath');}
 finally{execFileSync('icacls.exe',[deniedKeys,'/remove:d',account],{windowsHide:true,stdio:'pipe'});}
 await failure('trust-all-proxy',{Proxy__KnownNetworks__0:'0.0.0.0/0'},'Proxy:KnownNetworks');
 await failure('missing-hosts',{AllowedHosts:'*'},'AllowedHosts');
 let app=await start('api',port,env,'production-restored');
 try{
  await app.ready();expect((await get('/health/ready')).status===200,'restored ready');
  const login=await get('/api/auth/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(credentials('Admin'))});expect(login.status===200,'restored Identity login');
  const cookie=login.headers.getSetCookie().find(x=>x.startsWith('.SistemaDocumentos.Auth='));expect(/secure/i.test(cookie)&&/httponly/i.test(cookie)&&/samesite=lax/i.test(cookie),'Production cookie flags');const auth={Cookie:cookie.split(';')[0],'X-SistemaDocs-Request':'1','Content-Type':'application/json'};
  const h=await get('/health/live');expect(h.headers.get('strict-transport-security')?.includes('max-age='),'HSTS forwarded HTTPS');expect(h.headers.get('content-security-policy')?.includes("default-src 'none'"),'API CSP');
  expect((await get('/api/usuarios',{headers:auth})).status===200,'restored users');expect((await get('/api/auditoria',{headers:auth})).status===200,'restored audit');expect((await get('/api/firmantes',{headers:auth})).status===200,'restored signers');
  expect((await get('/openapi/v1.json',{headers:auth})).status===404,'Production OpenAPI hidden');expect((await get('/WeatherForecast',{headers:auth})).status===404,'Production debug hidden');
  const docId=Number(sql('SELECT MAX(DocumentoId) FROM EmisionDocumento',m.database)),token=sql('SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId='+docId,m.database);
  expect((await get('/api/documentos/'+docId+'/pdf',{headers:auth})).status===200,'restored PDF');expect((await get('/api/documentos/'+docId+'/pdf')).status===401,'anonymous PDF 401');expect((await (await get('/api/validacion/documentos/'+token)).json()).esValido,'restored anonymous QR');
  const cors=await get('/api/documentos',{headers:{...auth,Origin:'https://sistemadocs.test'}});expect(cors.headers.get('access-control-allow-origin')==='https://sistemadocs.test','allowed CORS');const denied=await get('/api/documentos',{headers:{...auth,Origin:'https://untrusted.test'}});expect(!denied.headers.has('access-control-allow-origin'),'denied CORS');
  // Expiración corta únicamente en la copia restaurada. No genera documentos.
  const preparedResponse=await get('/api/documentos/preparar',{method:'POST',headers:auth,body:JSON.stringify({publicacionPlantillaId:9,valores:{NOMBRE:'QA expiración aislada'}})});expect(preparedResponse.status===200,'expiring preparation');const prepared=await preparedResponse.json();
  const moved=root+'-unavailable';fs.renameSync(root,moved);
  try{expect((await get('/health/ready')).status===503,'missing storage readiness 503');expect((await get('/health/live')).status===200,'missing storage liveness 200');}finally{fs.renameSync(moved,root);}
  const movedKeys=keys+'-unavailable';fs.renameSync(keys,movedKeys);
  try{expect((await get('/health/ready')).status===503,'missing keys readiness 503');}finally{fs.renameSync(movedKeys,keys);}
  for(let n=0;n<7;n++){const r=await get('/api/auth/login',{method:'POST',headers:{'Content-Type':'application/json','X-Forwarded-For':'198.51.100.9'},body:JSON.stringify({email:'nonexistent.rate@sistema.test',password:'NotAnAccount-123!'})});if(n===6)expect(r.status===429&&r.headers.has('retry-after'),'login rate 429');}
  for(let n=0;n<7;n++){const r=await get('/api/validacion/codigos/INEXISTENTE',{headers:{'X-Forwarded-For':'198.51.100.10'}});if(n===6)expect(r.status===429,'public rate 429');}
  const rows=sql('SELECT (SELECT COUNT(*) FROM Documento),(SELECT COUNT(*) FROM Recurso)',m.database);
  const utc=/Z$|[+-]\d\d:\d\d$/.test(prepared.expiraEn)?prepared.expiraEn:prepared.expiraEn+'Z';
  const remaining=Date.parse(utc)-Date.now();assert(Number.isFinite(remaining),'expiration UTC parse');
  console.log('Production: restauración, permisos, storage y rate limiting OK; esperando expiración controlada.');
  await pause(Math.max(0,remaining)+1500);
  const expired=await get('/api/documentos/generar',{method:'POST',headers:auth,body:JSON.stringify({preparacionId:prepared.preparacionId,pdfBase64:Buffer.from('not-pdf').toString('base64')})});expect(expired.status===404,'expired preparation rejected');expect(sql('SELECT (SELECT COUNT(*) FROM Documento),(SELECT COUNT(*) FROM Recurso)',m.database)===rows,'expired no partial records');
  const logs=fs.readFileSync(app.logPath,'utf8');expect(!logs.includes(token)&&!logs.includes(credentials('Admin').password)&&!logs.includes(restoredConnection)&&!logs.includes('RequestPath'),'logs exclude tokens, passwords, connection and request scopes');
 }finally{await app.stop();}
 app=await start('api',port,{...env,ConnectionStrings__DefaultConnection:restoredConnection.replace(/Port=\d+/i,'Port=1')+';Connection Timeout=2;'},'database-unavailable');
 try{await app.ready();expect((await get('/health/ready')).status===503,'unreachable MySQL readiness 503');expect((await get('/health/live')).status===200,'unreachable MySQL liveness 200');const r=await get('/api/auth/login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(credentials('Admin'))});expect(r.status===500,'DB failure controlled 500');const d=await r.json();expect(!!d.correlationId&&!/SELECT |StackTrace|Password|\\Users\\|sistema_documentos/i.test(JSON.stringify(d)),'DB error sanitized');}finally{await app.stop();}
 app=await start('api',port,{...env,Proxy__KnownProxies__0:'192.0.2.5',Proxy__KnownProxies__1:'192.0.2.6'},'untrusted-proxy');
 try{await pause(1500);expect((await get('/health/live',{headers:{'X-Forwarded-For':'198.51.100.9'}})).status===307,'untrusted forwarded proto ignored');}finally{await app.stop();}
 save('production-config-result.json',{checks:calls.length,calls,restoredDatabase:m.database,realDatabaseServiceStopped:false,databaseFailure:'isolated unreachable port; active MySQL untouched'});console.log(JSON.stringify({checks:calls.length,restoration:'API/Identity/PDF/QR/audit confirmed',faults:'configuration, storage, MySQL, proxy, rates verified'}));
})().catch(require('./helpers.cjs').reportFailure);
