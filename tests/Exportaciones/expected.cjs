const h=require('../Produccion/helpers.cjs');
const manifest=JSON.parse(h.fs.readFileSync(h.path.join(h.out,'export-manifest.json'))),qa=manifest.database;
const urls=new Map(JSON.parse(h.fs.readFileSync(h.path.resolve(h.out,'../2026-09-29-lotes-background/volume-qr-private.json'))).map(x=>[x.id,x.url]));
const lots=[manifest.small,manifest.thousand,manifest.partial].map(lot=>({total:lot.rows,rows:h.sql("SELECT d.Fila,e.DocumentoId,e.Folio,r.Uri,r.Sha256,e.TokenQr FROM LoteDetalle d JOIN EmisionDocumento e ON e.DocumentoId=d.DocumentoId JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE d.LoteId='"+lot.id+"' ORDER BY d.Fila,d.Id",qa).split(/\r?\n/).map(line=>{const[fila,id,folio,uri,sha,token]=line.split('\t');return{fila:Number(fila),id:Number(id),folio,path:h.path.join(manifest.storage,uri),sha,url:urls.get(Number(id)),suffix:'/Validacion/Documento/'+token}})}));
const sample=lots[0].rows[0];h.assert(sample.suffix);
for(const [total,state] of [[100,'Completado'],[6,'CompletadoConErrores']]){
 const id=h.sql("SELECT l.Id FROM Lote l JOIN LoteDetalle d ON d.LoteId=l.Id WHERE l.Estado='"+state+"' GROUP BY l.Id HAVING COUNT(*)="+total+' LIMIT 1',qa);
 const rows=h.sql("SELECT d.Fila,e.DocumentoId,e.Folio,r.Uri,r.Sha256,e.TokenQr FROM LoteDetalle d JOIN EmisionDocumento e ON e.DocumentoId=d.DocumentoId JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE d.LoteId='"+id+"' ORDER BY d.Fila,d.Id",qa).split(/\r?\n/).map(line=>{const[fila,id,folio,uri,sha,token]=line.split('\t');return{fila:Number(fila),id:Number(id),folio,path:h.path.join(manifest.storage,uri),sha,suffix:'/Validacion/Documento/'+token}});
 lots.push({total,rows,stem:'extra-'+total+'-',state});
}
const invalidated=['CANCELADO','REVOCADO'].map(state=>{const[uri,token]=h.sql("SELECT r.Uri,e.TokenQr FROM Documento d JOIN EmisionDocumento e ON e.DocumentoId=d.Id JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE d.Estado='"+state+"' LIMIT 1").split('\t');return{state,path:h.path.join(h.repo,'backend/SistemaDocumentos.Api/App_Data/recursos',uri),suffix:'/Validacion/Documento/'+token};});
h.save('export-expected-private.json',{lots,sample,invalidated});console.log('Referencia privada de filas/folios/SHA/QR preparada fuera de Git.');
