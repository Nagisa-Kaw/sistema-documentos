// Helper QA para consumidores anteriores: nunca prepara/confirma filas desde cliente.
exports.completeLot=async(client,base,id,headers)=>{
 const call=async(route,post=false)=>{const r=await client.fetch(base+route,{method:post?'POST':'GET',data:post?{}:undefined,headers});if(r.status()!==200)throw Error('Lote QA HTTP '+r.status());return r.json();};
 let lot=await call('/api/documentos/lotes/'+id);
 if(['Preparado','Pausado'].includes(lot.estado))lot=await call(`/api/documentos/lotes/${id}/iniciar`,true);
 const start=Date.now();while(lot.estado==='Procesando'&&Date.now()-start<3600000){await new Promise(r=>setTimeout(r,3000));lot=await call('/api/documentos/lotes/'+id);}
 if(!['Completado','CompletadoConErrores'].includes(lot.estado))throw Error('Lote QA no completado: '+lot.estado);
 const rows=[...lot.filas];for(let p=2;p<=lot.paginas;p++)rows.push(...(await call(`/api/documentos/lotes/${id}?pagina=${p}`)).filas);
 return {...lot,filas:rows};
};
