// Inspección local; compara valores en memoria sin imprimir secretos/tokens.
const {fs,path,repo,out,execFileSync,secrets,sql,save,assert}=require('../Produccion/helpers.cjs');
const git=args=>execFileSync('git',args,{cwd:repo,encoding:'utf8',windowsHide:true}).trim();
const files=new Set([...git(['diff','--name-only','64f5d9c9d719926045d96cb2b55854b724e2e706']).split(/\r?\n/),...git(['ls-files','--others','--exclude-standard']).split(/\r?\n/)].filter(Boolean));
const forbidden=/App_Data|secrets\.json|\.(?:pdf|xlsx|xls|zip|sql|png|jpg|pfx|p12|key|ttf|woff2?|exe|dll)$/i;
assert([...files].every(file=>!forbidden.test(file)),'Archivo sensible o binario en cambios candidatos');
const sensitive=Object.entries(secrets).filter(([key,value])=>/Password|ConnectionStrings|ExecutablePath|KeysPath/i.test(key)&&value.length>=10).map(([,value])=>value);
for(const database of ['sistema_documentos','sistema_documentos_lotes_qa_20260929'])sensitive.push(...sql('SELECT TokenQr,CodigoValidacion FROM EmisionDocumento',database).split(/[\t\r\n]+/).filter(x=>x.length>=32));
for(const file of files){const content=fs.readFileSync(path.join(repo,file),'utf8').replaceAll('\\\\','\\');assert(!sensitive.some(value=>content.includes(value)),'Un valor sensible coincide con un archivo cambiado');}
assert(git(['check-ignore','backend/SistemaDocumentos.Api/App_Data/recursos/plantillas/qa.json']));
assert.equal(git(['rev-parse','main']),'a718a1e9e5038d12620ea60b60c70de33a3f8fe3');
save('repo-audit-result.json',{files:files.size,sensitiveValuesNotPresent:true,appDataIgnored:true,mainUnchanged:true,qaArtifactsOutsideRepo:true});
console.log('Cambios inspeccionados: sin valores sensibles reales ni binarios/QA; App_Data ignorada y main intacto.');
