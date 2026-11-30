const {fs,path,assert,out,credentials,save,pause}=require('../Produccion/helpers.cjs');
const {request}=require(process.env.PLAYWRIGHT_MODULE_PATH||'playwright'),crypto=require('node:crypto');
const api='http://localhost:5145',headers={'X-SistemaDocs-Request':'1'};
(async()=>{const client=await request.newContext();let checks=0;
 async function post(route,data,status=200){const r=await client.post(api+route,{headers,data});assert.equal(r.status(),status);checks++;return r.json();}
 async function upload(name,status=200){const r=await client.post(api+'/api/documentos/lotes/importaciones',{headers,multipart:{archivo:{name:name+'.xlsx',mimeType:'application/octet-stream',buffer:fs.readFileSync(path.join(out,'errors',name+'.xlsx'))}}});assert.equal(r.status(),status);checks++;return r.json();}
 try{await post('/api/auth/login',credentials('Emisor'));
 const imp=await upload('mixto'),configuration={importacionId:imp.id,hoja:imp.hojas[0].nombre,publicacionPlantillaId:1,mapeo:{NOMBRE:0,CURSO:1,FECHA:2,HORAS:3,APROBADO:4}};
 const preview=await post('/api/documentos/lotes/preview',configuration);assert.equal(preview.validas,2);assert.equal(preview.invalidas,4);checks+=2;
 for(const key of ['NOMBRE','FECHA','HORAS','APROBADO']){assert(preview.filas.some(row=>row.errores.some(e=>e.variable===key)));checks++;}
 const missing=await post('/api/documentos/lotes/preview',{...configuration,mapeo:{...configuration.mapeo,NOMBRE:null}});assert.equal(missing.validas,0);checks++;
 await post('/api/documentos/lotes',{idempotencia:crypto.randomUUID(),configuracion:configuration,soloValidas:false},400);
 const file=path.join(out,'errors-lot.json');let lot=fs.existsSync(file)?JSON.parse(fs.readFileSync(file)):null;
 if(!lot){lot=await post('/api/documentos/lotes',{idempotencia:crypto.randomUUID(),configuracion:configuration,soloValidas:true});save('errors-lot.json',lot);await post(`/api/documentos/lotes/${lot.id}/iniciar`,{});}
 let state;for(let i=0;i<180;i++){const r=await client.get(api+'/api/documentos/lotes/'+lot.id);assert.equal(r.status(),200);state=await r.json();if(state.estado==='CompletadoConErrores')break;await pause(1000);}
 assert.equal(state.estado,'CompletadoConErrores');assert.equal(state.exitosas,2);assert.equal(state.fallidas,4);assert.equal(state.reintentables,0);checks+=4;
 await post(`/api/documentos/lotes/${lot.id}/reintentar`,{},409);
 for(const name of ['duplicados','sin-encabezados'])await upload(name,400);
 const empty=await upload('solo-encabezados');const emptyPreview=await post('/api/documentos/lotes/preview',{...configuration,importacionId:empty.id,hoja:empty.hojas[0].nombre});assert.equal(emptyPreview.validas,0);checks++;
 await post('/api/documentos/lotes',{idempotencia:crypto.randomUUID(),configuracion:{...configuration,importacionId:empty.id,hoja:empty.hojas[0].nombre},soloValidas:true},400);
 save('errors-result.json',{checks,validRows:2,invalidRows:4,missingMapping:true,permanentErrorsNotRetried:true,headersRejected:true,emptySheetNoEmission:true});console.log('Errores por fila: 2 válidas / 4 inválidas; tipos, faltantes, encabezados y no retry permanente correctos.');
 }finally{await client.dispose();}
})().catch(require('../Produccion/helpers.cjs').reportFailure);
