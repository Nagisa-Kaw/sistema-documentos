// Muestras históricas complejas ya emitidas: Carta/A4, ambas orientaciones. Solo lectura.
const h=require('../Produccion/helpers.cjs'),{request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright');
(async()=>{let api,c;const samples=[];try{
 const ids=h.sql("SELECT d.Id FROM Documento d JOIN PublicacionPlantilla pp ON pp.Id=d.PublicacionPlantillaId JOIN PlantillaVersion v ON v.Id=pp.PlantillaVersionId JOIN Plantilla p ON p.Id=v.PlantillaId WHERE p.Nombre LIKE 'QA render servidor - fidelidad corregida%' ORDER BY d.Id DESC LIMIT 4").split(/\r?\n/).map(Number);h.assert.equal(ids.length,4);
 api=await h.start('api',5149,{Lotes__WorkerEnabled:'false'},'export-complex-api');await api.ready();c=await request.newContext();
 h.assert.equal((await c.post('http://localhost:5149/api/auth/login',{data:h.credentials('Admin'),headers:{'X-SistemaDocs-Request':'1'}})).status(),200);
 for(const id of ids){const[uri,token]=h.sql('SELECT r.Uri,e.TokenQr FROM EmisionDocumento e JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE e.DocumentoId='+id).split('\t');
  for(const ext of ['png','jpg']){const response=await c.get('http://localhost:5149/api/documentos/'+id+'/'+ext);h.assert.equal(response.status(),200);h.fs.writeFileSync(h.path.join(h.out,'complex-'+id+'.'+ext),await response.body());}
  samples.push({id,path:h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos',uri),suffix:'/Validacion/Documento/'+token});
 }
 h.save('export-complex-private.json',samples);h.save('export-complex-result.json',{samples:4,images:8,noNewDocuments:true});console.log('Complejidad histórica: 4 documentos, 8 imágenes, sin emitir ni modificar.');
 }finally{if(c)await c.dispose();if(api)await api.stop();}})().catch(h.reportFailure);
