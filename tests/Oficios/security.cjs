// Local pre-commit audit. Output contains counts only, never secret values.
const h=require('./helpers.cjs');
// Also inspect the completed local commits, not only unstaged files after committing.
const phaseBase='fd3b13fd046717003a5510c08935facf0df347a4';
const files=[...new Set([...h.execFileSync('git',['diff','--name-only',phaseBase],{cwd:h.repo,encoding:'utf8'}).trim().split(/\r?\n/),...h.execFileSync('git',['ls-files','--others','--exclude-standard'],{cwd:h.repo,encoding:'utf8'}).trim().split(/\r?\n/)].filter(Boolean))];
const privateValues=Object.entries(h.secrets).filter(([key,value])=>value.length>=6&&/Password|ConnectionStrings|ExecutablePath|KeysPath/i.test(key)).map(([,value])=>value);
if(h.config.password?.length>=6)privateValues.push(h.config.password);
let forbiddenFiles=0,sensitiveMatches=0;
for(const file of files){
 if(/(?:App_Data|DataProtection-Keys|secrets\.json|node_modules|\/bin\/|\/obj\/)/i.test(file)||/\.(?:pdf|png|jpe?g|xlsx?|zip|sql|pfx|p12|woff2?|ttf|otf)$/i.test(file))forbiddenFiles++;
 const text=h.fs.readFileSync(h.path.join(h.repo,file),'utf8');
 for(const value of privateValues)if(text.includes(value))sensitiveMatches++;
 if(/(?<![A-Za-z0-9])[a-f0-9]{48}(?![A-Za-z0-9])|(?<![A-Za-z0-9])[a-f0-9]{64}(?![A-Za-z0-9])/i.test(text)||/-----BEGIN (?:RSA |EC )?PRIVATE KEY-----/.test(text))sensitiveMatches++;
}
h.assert.equal(forbiddenFiles,0);h.assert.equal(sensitiveMatches,0);
h.assert.equal(h.execFileSync('git',['rev-parse','main'],{cwd:h.repo,encoding:'utf8'}).trim(),'a718a1e9e5038d12620ea60b60c70de33a3f8fe3');
h.assert.equal(h.execFileSync('git',['rev-parse','origin/main'],{cwd:h.repo,encoding:'utf8'}).trim(),'50f5c186a9f442778592df96cb4af12b54b4a99e');
h.assert.equal(h.execFileSync('git',['rev-parse','origin/develop'],{cwd:h.repo,encoding:'utf8'}).trim(),'fd3b13fd046717003a5510c08935facf0df347a4');
h.assert(h.execFileSync('git',['check-ignore','backend/SistemaDocumentos.Api/App_Data/recursos/qa.json'],{cwd:h.repo,encoding:'utf8'}).trim());
h.assert.equal(h.execFileSync('git',['diff','--name-only','HEAD','--','backend/SistemaDocumentos.Api/Data/Migrations'],{cwd:h.repo,encoding:'utf8'}).trim(),'');
const result={files:files.length,forbiddenFiles,sensitiveMatches,mainUnchanged:true,originUnchanged:true,appDataIgnored:true,migrationAdded:false,frontendDependencyAdded:'Quill 2.0.3; audit is documented, not advisory-free'};
h.save('oficio-security-result.json',result);console.log(JSON.stringify(result));
