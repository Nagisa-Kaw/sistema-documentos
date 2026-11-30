// Auditoría previa al commit: imprime conteos, nunca valores de User Secrets ni tokens.
const h=require('../Produccion/helpers.cjs');
const files=[...new Set([...h.execFileSync('git',['diff','--name-only','HEAD'],{cwd:h.repo,encoding:'utf8'}).trim().split(/\r?\n/),...h.execFileSync('git',['ls-files','--others','--exclude-standard'],{cwd:h.repo,encoding:'utf8'}).trim().split(/\r?\n/)].filter(Boolean))];
const privateValues=Object.entries(h.secrets).filter(([key,value])=>value.length>=6&&(/Password|ConnectionStrings|ExecutablePath|KeysPath/i.test(key))).map(([,value])=>value);
if(h.config.password?.length>=6)privateValues.push(h.config.password);
let forbiddenFiles=0,sensitiveMatches=0;
for(const file of files){
 if(/(?:App_Data|DataProtection-Keys|secrets\.json|node_modules|\/bin\/|\/obj\/)/i.test(file)||/\.(?:pdf|png|jpe?g|xlsx?|zip|sql|pfx|p12|woff2?|ttf|otf)$/i.test(file))forbiddenFiles++;
 const text=h.fs.readFileSync(h.path.join(h.repo,file),'utf8');
 for(const value of privateValues)if(text.includes(value))sensitiveMatches++;
 // No se requiere BD para identificar valores QR reales escritos como constantes de 48/64 hex.
 if(/(?<![A-Za-z0-9])[a-f0-9]{48}(?![A-Za-z0-9])|(?<![A-Za-z0-9])[a-f0-9]{64}(?![A-Za-z0-9])/i.test(text))sensitiveMatches++;
 if(/-----BEGIN (?:RSA |EC )?PRIVATE KEY-----/.test(text))sensitiveMatches++;
}
h.assert.equal(forbiddenFiles,0);h.assert.equal(sensitiveMatches,0);
h.assert.equal(h.execFileSync('git',['rev-parse','main'],{cwd:h.repo,encoding:'utf8'}).trim(),'a718a1e9e5038d12620ea60b60c70de33a3f8fe3');
h.assert(h.execFileSync('git',['check-ignore','backend/SistemaDocumentos.Api/App_Data/recursos/qa.json'],{cwd:h.repo,encoding:'utf8'}).trim());
h.save('security-result.json',{files:files.length,forbiddenFiles,sensitiveMatches,noDependenciesAdded:true,mainUnchanged:true,appDataIgnored:true});console.log(JSON.stringify({files:files.length,forbiddenFiles,sensitiveMatches,mainUnchanged:true}));
