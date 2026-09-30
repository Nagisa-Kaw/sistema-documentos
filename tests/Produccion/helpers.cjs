// Solo QA local; secretos capturados en memoria, nunca en resultados ni argumentos de procesos.
const fs=require('node:fs'),path=require('node:path'),assert=require('node:assert/strict');
const {execFileSync,spawn}=require('node:child_process');
const repo=path.resolve(__dirname,'../..'),out=path.resolve(process.argv[2]||'');
assert(out.toLowerCase()!==repo.toLowerCase()&&!out.toLowerCase().startsWith(repo.toLowerCase()+path.sep),'Usar carpeta de evidencias fuera del repo');
fs.mkdirSync(out,{recursive:true});
const secrets=Object.fromEntries(execFileSync('dotnet',['user-secrets','list','--project',path.join(repo,'backend/SistemaDocumentos.Api')],{encoding:'utf8',windowsHide:true}).trim().split(/\r?\n/).map(s=>{const i=s.indexOf(' = ');return[s.slice(0,i),s.slice(i+3)];}));
const connection=secrets['ConnectionStrings:DefaultConnection'];
const config=Object.fromEntries(connection.split(';').filter(Boolean).map(s=>{const i=s.indexOf('=');return[s.slice(0,i).trim().toLowerCase(),s.slice(i+1)];}));
const mysql='C:/Program Files/MySQL/MySQL Server 8.0/bin/';
const sql=(query,database=config.database)=>execFileSync(mysql+'mysql.exe',['-h',config.server||'127.0.0.1','-P',config.port||'3306','-u',config['user id']||config.user,'-D',database,'--batch','--skip-column-names','-e',query],{encoding:'utf8',windowsHide:true,env:{...process.env,MYSQL_PWD:config.password},maxBuffer:20*1024*1024}).trim();
const credentials=role=>({email:secrets[`DevelopmentUsers:${role}:Email`],password:secrets[`DevelopmentUsers:${role}:Password`]});
const save=(file,data)=>fs.writeFileSync(path.join(out,file),JSON.stringify(data,null,2));
const reportFailure=e=>{const location=String(e.stack||'').match(/tests[\\/][^:\r\n]+:\d+(?::\d+)?/)?.[0]||'verificación';console.error('Prueba fallida ('+e.name+') en '+location+'. No se imprime el call log ni headers.');process.exitCode=1;};
const pause=ms=>new Promise(r=>setTimeout(r,ms));
// Node fetch/undici ignora Host en algunas versiones; http.request permite probar HostFilter de verdad.
const httpRequest=(url,options={})=>new Promise((resolve,reject)=>{
 const req=require('node:http').request(url,{method:options.method||'GET',headers:options.headers||{}},res=>{
  const chunks=[];res.on('data',c=>chunks.push(c));res.on('end',()=>{
   const bytes=Buffer.concat(chunks),get=k=>{const v=res.headers[k.toLowerCase()];return Array.isArray(v)?v.join(', '):v??null;};
   resolve({status:res.statusCode,headers:{get,has:k=>get(k)!==null,getSetCookie:()=>res.headers['set-cookie']||[]},json:async()=>JSON.parse(bytes.toString()),text:async()=>bytes.toString()});
  });
 });req.setTimeout(10000,()=>req.destroy(Error('HTTP test timeout')));req.on('error',reject);if(options.body)req.write(options.body);req.end();
});
async function start(kind,port,env={},label=kind+port){
 const dir=kind==='api'?'backend/SistemaDocumentos.Api':'web/SistemaDocumentos.Web',framework=kind==='api'?'net10.0':'net8.0',name=kind==='api'?'SistemaDocumentos.Api':'SistemaDocumentos.Web';
 const logPath=path.join(out,label+'-'+Date.now()+'.log'),log=fs.openSync(logPath,'wx');
 const proc=spawn('dotnet',[path.join(repo,dir,'bin/Debug',framework,name+'.dll')],{cwd:path.join(repo,dir),windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Development',ASPNETCORE_URLS:'http://localhost:'+port,...env},stdio:['ignore',log,log]});fs.closeSync(log);
 proc.on('error',()=>{});
 return {proc,logPath,async ready(){for(let i=0;i<100;i++){if(proc.exitCode!==null)throw Error(label+' no inició; revisar log local');try{const r=await httpRequest('http://localhost:'+port+'/health/live',{headers:env.ASPNETCORE_ENVIRONMENT==='Production'?{Host:(env.AllowedHosts||'sistemadocs.test').split(';')[0],'X-Forwarded-Proto':'https'}:{}});if(r.status===200)return;}catch{}await pause(100);}throw Error(label+' timeout');},async stop(){if(proc.exitCode===null){proc.kill();await new Promise(r=>{proc.once('exit',r);setTimeout(r,3000);});}}};
}
module.exports={fs,path,assert,execFileSync,repo,out,secrets,connection,config,mysql,sql,credentials,save,pause,start,httpRequest,reportFailure};
