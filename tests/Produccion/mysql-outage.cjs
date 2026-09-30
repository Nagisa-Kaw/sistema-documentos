const {fs,path,assert,execFileSync,repo,out,connection,start,httpRequest,save}=require('./helpers.cjs');
const m=JSON.parse(fs.readFileSync(path.join(out,'backup-manifest.json')));
(async()=>{
 const env={ASPNETCORE_ENVIRONMENT:'Production',ConnectionStrings__DefaultConnection:connection.replace(/Database=[^;]+/i,'Database='+m.database),AllowedHosts:'sistemadocs.test',Documentos__PublicBaseUrl:'https://sistemadocs.test',Storage__RootPath:path.join(m.restored,'App_Data/recursos'),DataProtection__KeysPath:path.join(m.restored,'DataProtection-Keys'),DataProtection__ProtectionMode:'Dpapi',Cors__AllowedOrigins__0:'https://sistemadocs.test',Proxy__KnownProxies__0:'127.0.0.1',Proxy__KnownProxies__1:'::1'};
 const api=await start('api',5239,env,'mysql-real-outage');
 try{
  await api.ready();
  const exe=process.env.POWERSHELL_TEST_PATH||'C:/Users/Jorge/.cache/codex-runtimes/codex-primary-runtime/dependencies/native/powershell/pwsh.exe';
  const result=JSON.parse(execFileSync(exe,['-NoProfile','-File',path.join(repo,'tests/Produccion/mysql-outage.ps1'),'-ApiBaseUrl','http://localhost:5239'],{encoding:'utf8',windowsHide:true,maxBuffer:1024*1024}));
  assert(result.mysqlRestored,'MySQL debe quedar activo');
  const ready=await httpRequest('http://localhost:5239/health/ready',{headers:{Host:'sistemadocs.test','X-Forwarded-Proto':'https'}});assert.equal(ready.status,200);
  save('mysql-outage-result.json',result);console.log(JSON.stringify(result));
 }finally{await api.stop();}
})().catch(require('./helpers.cjs').reportFailure);
