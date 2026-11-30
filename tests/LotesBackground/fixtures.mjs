import fs from 'node:fs/promises';
import path from 'node:path';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
const require = createRequire(import.meta.url);
const {Workbook,SpreadsheetFile} = await import(pathToFileURL(require.resolve('@oai/artifact-tool',{paths:[process.env.ARTIFACT_NODE_MODULES]})));
const output=path.resolve(process.argv[2]);
if(output.includes('source\\repos'))throw Error('Fixtures fuera del repo');
await fs.mkdir(output,{recursive:true});
for(const count of [10,50,100,1000,2001]){
 const workbook=Workbook.create(),sheet=workbook.worksheets.add('Participantes');
 const rows=[['NOMBRE','CURSO','FECHA','HORAS','APROBADO'],...Array.from({length:count},(_,i)=>[`QA participante ${String(i+1).padStart(4,'0')}`,'Curso QA aislado','2026-09-29',8,true])];
 sheet.getRange(`A1:E${count+1}`).values=rows;sheet.showGridLines=false;sheet.freezePanes.freezeRows(1);
 sheet.getRange(`A1:E${count+1}`).format.font={name:'Arial',size:10};sheet.getRange('A1:E1').format={fill:'#183653',font:{name:'Arial',size:10,bold:true,color:'#ffffff'}};
 sheet.getRange(`A1:B${count+1}`).format.columnWidth=28;sheet.getRange(`C1:E${count+1}`).format.columnWidth=18;
 workbook.recalculate();
 if(count===10){const image=await workbook.render({sheetName:'Participantes',range:'A1:E11',scale:1,format:'png'});await fs.writeFile(path.join(output,'fixture-preview.png'),new Uint8Array(await image.arrayBuffer()));console.log((await workbook.inspect({kind:'region',sheetId:'Participantes',range:'A1:E3',maxChars:1200})).ndjson);}
 const file=await SpreadsheetFile.exportXlsx(workbook);await file.save(path.join(output,`lote-${count}.xlsx`));
}
console.log('Cinco fixtures XLSX sintéticos exportados, fuera de Git.');
