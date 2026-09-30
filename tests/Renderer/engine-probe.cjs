// Probe aislado, sin credenciales, preparación ni contenido de usuarios.
const {fs,path,out,save,repo,assert}=require('../Produccion/helpers.cjs');
const {chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
(async()=>{
 let browser;
 try{
  browser=await chromium.launch({headless:true,channel:'chrome',chromiumSandbox:true});
  console.log('Sandbox launch OK');
  const context=await browser.newContext({offline:true,serviceWorkers:'block'});await context.route('**/*',r=>r.abort());
  const page=await context.newPage();
  await page.setContent(`<meta http-equiv="Content-Security-Policy" content="default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src data:; font-src 'none'; connect-src 'none'; base-uri 'none'; form-action 'none'">`);
  for(const f of ['lib/fabric/fabric.min.js','lib/qrcode/qrcode.js','lib/jspdf/jspdf.umd.min.js','js/documento-renderer.js']){await page.addScriptTag({content:fs.readFileSync(path.join(repo,'web/SistemaDocumentos.Web/wwwroot',f),'utf8')});console.log(f+' loaded');}
  console.log(await page.evaluate(()=>({fabric:!!window.fabric,jsPDF:!!window.jspdf,qr:!!window.qrcode})));
  const blocked=await page.evaluate(async()=>Promise.all(['http://127.0.0.1/private','https://external.test/track','file:///etc/passwd'].map(async url=>{try{await fetch(url);return false;}catch{return true;}})));
  assert(blocked.every(Boolean));save('network-probe-result.json',{sandbox:true,offline:true,csp:true,httpBlocked:true,httpsBlocked:true,fileBlocked:true});console.log('HTTP/HTTPS/file bloqueados: OK');
 }catch(e){save('engine-probe-error.json',{type:e.name,message:e.message});console.error('Probe falló; error local guardado sin datos de usuario');process.exitCode=1;}
 finally{if(browser)await browser.close();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
