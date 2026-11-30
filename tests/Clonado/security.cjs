// Exact local secrets/tokens compared in memory. Never include any matching content in output.
const h=require('../Oficios/helpers.cjs');
const git=args=>h.execFileSync('git',args,{cwd:h.repo,encoding:'utf8',windowsHide:true}).trim();
const base='ec5880c7e4e4415f9cf96da364257b70b8596093';
const files=[...new Set([...git(['diff','--name-only',base]).split(/\r?\n/),...git(['ls-files','--others','--exclude-standard']).split(/\r?\n/)].filter(Boolean))];
const values=Object.entries(h.secrets).filter(([key,value])=>value.length>=6&&/Password|ConnectionStrings|ExecutablePath|KeysPath/i.test(key)).map(([,value])=>value);
if(h.config.password?.length>=6)values.push(h.config.password);
for(const db of ['sistema_documentos','sistema_documentos_lotes_qa_20260929'])values.push(...h.sql('SELECT TokenQr,CodigoValidacion FROM EmisionDocumento',db).split(/[\t\r\n]+/).filter(x=>x.length>=24));
const scan=(file,buffer)=>{
    h.assert(!/App_Data|secrets\.json|DataProtection|\/bin\/|\/obj\/|node_modules|\.(pdf|png|jpe?g|xlsx?|zip|sql|pfx|p12|key|exe|dll|woff2?|ttf|otf)$/i.test(file),'Private asset must not be versioned');
    const text=buffer.toString('utf8');h.assert(!values.some(v=>text.includes(v)||text.replaceAll('\\\\','\\').includes(v)),'Known private value detected');
    h.assert(!/-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----/.test(text));
};
for(const file of files)scan(file,h.fs.readFileSync(h.path.join(h.repo,file)));
let blobs=0;for(const commit of git(['rev-list',base+'..HEAD']).split(/\r?\n/).filter(Boolean))for(const file of git(['diff-tree','--no-commit-id','--name-only','-r',commit]).split(/\r?\n/).filter(Boolean)){
    const buffer=h.execFileSync('git',['show',commit+':'+file],{cwd:h.repo,windowsHide:true,maxBuffer:10*1024*1024});scan(file,buffer);blobs++;
}
h.assert.equal(git(['rev-parse','main']),'a718a1e9e5038d12620ea60b60c70de33a3f8fe3');h.assert.equal(git(['rev-parse','origin/main']),'50f5c186a9f442778592df96cb4af12b54b4a99e');h.assert.equal(git(['rev-parse','origin/develop']),base);
h.assert(git(['check-ignore','backend/SistemaDocumentos.Api/App_Data/recursos/probe.json']));h.assert.equal(git(['diff','--name-only',base,'--','backend/SistemaDocumentos.Api/Data/Migrations']),'');
const node=process.execPath;for(const file of files.filter(f=>/\.c?js$/.test(f)))h.execFileSync(node,['--check',h.path.join(h.repo,file)],{windowsHide:true});
h.save('clonado-security-result.json',{files:files.length,commitBlobs:blobs,noKnownSecrets:true,noPrivateArtifacts:true,noMigration:true,appDataIgnored:true,mainUnchanged:true,remoteUnchanged:true,noPush:true,jsSyntax:true});
console.log(JSON.stringify({files:files.length,commitBlobs:blobs,sensitiveMatches:0,mainUnchanged:true,noPush:true}));
