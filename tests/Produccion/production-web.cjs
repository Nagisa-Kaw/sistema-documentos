// TLS local con certificado Development ya existente. No instala certificados ni cambia trust stores.
const {fs,path,assert,out,sql,credentials,connection,save,start,pause,httpRequest}=require('./helpers.cjs');
const {chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const m=JSON.parse(fs.readFileSync(path.join(out,'backup-manifest.json'))),apiUrl='https://localhost:5238',webUrl='https://localhost:5261';
const common={ASPNETCORE_ENVIRONMENT:'Production',AllowedHosts:'localhost;sistemadocs.test',DataProtection__KeysPath:path.join(m.restored,'DataProtection-Keys'),DataProtection__ProtectionMode:'Dpapi',Proxy__KnownProxies__0:'127.0.0.1',Proxy__KnownProxies__1:'::1'};
(async()=>{
 const api=await start('api',5239,{...common,ASPNETCORE_URLS:apiUrl+';http://localhost:5239',ConnectionStrings__DefaultConnection:connection.replace(/Database=[^;]+/i,'Database='+m.database),Documentos__PublicBaseUrl:webUrl,Storage__RootPath:path.join(m.restored,'App_Data/recursos'),Cors__AllowedOrigins__0:webUrl,Traffic__LoginPerMinute:'100'},'tls-api');
 const web=await start('web',5262,{...common,ASPNETCORE_URLS:webUrl+';http://localhost:5262',Api__BaseUrl:apiUrl,Traffic__LoginPerMinute:'3',Traffic__ValidationPerMinute:'4'},'tls-web');
 const browser=await chromium.launch({channel:'chrome',headless:true});let checks=0;
 const ok=(value,label)=>{assert(value,label);checks++;};
 try{
  await api.ready();await web.ready();
  const context=await browser.newContext(),page=await context.newPage(),errors=[];page.on('pageerror',e=>errors.push(e.message));
  // Sin ignoreHTTPSErrors: el certificado existente debe ser aceptado normalmente.
  const login=await page.goto(webUrl+'/Cuenta/Login');ok(login.status()===200,'HTTPS login');
  // HSTS excluye localhost por defecto en ASP.NET; comprobar host de despliegue simulado con proxy autorizado.
  const hsts=await httpRequest('http://localhost:5262/health/live',{headers:{Host:'sistemadocs.test','X-Forwarded-Proto':'https'}});ok(hsts.headers.get('strict-transport-security')?.includes('max-age'),'Web HSTS');
  await page.locator('#Email').fill(credentials('Admin').email);await page.locator('#Password').fill(credentials('Admin').password);await page.getByRole('button',{name:'Entrar',exact:true}).click();await page.waitForURL(webUrl+'/');
  const cookie=(await context.cookies()).find(x=>x.name==='.SistemaDocumentos.Auth');ok(cookie.secure&&cookie.httpOnly&&cookie.sameSite==='Lax','Secure cookie');
  for(const route of ['/Documentos','/Plantillas','/Usuarios','/Auditoria','/Configuracion/Diagnostico']){ok((await page.goto(webUrl+route)).status()===200,'HTTPS '+route);await page.waitForLoadState('networkidle');ok(!page.url().includes('/Cuenta/Login'),'shared authentication');}
  ok(await page.locator('.settings-list').innerText().then(x=>x.includes('Production')&&x.includes('Disponible')),'Production diagnostic');
  await page.goto(webUrl+'/Plantillas');await page.waitForFunction(()=>window.SistemaDocumentosPlantillasApi?.isReady);ok(true,'HTTPS editor API/CORS');await page.screenshot({path:path.join(out,'editor-production-tls.png'),fullPage:true});
  const docId=Number(sql('SELECT MAX(DocumentoId) FROM EmisionDocumento',m.database)),token=sql('SELECT TokenQr FROM EmisionDocumento WHERE DocumentoId='+docId,m.database);
  ok((await context.request.get(apiUrl+'/api/documentos/'+docId+'/pdf')).status()===200,'HTTPS authorized PDF');
  const anon=await browser.newContext(),publicPage=await anon.newPage();ok((await publicPage.goto(webUrl+'/Validacion/Documento/'+token)).status()===200,'HTTPS public QR');ok((await publicPage.locator('body').innerText()).includes('Documento válido'),'public QR valid');
  for(let i=0;i<6;i++){const r=await anon.request.get(webUrl+'/Validacion');if(i===5)ok(r.status()===429,'Web validation limit');}
  await page.goto(webUrl+'/');await page.locator('form[action="/Cuenta/Logout"] button').click();await page.waitForURL(u=>u.pathname.endsWith('/Cuenta/Login'));ok((await context.request.get(apiUrl+'/api/documentos')).status()===401,'logout API 401');
  const rate=await browser.newContext(),p=await rate.newPage();await p.goto(webUrl+'/Cuenta/Login');const csrf=await p.locator('input[name="__RequestVerificationToken"]').inputValue();
  for(let i=0;i<5;i++){const r=await rate.request.post(webUrl+'/Cuenta/Login',{form:{Email:'noaccount@sistema.test',Password:'RateOnly-NotAnAccount-123!',__RequestVerificationToken:csrf},maxRedirects:0});if(i===4)ok(r.status()===429,'Web login limit');}
  ok(errors.length===0,'no JS errors');await anon.close();await rate.close();save('production-web-result.json',{checks,tls:'existing Development certificate',cookies:'Secure/HttpOnly/Lax',sharedApiWeb:true,javascriptErrors:errors});console.log(JSON.stringify({checks,tls:'API/Web HTTPS and shared Identity passed',javascriptErrors:errors}));
 }finally{await browser.close();await api.stop();await web.stop();}
})().catch(require('./helpers.cjs').reportFailure);
