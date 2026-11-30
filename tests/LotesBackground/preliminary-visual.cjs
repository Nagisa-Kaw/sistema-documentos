const {fs,path,out,sql,execFileSync}=require('../Produccion/helpers.cjs');
const lot=JSON.parse(fs.readFileSync(path.join(out,'background-manifest.json'))).lot1000.id;
const uri=sql(`SELECT r.Uri FROM LoteDetalle d JOIN EmisionDocumento e ON e.DocumentoId=d.DocumentoId JOIN Recurso r ON r.Id=e.PdfRecursoId WHERE d.LoteId='${lot}' ORDER BY d.Fila LIMIT 1`,'sistema_documentos_lotes_qa_20260929');
execFileSync('pdftoppm',['-f','1','-singlefile','-scale-to','1100','-png',path.join(out,'storage',uri),path.join(out,'volume-first-preview')],{windowsHide:true,stdio:'pipe'});
console.log('Primera página QA renderizada para revisión visual, sin OCR.');
