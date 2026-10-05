const h=require('../Oficios/helpers.cjs'),{spawn}=require('node:child_process');
const m=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'installation-manifest.json')));
const pwsh=process.env.SISTEMADOCS_QA_PWSH||h.path.join(h.out,'prerequisites/PowerShell-7.6.5/pwsh.exe');
function config(p){const quote=s=>"'"+s.replaceAll("'","''")+"'";return JSON.parse(h.execFileSync(pwsh,['-NoProfile','-Command',`. ${quote(h.path.join(h.repo,'scripts/Operations/Common.ps1'))}; Read-SDConfig ${quote(p)} | ConvertTo-Json -Depth 20 -Compress`],{encoding:'utf8',windowsHide:true}));}
async function start(kind,label){
 const dir=h.path.join(m.package,kind==='Api'?'Api':'Web'),logPath=h.path.join(h.out,label+'-'+kind+'-published.log'),fd=h.fs.openSync(logPath,'a');
 const proc=spawn(h.path.join(dir,'SistemaDocumentos.'+kind+'.exe'),['--environment','Production','--contentRoot',dir,'--sd-config',m.configs[label+kind]],{cwd:h.out,windowsHide:true,env:{...process.env,ASPNETCORE_ENVIRONMENT:'Production'},stdio:['ignore',fd,fd]});h.fs.closeSync(fd);
 proc.on('error',()=>{});
 return {proc,async stop(){if(proc.exitCode===null){proc.kill();await new Promise(resolve=>{proc.once('exit',resolve);setTimeout(resolve,5000);});}}};
}
async function ready(client,url){for(let n=0;n<100;n++){try{const r=await client.get(url,{timeout:5000});if(r.status()===200)return;}catch{}await h.pause(400);}throw Error('Published host readiness timeout');}
module.exports={...h,m,pwsh,config,startPublished:start,ready};
