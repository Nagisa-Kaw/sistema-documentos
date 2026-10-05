const h=require('./runtime.cjs');
try{
 const tracked=h.execFileSync('git',['ls-files'],{cwd:h.repo,encoding:'utf8'}).trim().split(/\r?\n/);
 const added=h.execFileSync('git',['ls-files','--others','--exclude-standard'],{cwd:h.repo,encoding:'utf8'}).trim().split(/\r?\n/).filter(Boolean);
 const files=[...new Set([...tracked,...added])];
 const reviewBase=process.env.SISTEMADOCS_REVIEW_BASE||'e4c6c9a46e49852f8e3615bfc759f82770a7ed16';
 const newFiles=[...new Set(added.concat(h.execFileSync('git',['diff',reviewBase,'--name-only'],{cwd:h.repo,encoding:'utf8'}).trim().split(/\r?\n/).filter(Boolean)))];
 for(const name of files)h.assert(!/(^|\/)(App_Data|publish|artifacts|ms-playwright)(\/|$)|(^|\/)secrets\.json$|\.(sdc|pfx|p12|sql|zip|pdf)$/i.test(name),name);
 const secrets=[...Object.entries(h.secrets).filter(([k,v])=>/password|connectionstrings/i.test(k)&&v.length>=8).map(([k,v])=>v)];
 for(const p of [h.m.configs.serviceApi,h.m.configs.serviceWeb,h.m.configs.freshApi,h.m.configs.migrations,h.m.configs.qaCredentials]){
   const config=h.config(p);for(const[k,v]of Object.entries(config.settings||{}))if(/password|connectionstrings/i.test(k)&&String(v).length>=8){secrets.push(v);if(k.startsWith('ConnectionStrings')){const pass=/Password=([^;]+)/i.exec(v)?.[1];if(pass)secrets.push(pass);}}
   if(config.qa?.password)secrets.push(config.qa.password);
 }
 const smoke=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'service-smoke-manifest.json')));for(const item of smoke.qr){secrets.push(item.url,item.code);}
 const access=h.path.join(h.out,'lan-access/acceso-qa.txt');
 if(h.fs.existsSync(access))for(const line of h.fs.readFileSync(access,'utf8').split(/\r?\n/))if(/^(Contraseña temporal|QR de prueba|Código manual): /.test(line))secrets.push(line.slice(line.indexOf(': ')+2));
 const lan=h.path.join(h.out,'lan-qr-private.json');if(h.fs.existsSync(lan)){const url=JSON.parse(h.fs.readFileSync(lan)).url;secrets.push(url,url.slice(url.lastIndexOf('/')+1));}
 const ignored=h.execFileSync('git',['check-ignore','backend/SistemaDocumentos.Api/App_Data/recursos/qa.pdf','artifacts/release/manifest.json','private.sdc'],{cwd:h.repo,encoding:'utf8'}).trim().split(/\r?\n/);h.assert.equal(ignored.length,3);
 for(const file of newFiles){const bytes=h.fs.readFileSync(h.path.join(h.repo,file));h.assert(!bytes.includes(0),'Binary not allowed: '+file);const contents=bytes.toString('utf8');for(const value of secrets)h.assert(!contents.includes(value),'Sensitive match in '+file);}
 const logs=h.fs.readdirSync(h.out).filter(n=>n.endsWith('-published.log')).map(n=>h.path.join(h.out,n));
 for(const dir of ['logs-fresh','logs-restore','logs-service']){const p=h.path.join(h.out,dir);if(h.fs.existsSync(p))for(const name of h.fs.readdirSync(p))logs.push(h.path.join(p,name));}
 for(const file of logs){const text=h.fs.readFileSync(file,'utf8');for(const value of secrets)h.assert(!text.includes(value),'Sensitive match in runtime log');}
 h.assert(!newFiles.some(x=>x.includes('/Migrations/')),'Unexpected migration');
 h.assert.equal(h.execFileSync('git',['rev-parse','main'],{cwd:h.repo,encoding:'utf8'}).trim(),'a718a1e9e5038d12620ea60b60c70de33a3f8fe3');
 h.assert.equal(h.execFileSync('git',['rev-parse','origin/main'],{cwd:h.repo,encoding:'utf8'}).trim(),'50f5c186a9f442778592df96cb4af12b54b4a99e');
 h.save('repository-result.json',{reviewBase,newFiles:newFiles.length,sensitiveValuesChecked:secrets.length,runtimeLogsChecked:logs.length,noPrivateArtifacts:true,ignoreRules:true,noMigration:true,mainIntact:true,noPush:true});console.log('Repository audit: '+newFiles.length+' changed/new source files; sensitive/runtime artifacts excluded, main unchanged.');
}catch(e){h.reportFailure(e);}
