const h=require('../Produccion/helpers.cjs');
const git=args=>h.execFileSync('git',args,{cwd:h.repo,encoding:'utf8',windowsHide:true}).trim();
const start='3d2cfb98ec4f72e4ac70130f1c4f4fdaaee39b02';
const files=new Set([...git(['diff','--name-only',start]).split(/\r?\n/),...git(['ls-files','--others','--exclude-standard']).split(/\r?\n/)].filter(Boolean));
h.assert([...files].every(file=>!/App_Data|secrets\.json|\.(?:pdf|xlsx?|zip|sql|png|jpe?g|pfx|p12|key|ttf|woff2?|exe|dll)$/i.test(file)));
const values=Object.entries(h.secrets).filter(([k,v])=>/Password|ConnectionStrings|ExecutablePath|KeysPath/i.test(k)&&v.length>=8).map(([,v])=>v);
if(h.config.password?.length>=6)values.push(h.config.password);
for(const db of ['sistema_documentos','sistema_documentos_lotes_qa_20260929']) values.push(...h.sql('SELECT TokenQr,CodigoValidacion FROM EmisionDocumento',db).split(/[\t\r\n]+/).filter(x=>x.length>=32));
for(const file of files){const content=h.fs.readFileSync(h.path.join(h.repo,file),'utf8').replaceAll('\\\\','\\');h.assert(!values.some(value=>content.includes(value)),'Un archivo contiene un valor sensible real');}
h.assert(git(['check-ignore','backend/SistemaDocumentos.Api/App_Data/recursos/plantillas/probe.json']));
h.assert.equal(git(['rev-parse','main']),'a718a1e9e5038d12620ea60b60c70de33a3f8fe3');
h.assert.equal(git(['rev-parse','origin/develop']),start);
h.save('consulta-repo-audit-result.json',{files:files.size,noKnownSecretValues:true,noPrivateBinaries:true,appDataIgnored:true,mainUnchanged:true,remoteAtApprovedLotsCommit:true});
console.log('Archivos auditados: sin secretos/tokens reales, QA ni binarios; main intacto.');
