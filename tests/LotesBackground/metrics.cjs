const {fs,path,out,sql,save,assert}=require('../Produccion/helpers.cjs');
const m=JSON.parse(fs.readFileSync(path.join(out,'background-manifest.json'))),database='sistema_documentos_lotes_qa_20260929',id=m.lot1000.id;
const values=sql(`SELECT COUNT(*),COUNT(DISTINCT e.DocumentoId),COUNT(DISTINCT e.Folio),COUNT(DISTINCT e.TokenQr),COUNT(DISTINCT e.PdfRecursoId),
 (SELECT COUNT(*) FROM DocumentoDato v JOIN LoteDetalle l ON l.DocumentoId=v.DocumentoId WHERE l.LoteId='${id}'),
 (SELECT COUNT(*) FROM DocumentoFirma f JOIN LoteDetalle l ON l.DocumentoId=f.DocumentoId WHERE l.LoteId='${id}')
 FROM LoteDetalle l JOIN EmisionDocumento e ON e.DocumentoId=l.DocumentoId JOIN Documento d ON d.Id=e.DocumentoId JOIN Recurso r ON r.Id=e.PdfRecursoId
 WHERE l.LoteId='${id}' AND r.Mime='application/pdf'`,database).split('\t').map(Number);
assert(values.slice(0,5).every(x=>x===1000));assert.equal(values[5],7000);assert.equal(values[6],1000);
const render=sql(`SELECT COUNT(*),AVG(CAST(JSON_UNQUOTE(JSON_EXTRACT(b.DatosNuevos,'$.DuracionMs')) AS DECIMAL(15,3))),MAX(CAST(JSON_UNQUOTE(JSON_EXTRACT(b.DatosNuevos,'$.DuracionMs')) AS DECIMAL(15,3)))
 FROM Bitacora b JOIN LoteDetalle l ON l.DocumentoId=CAST(b.EntidadId AS UNSIGNED) WHERE b.Accion='DocumentoRenderizadoServidor' AND l.LoteId='${id}'`,database).split('\t').map(Number);
assert.equal(render[0],1000);
const samples=m.memorySamples||[],metrics={counts:{documents:values[0],emissions:values[1],uniqueFolios:values[2],uniqueQr:values[3],pdfResources:values[4],documentData:values[5],documentSignatures:values[6]},
 durationSeconds:m.lot1000.seconds,docsPerMinute:60000/m.lot1000.seconds,render:{documents:render[0],averageMs:render[1],maximumMs:render[2]},
 apiSamples:samples.length,apiWorkingSetMaxMiB:Math.max(...samples.map(x=>x.WorkingSet64))/1024/1024,apiPeakWorkingSetMaxMiB:Math.max(...samples.map(x=>x.PeakWorkingSet64))/1024/1024,
 apiObservedCumulativeCpuSecondsMax:Math.max(...samples.map(x=>x.CPU)),peakRendererPerProcess:m.metrics.rendering.peakConcurrency,
 caveat:'Memoria/CPU del proceso API muestreadas; no incluyen Chromium, Web, MySQL ni todo el equipo. Tiempo incluye reinicio y pruebas concurrentes. No SLA.'};
save('volume-metrics.json',metrics);console.log(JSON.stringify(metrics));
