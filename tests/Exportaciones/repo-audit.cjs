// Compara valores sensibles en memoria; jamás imprime secretos/paths configurados.
const h=require('../Produccion/helpers.cjs'),crypto=require('node:crypto');
const git=args=>h.execFileSync('git',args,{cwd:h.repo,encoding:'utf8',windowsHide:true}).trim();
const start='ea7eb52802fbd5a2e0ebce7369efcc1e9c61b014';
const files=new Set([...git(['diff','--name-only',start]).split(/\r?\n/),...git(['ls-files','--others','--exclude-standard']).split(/\r?\n/)].filter(Boolean));
const vendor='backend/SistemaDocumentos.Api/RenderingAssets/pdfjs/';
const values=Object.entries(h.secrets).filter(([key,value])=>/Password|ConnectionStrings|ExecutablePath|KeysPath/i.test(key)&&value.length>=8).map(([,value])=>value);
if(h.config.password?.length>=6)values.push(h.config.password);
for(const db of ['sistema_documentos','sistema_documentos_lotes_qa_20260929'])values.push(...h.sql('SELECT TokenQr,CodigoValidacion FROM EmisionDocumento',db).split(/[\t\r\n]+/).filter(x=>x.length>=32));
for(const file of files){
 h.assert(!/App_Data|secrets\.json|\.(pdf|xlsx?|zip|sql|png|jpe?g|pfx|p12|key|exe|dll)$/i.test(file),'Artefacto privado inesperado');
 if(/\.(ttf|otf|woff2?|pfb)$/i.test(file))h.assert(file.startsWith(vendor+'standard_fonts/'),'Fuente fuera del vendor aprobado');
 const bytes=h.fs.readFileSync(h.path.join(h.repo,file));
 if(!bytes.includes(0)){const text=bytes.toString('utf8').replaceAll('\\\\','\\');h.assert(!values.some(v=>text.includes(v)),'Valor sensible real detectado');h.assert(!/-----BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY-----/.test(text));}
}
for(const license of ['LICENSE','standard_fonts/LICENSE_FOXIT','standard_fonts/LICENSE_LIBERATION'])h.assert(h.fs.existsSync(h.path.join(h.repo,vendor,license)));
const pdfjs=JSON.parse(h.fs.readFileSync(h.path.join(h.repo,vendor,'package.json')));h.assert.equal(pdfjs.version,'5.4.624');h.assert.equal(pdfjs.license,'Apache-2.0');
// Verificar assets vendorizados contra la extracción original de npm si está disponible.
const extracted=h.path.join(h.out,'dependencies','package');
let compared=0;
if(h.fs.existsSync(extracted))for(const file of files){if(!file.startsWith(vendor)||file.endsWith('README.md'))continue;const relative=file.slice(vendor.length);const source=h.path.join(extracted,['pdf.mjs','pdf.worker.mjs'].includes(relative)?'build/'+relative:relative);if(!h.fs.existsSync(source))continue;
 const hash=p=>crypto.createHash('sha256').update(h.fs.readFileSync(p)).digest('hex');h.assert.equal(hash(h.path.join(h.repo,file)),hash(source));compared++;}
h.assert(git(['check-ignore','backend/SistemaDocumentos.Api/App_Data/recursos/plantillas/probe.json']));
h.assert.equal(git(['branch','--show-current']),'develop');h.assert.equal(git(['rev-parse','main']),'a718a1e9e5038d12620ea60b60c70de33a3f8fe3');h.assert.equal(git(['rev-parse','origin/main']),'50f5c186a9f442778592df96cb4af12b54b4a99e');h.assert.equal(git(['rev-parse','origin/develop']),start);
h.save('export-repo-audit-result.json',{files:files.size,noKnownSecretValues:true,noPrivateArtifacts:true,licensedFontsOnly:true,vendorFilesCompared:compared,appDataIgnored:true,mainUnchanged:true,noPush:true});
console.log('Auditoría exportaciones: '+files.size+' archivos, cero secretos/artefactos privados; main y remoto intactos.');
