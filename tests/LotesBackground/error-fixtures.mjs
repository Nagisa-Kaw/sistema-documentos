// Artefactos sintéticos exclusivamente fuera del repositorio.
import fs from 'node:fs/promises';
import path from 'node:path';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
const require=createRequire(import.meta.url);
const {Workbook,SpreadsheetFile}=await import(pathToFileURL(require.resolve('@oai/artifact-tool',{paths:[process.env.ARTIFACT_NODE_MODULES]})));
const output=path.resolve(process.argv[2]);
if(output.includes('source\\repos'))throw Error('QA fuera del repo');
await fs.mkdir(output,{recursive:true});
const headers=['NOMBRE','CURSO','FECHA','HORAS','APROBADO'];
const valid=['QA válido mixto','Curso QA','2026-09-29',8,true];
for(const [name,rows] of [
 ['mixto',[headers,valid,['','Curso QA','2026-09-29',8,true],['','','','',''],['QA fecha','Curso QA','fecha inválida',8,true],['QA tipos','Curso QA','2026-09-29','abc','quizás'],['QA válido final','Curso QA','2026-09-29',12,false]]],
 ['duplicados',[['NÓMBRE','nom_bre'],['QA','QA']]],
 ['sin-encabezados',[['','CURSO'],['QA','Curso QA']]],
 ['solo-encabezados',[headers]]
]){
 const workbook=Workbook.create(),sheet=workbook.worksheets.add('Datos');
 sheet.getRange(`A1:${String.fromCharCode(64+rows[0].length)}${rows.length}`).values=rows;
 workbook.recalculate();const file=await SpreadsheetFile.exportXlsx(workbook);await file.save(path.join(output,name+'.xlsx'));
}
console.log('Fixtures de errores preparados fuera del repo.');
