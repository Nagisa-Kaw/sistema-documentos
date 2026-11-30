// Public package metadata/advisory audit only. No project secrets are loaded.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const out=path.resolve(process.argv[2]),repo=path.resolve(__dirname,'../..');
if(out.startsWith(repo+path.sep))throw Error('Evidencia externa');
(async()=>{
 const metadata=await(await fetch('https://registry.npmjs.org/quill/2.0.3')).json();
 const tarball=fs.readFileSync(path.join(out,'vendor/quill-2.0.3.tgz'));
 const [algorithm,expected]=metadata.dist.integrity.split('-');const actual=crypto.createHash(algorithm).update(tarball).digest('base64');
 if(actual!==expected||metadata.version!=='2.0.3'||metadata.license!=='BSD-3-Clause')throw Error('Integridad/licencia de dependencia');
 const source=path.join(out,'vendor/package'),target=path.join(repo,'web/SistemaDocumentos.Web/wwwroot/lib/quill');
 for(const file of ['quill.js','quill.snow.css','quill.js.LICENSE.txt','LICENSE'])if(!fs.readFileSync(path.join(source,file==='LICENSE'?'':'dist',file)).equals(fs.readFileSync(path.join(target,file))))throw Error('Asset no corresponde a distribución');
 const packages=[['quill','2.0.3'],['eventemitter3','5.0.1'],['lodash-es','4.17.21'],['parchment','3.0.0'],['quill-delta','5.1.0']];
 const response=await fetch('https://api.osv.dev/v1/querybatch',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({queries:packages.map(([name,version])=>({package:{name,ecosystem:'npm'},version}))}),signal:AbortSignal.timeout(30000)});
 if(!response.ok)throw Error('Advisory audit unavailable');const results=await response.json();
 const audit=packages.map(([name,version],i)=>({name,version,advisories:(results.results[i].vulns||[]).map(x=>x.id)}));
 fs.writeFileSync(path.join(out,'oficio-dependency-audit.json'),JSON.stringify({time:new Date().toISOString(),license:metadata.license,officialDistributionIntegrity:true,assetsExact:true,audit,note:'Transitive versions audited are minimum declared versions. Exact transitive build lock is not shipped in this npm artifact; this is not a complete resolved SBOM.'},null,2));
 console.log(JSON.stringify({integrity:true,assetsExact:true,packagesAudited:audit.length,advisories:audit.reduce((n,p)=>n+p.advisories.length,0)}));
})().catch(e=>{console.error(e.message);process.exitCode=1;});
