// QA local: contraseñas solo en memoria; no guardar cookies, trazas ni respuestas de acceso temporal.
const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const {execFileSync}=require('node:child_process');
const {request,chromium}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
const repo=path.resolve(__dirname,'../..'),out=path.resolve(process.argv[2]);assert(!out.startsWith(repo+path.sep));fs.mkdirSync(out,{recursive:true});
const api='http://localhost:5139',web='http://localhost:5161',headers={'X-SistemaDocs-Request':'1'};
const secrets=Object.fromEntries(execFileSync('dotnet',['user-secrets','list','--project',path.join(repo,'backend/SistemaDocumentos.Api')],{encoding:'utf8'}).trim().split(/\r?\n/).map(s=>{const n=s.indexOf(' = ');return[s.slice(0,n),s.slice(n+3)];}));
const cfg=Object.fromEntries(secrets['ConnectionStrings:DefaultConnection'].split(';').filter(Boolean).map(s=>{const i=s.indexOf('=');return[s.slice(0,i).trim().toLowerCase(),s.slice(i+1)];}));
const sql=s=>execFileSync('C:/Program Files/MySQL/MySQL Server 8.0/bin/mysql.exe',['-h','127.0.0.1','-P','3306','-u',cfg['user id']||cfg.user,'-D','sistema_documentos','--batch','--skip-column-names','-e',s],{encoding:'utf8',env:{...process.env,MYSQL_PWD:cfg.password}}).trim();
let checks=0;const contexts=[],tempValues=[],jsErrors=[];
const context=async()=>{const c=await request.newContext();contexts.push(c);return c;};
async function call(c,p,method='GET',data,status=200){const r=await c.fetch(api+p,{method,data,headers});assert.equal(r.status(),status,`${method} ${p} HTTP ${r.status()} (esperado ${status})`);checks++;return status===204||status===401?null:r.json().catch(()=>null);}
const login=(c,email,password,status=200)=>call(c,'/api/auth/login','POST',{email,password},status);
const dev=(c,role='Admin')=>login(c,secrets[`DevelopmentUsers:${role}:Email`],secrets[`DevelopmentUsers:${role}:Password`]);
const password=()=>crypto.randomBytes(24).toString('base64url')+'Aa9!';
const pause=ms=>new Promise(r=>setTimeout(r,ms));
(async()=>{
 const admin=await context();const me=await dev(admin);
 // Smoke de consultas antes de generar cuentas; detecta errores de traducción SQL.
 const first=await call(admin,'/api/auditoria');assert(first.total>0);await call(admin,'/api/auditoria/opciones');await call(admin,'/api/usuarios');
 for(const role of ['Anonimo','Disenador','Emisor','Consulta','Admin']){const c=await context();if(role!=='Anonimo')await dev(c,role);const status=role==='Anonimo'?401:role==='Admin'?200:403;for(const p of ['/api/usuarios','/api/usuarios/roles','/api/auditoria','/api/auditoria/opciones'])await call(c,p,'GET',undefined,status);if(role!=='Admin'){await call(c,'/api/usuarios','POST',{},status);await call(c,`/api/usuarios/${me.id}/estado`,'POST',{},status);}console.log(role+': permisos Usuarios/Auditoría correctos');}
 const fresh=()=>call(admin,'/api/usuarios/'+me.id);
 for(const [kind,extra]of[['estado',{activo:false}],['roles',{rol:'Consulta'}]]){const u=await fresh();await call(admin,`/api/usuarios/${me.id}/${kind}`,'POST',{version:u.version,confirmado:true,...extra},409);}
 assert.equal(sql("SELECT COUNT(DISTINCT u.Id) FROM AspNetUsers u JOIN AspNetUserRoles ur ON ur.UserId=u.Id JOIN AspNetRoles r ON r.Id=ur.RoleId WHERE u.Activo=1 AND r.Name='Administrador'"),'1');
 const browser=await chromium.launch({channel:'chrome',headless:true});
 try{
  const bctx=await browser.newContext({viewport:{width:1440,height:1000}}),page=await bctx.newPage();page.on('pageerror',e=>jsErrors.push(e.message));
  async function webLogin(p,email,pass){await p.goto(web+'/Cuenta/Login');await p.locator('#Email').fill(email);await p.locator('#Password').fill(pass);await p.getByRole('button',{name:'Entrar',exact:true}).click();await p.waitForURL(u=>!u.pathname.endsWith('/Login'));}
  await webLogin(page,secrets['DevelopmentUsers:Admin:Email'],secrets['DevelopmentUsers:Admin:Password']);
  await page.goto(web+'/Usuarios');await page.locator('#usersApp[aria-busy="false"]').waitFor();assert(await page.locator('#usersRows tr').count()>0);
  const manifestPath=path.join(out,'manifest.json'),manifest=fs.existsSync(manifestPath)?JSON.parse(fs.readFileSync(manifestPath)):{};
  const isNew=!manifest.userId,email=manifest.email||`emisor.qa.${Date.now()}@sistema.test`;let created;
  if(isNew){await page.locator('#newUser').click();await page.locator('#userEmail').fill(email);await page.locator('#userRole').selectOption('Emisor');
    const response=page.waitForResponse(r=>r.url()===api+'/api/usuarios'&&r.request().method()==='POST');await page.locator('#userCreateSave').click();const createdResponse=await response;assert.equal(createdResponse.status(),201);created=await createdResponse.json();
  }else{await page.locator(`[data-user="${manifest.userId}"]`).click();await page.locator('#userDetailModal.show').waitFor();await page.locator('#userConfirmed').check();const response=page.waitForResponse(r=>r.url().endsWith('/restablecer-password'));await page.locator('#userReset').click();const resetResponse=await response;assert.equal(resetResponse.status(),200);created=await resetResponse.json();}
  const id=created.usuario.id;let pass=created.passwordTemporal;tempValues.push(pass);manifest.userId=id;manifest.email=email;fs.writeFileSync(manifestPath,JSON.stringify(manifest,null,2));
  await page.locator('#userSecretModal.show').waitFor();assert((await page.locator('#userTemporaryPassword').inputValue())===pass,'La contraseña presentada no coincide');await page.locator('#userSecretModal [data-bs-dismiss]').click();await page.locator('#userSecretModal').waitFor({state:'hidden'});await page.waitForFunction(()=>document.querySelector('#userTemporaryPassword').value==='');
  assert(created.usuario.debeCambiarPassword);if(isNew)assert.equal(created.usuario.ultimoAccesoUtc,null);assert(created.usuario.creadoEnUtc);assert.deepEqual(created.usuario.roles,['Emisor']);
  const getUser=()=>call(admin,'/api/usuarios/'+id);
  const change=async(kind,extra,status=200)=>{const u=await getUser();return call(admin,`/api/usuarios/${id}/${kind}`,'POST',{version:u.version,confirmado:true,...extra},status);};
  await call(admin,'/api/usuarios','POST',{email,rol:'Emisor'},409);await call(admin,'/api/usuarios','POST',{email:'rol-invalido.qa@sistema.test',rol:'Root'},400);
  const qctx=await browser.newContext(),qp=await qctx.newPage();qp.on('pageerror',e=>jsErrors.push(e.message));await webLogin(qp,email,pass);assert(qp.url().endsWith('/Cuenta/CambiarPassword'));const qa=qctx.request;
  await call(qa,'/api/documentos','GET',undefined,403);await qp.goto(web+'/Documentos');assert(qp.url().endsWith('/Cuenta/CambiarPassword'));await call(qa,'/api/auth/me');
  const access=(await getUser()).ultimoAccesoUtc;assert(access);await call(qa,'/api/auth/me');assert.equal((await getUser()).ultimoAccesoUtc,access);
  const csrf=await qa.post(web+'/Cuenta/CambiarPassword',{form:{Actual:pass,Nueva:password(),Confirmacion:'invalid'}});assert.equal(csrf.status(),400);
  let next=password();await qp.locator('#Actual').fill(pass);await qp.locator('#Nueva').fill(next);await qp.locator('#Confirmacion').fill(next);await qp.getByRole('button',{name:'Cambiar contraseña',exact:true}).click();await qp.waitForURL(web+'/');pass=next;
  assert.equal((await getUser()).debeCambiarPassword,false);await call(qa,'/api/documentos');
  const spare=await context();await login(spare,email,pass);next=password();await call(qa,'/api/auth/cambiar-password','POST',{actual:pass,nueva:next,confirmacion:next},204);pass=next;await call(spare,'/api/documentos','GET',undefined,401);await call(qa,'/api/documentos');
  await change('estado',{activo:false});await call(qa,'/api/documentos','GET',undefined,401);await login(qa,email,pass,401);await qp.goto(web+'/Documentos');assert(qp.url().includes('/Cuenta/Login'));
  await change('estado',{activo:true});await login(qa,email,pass);await call(qa,'/api/documentos');
  await change('roles',{rol:'Consulta'});await call(qa,'/api/documentos','GET',undefined,401);await login(qa,email,pass);await call(qa,'/api/documentos');await call(qa,'/api/documentos/preparar','POST',{},403);
  await change('roles',{rol:'Diseñador'});await login(qa,email,pass);await call(qa,'/api/plantillas');await call(qa,'/api/documentos','GET',undefined,403);
  await change('roles',{rol:'Emisor'});await login(qa,email,pass);
  const version=(await getUser()).version;const results=await Promise.all([false,true].map(activo=>admin.post(api+`/api/usuarios/${id}/estado`,{headers,data:{version,confirmado:true,activo}})));assert.deepEqual(results.map(r=>r.status()).sort(),[200,409]);checks+=2;await change('estado',{activo:true});await login(qa,email,pass);
  const reset=await change('restablecer-password',{});tempValues.push(reset.passwordTemporal);await call(qa,'/api/documentos','GET',undefined,401);await login(qa,email,pass,401);await login(qa,email,reset.passwordTemporal);await call(qa,'/api/documentos','GET',undefined,403);next=password();await call(qa,'/api/auth/cambiar-password','POST',{actual:reset.passwordTemporal,nueva:next,confirmacion:next},204);pass=next;
  const lastAccess=(await getUser()).ultimoAccesoUtc;for(let n=0;n<5;n++)await login(spare,email,password(),401);await login(spare,email,pass,401);const locked=await getUser();assert(locked.bloqueadoHasta);assert.equal(locked.ultimoAccesoUtc,lastAccess);
  const unlocked=await change('restablecer-password',{});tempValues.push(unlocked.passwordTemporal);await login(qa,email,unlocked.passwordTemporal);next=password();await call(qa,'/api/auth/cambiar-password','POST',{actual:unlocked.passwordTemporal,nueva:next,confirmacion:next},204);pass=next;assert.equal((await getUser()).bloqueadoHasta,null);
  const headerless=await qa.post(api+'/api/auth/cambiar-password',{data:{actual:pass,nueva:password(),confirmacion:'x'}});assert.equal(headerless.status(),403);
  // Una emisión QA real; no repetir volúmenes. Documento y PDF quedan fuera del repo.
  await qp.goto(web+'/Documentos');await qp.waitForFunction(()=>!!window.DocumentoRenderer);
  if(!manifest.document){const prepared=await call(qa,'/api/documentos/preparar','POST',{publicacionPlantillaId:9,valores:{NOMBRE:'QA Administración de cuentas'}});const pdf=await qp.evaluate(async p=>{const r=await window.DocumentoRenderer.renderPdf(p);return r;},prepared);const doc=await call(qa,'/api/documentos/generar','POST',{preparacionId:prepared.preparacionId,pdfBase64:pdf},201);manifest.document={id:doc.id,folio:doc.folio};}
  manifest.userId=id;manifest.email=email;fs.writeFileSync(manifestPath,JSON.stringify(manifest,null,2));
  const doc=await call(admin,'/api/documentos/'+manifest.document.id),pdf=await admin.get(api+`/api/documentos/${doc.id}/pdf`);assert.equal(pdf.status(),200);assert((await pdf.body()).subarray(0,4).toString()==='%PDF');fs.writeFileSync(path.join(out,'documento-usuarios-qa.pdf'),await pdf.body());
  const anon=await context();assert((await call(anon,'/api/validacion/codigos/'+doc.codigoValidacion)).esValido);
  // Todas las fuentes, filtros y corte estable mientras llegan eventos nuevos.
  const events=await call(admin,'/api/auditoria?buscar='+id+'&tamano=100');
  // El historial crece al repetir QA: el evento de creación puede quedar fuera de la primera página.
  for(const action of ['UsuarioCreado','UsuarioRolCambiado','UsuarioAccesoRestablecido','UsuarioActivado','UsuarioDesactivado','UsuarioPasswordCambiado','LoginExitoso','LoginFallido']){
    const filtered=await call(admin,'/api/auditoria?buscar='+id+'&accion='+action+'&tamano=25');assert(filtered.total>0,action);assert(filtered.items.every(x=>x.accion===action));
  }
  const emitted=await call(admin,'/api/auditoria?accion=DocumentoEmitido&buscar='+doc.folio);assert.equal(emitted.total,1);
  const a=await call(admin,'/api/auditoria?tamano=25'),b=await call(admin,'/api/auditoria?tamano=25&pagina=2&corte='+encodeURIComponent(a.corte));assert(!a.items.some(x=>b.items.some(y=>x.fuente===y.fuente&&x.id===y.id)));const again=await call(admin,'/api/auditoria?tamano=25&corte='+encodeURIComponent(a.corte));assert.deepEqual(a.items,again.items);
  for(const x of [...a.items,...b.items]){const detail=await call(admin,`/api/auditoria/${x.fuente}/${x.id}`);assert(!/passwordHash|securityStamp|concurrencyStamp|tokenQr|cookie|authorization|tokenHash/i.test(JSON.stringify(detail)));}
  const filtered=await call(admin,`/api/auditoria?usuario=${id}&accion=LoginFallido&entidad=Autenticacion&resultado=Rechazado&desde=2020-01-01T00:00:00Z&hasta=2099-01-01T00:00:00Z`);assert(filtered.total>=5);assert(filtered.items.every(x=>x.usuarioId===id&&x.accion==='LoginFallido'));
  await call(admin,'/api/auditoria?tamano=500','GET',undefined,400);await call(admin,'/api/auditoria?desde=2099-01-01&hasta=2000-01-01','GET',undefined,400);
  const readonly=await admin.delete(api+'/api/auditoria/Bitacora/'+events.items[0].id,{headers});assert.equal(readonly.status(),405);
  const noLeak=JSON.stringify(await getUser())+sql('SELECT CONCAT_WS(" ", Accion, Detalle, DatosAnteriores, DatosNuevos) FROM Bitacora');for(const value of tempValues)assert(!noLeak.includes(value));assert(!/passwordHash|securityStamp|concurrencyStamp/i.test(JSON.stringify(await getUser())));
  assert.equal(sql(`SELECT Activo FROM AspNetUsers WHERE Id='plantillas-integration-system'`),'0');
  await call(qa,'/api/auth/logout','POST',undefined,204);await call(qa,'/api/documentos','GET',undefined,401);
  await page.goto(web+'/Usuarios');await page.locator('#usersApp[aria-busy="false"]').waitFor();await page.locator(`[data-user="${id}"]`).click();await page.locator('#userDetailModal.show').waitFor();await pause(400);assert((await page.locator('#userHistory').innerText()).includes('Usuario'));await page.screenshot({path:path.join(out,'usuario-detalle.png'),fullPage:true});await page.locator('#userDetailModal [data-bs-dismiss]').click();
  for(const route of ['/','/Documentos','/Plantillas','/Configuracion','/Validacion','/Firmantes','/Documentos/Masiva','/Instituciones','/TiposDocumento','/Auditoria']){assert.equal((await page.goto(web+route)).status(),200);await page.waitForLoadState('networkidle');checks++;}
  await page.locator('#auditApp[aria-busy="false"]').waitFor();await page.screenshot({path:path.join(out,'auditoria-desktop.png'),fullPage:true});await page.locator('#auditAction').selectOption('LoginExitoso');await page.locator('#auditFilters button[type=submit]').click();await pause(300);await page.locator('#auditApp[aria-busy="false"]').waitFor();assert((await page.locator('#auditRows').innerText()).includes('LoginExitoso'));
  await page.setViewportSize({width:390,height:844});await pause(400);await page.screenshot({path:path.join(out,'auditoria-mobile.png'),fullPage:true});assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
  await page.goto(web+'/Usuarios?openModal=nuevoUsuarioModal');await page.locator('#usersApp[aria-busy="false"]').waitFor();await page.locator('#userCreateModal.show').waitFor();await pause(400);await page.screenshot({path:path.join(out,'usuarios-mobile.png'),fullPage:true});assert(await page.evaluate(()=>document.documentElement.scrollWidth<=innerWidth+1));
  assert.deepEqual(jsErrors,[]);const result={checks,userId:id,document:manifest.document,security:'401/403/409, sesiones, lockout, reset, antiforgery OK',audit:'fuentes, filtros, corte, paginación y privacidad OK',ui:'desktop/móvil, contraseña mostrada una vez, cambio obligatorio OK',javascriptErrors:0};fs.writeFileSync(path.join(out,'accounts-result.json'),JSON.stringify(result,null,2));console.log(JSON.stringify(result));
 }finally{await browser.close();}
})().catch(e=>{console.error(e.stack);process.exitCode=1;}).finally(async()=>{for(const c of contexts)await c.dispose();});
