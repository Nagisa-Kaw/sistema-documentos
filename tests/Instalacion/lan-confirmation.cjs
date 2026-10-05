// Correlaciona la emisión real del operador LAN; no crea documentos ni modifica usuarios.
const h=require('./runtime.cjs'),{request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),crypto=require('node:crypto');
(async()=>{const clients=[];try{
 const rows=h.sql('SELECT d.Id,e.Folio,e.TokenQr,e.CodigoValidacion,r.Sha256,(SELECT COUNT(*) FROM DocumentoDato WHERE DocumentoId=d.Id),(SELECT COUNT(*) FROM DocumentoFirma WHERE DocumentoId=d.Id) FROM Documento d JOIN EmisionDocumento e ON e.DocumentoId=d.Id JOIN Recurso r ON r.Id=e.PdfRecursoId JOIN AspNetUsers u ON u.Id=d.CreadoPorUsuarioId WHERE u.Email="lan-installation@sistema.test" ORDER BY d.Id DESC LIMIT 1',h.m.database);
 h.assert(rows,'No se encontró todavía la emisión del operador LAN.');
 const[id,folio,token,code,hash,datos,firmas]=rows.split('\t');h.assert(Number(datos)>0&&Number(firmas)>0,'Datos y firma persistidos');
 const c=await request.newContext({ignoreHTTPSErrors:true});clients.push(c);
 h.assert.equal((await c.post(h.m.api+'/api/auth/login',{headers:{'X-SistemaDocs-Request':'1'},data:h.credentials('Admin')})).status(),200);
 const response=await c.get(h.m.api+'/api/documentos/'+id+'/pdf');h.assert.equal(response.status(),200);
 const pdf=await response.body();h.assert(pdf.subarray(0,5).equals(Buffer.from('%PDF-')));h.assert.equal(crypto.createHash('sha256').update(pdf).digest('hex'),hash.toLowerCase());
 h.fs.writeFileSync(h.path.join(h.out,'lan-emitted.pdf'),pdf);
 const anon=await request.newContext({ignoreHTTPSErrors:true});clients.push(anon);
 for(const route of ['/api/validacion/documentos/'+token,'/api/validacion/codigos/'+code]){
   const r=await anon.get(h.m.api+route);h.assert.equal(r.status(),200);h.assert((await r.json()).esValido);
 }
 h.assert.equal((await anon.get(h.m.api+'/api/documentos/'+id+'/pdf')).status(),401);
 h.save('lan-qr-private.json',{id:Number(id),url:h.m.web+'/Validacion/Documento/'+token});
 h.save('lan-confirmation-result.json',{source:'User confirmation from another physical PC; server-side correlation, not an automated remote-PC test',userReported:{login:true,passwordChange:true,dashboard:true,httpsTrusted:true,pdfDownload:true,publicQrLink:true,manualCode:true,search:true,individualEmission:true},folio,document:Number(id),datos:Number(datos),firmas:Number(firmas),pdfShaVerified:true,anonymousValidation:true,anonymousPdfDenied:true,phoneCameraTested:false,mainWrites:false});
 console.log('LAN issuance correlated: '+folio+'; PDF SHA, persisted data/signature, anonymous validation and protected PDF verified.');
}finally{for(const c of clients)await c.dispose();}})().catch(h.reportFailure);
