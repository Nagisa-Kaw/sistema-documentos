const {fs,path,assert,execFileSync,repo,out,secrets,config,sql,save}=require('./helpers.cjs');
const files=execFileSync('git',['ls-files','-z','--cached','--others','--exclude-standard'],{cwd:repo,encoding:'utf8'}).split('\0').filter(Boolean);
const protectedValues=Object.entries(secrets).filter(([key,value])=>/password/i.test(key)&&value.length>=4).map(([key,value])=>({key,value}));
if(config.password?.length>=4)protectedValues.push({key:'MySQL password',value:config.password});
const tokens=sql('SELECT TokenQr FROM EmisionDocumento').split(/\r?\n/).filter(x=>x.length===64);
const failures=[];
for(const file of files){
 if(/(^|\/)App_Data\/|(^|\/)secrets\.json$|\.(pfx|p12|pdf|xlsx|zip|png|jpg|jpeg)$/i.test(file)&&!file.startsWith('web/SistemaDocumentos.Web/wwwroot/lib/'))failures.push({file,reason:'runtime/secret artifact'});
 const bytes=fs.readFileSync(path.join(repo,file));if(bytes.includes(0))continue;const text=bytes.toString('utf8');
 for(const secret of protectedValues)if(text.includes(secret.value))failures.push({file,reason:secret.key});
 if(tokens.some(token=>text.includes(token)))failures.push({file,reason:'real QR token'});
 if(/-----BEGIN (?:RSA |EC |OPENSSH )?PRIVATE KEY-----/.test(text))failures.push({file,reason:'private key'});
 if(/(?:PasswordHash|SecurityStamp)\s*[:=]\s*["'](?:AQAAAA|CfDJ8)/.test(text))failures.push({file,reason:'Identity credential value'});
}
assert.deepEqual(failures,[],'La revisión solo muestra nombres de archivos y categoría, nunca secretos');
execFileSync('git',['check-ignore','backend/SistemaDocumentos.Api/App_Data/recursos/documentos/qa.pdf'],{cwd:repo,stdio:'pipe'});
save('repository-audit-result.json',{files:files.length,realSecretsFound:0,realQrTokensFound:0,runtimeArtifactsFound:0,appDataIgnored:true});console.log(JSON.stringify({files:files.length,secrets:'no valores reales encontrados',appData:'ignorada',runtimeArtifacts:0}));
