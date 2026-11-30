// Fixture sintética aislada; no contiene datos institucionales ni credenciales.
import fs from 'node:fs/promises';
import path from 'node:path';
import { createRequire } from 'node:module';
import { pathToFileURL } from 'node:url';
const out=path.resolve(process.argv[2]);
if(out.toLowerCase().includes('source\\repos'))throw Error('QA externa obligatoria');
const require=createRequire(path.join(out,'workbook-entry.mjs'));
const {Workbook,SpreadsheetFile}=await import(pathToFileURL(require.resolve('@oai/artifact-tool')).href);
const workbook=Workbook.create(),sheet=workbook.worksheets.add('Oficios QA');
sheet.getRange('A1:C6').values=[['NOMBRE','CURSO','FECHA'],['María López','Actividad QA','2026-10-02'],['José Hernández','Actividad QA','2026-10-02'],['Ñandú Álvarez','Actividad QA','2026-10-02'],['Ana García','Actividad QA','2026-10-02'],['Miguel Santos QA','Actividad QA','2026-10-02']];
sheet.getRange('A1:C1').format.fill='#173B65';sheet.getRange('A1:C1').format.font.color='#FFFFFF';sheet.getRange('A1:C1').format.font.bold=true;
sheet.getRange('A1:C6').format.columnWidth=26;sheet.freezePanes.freezeRows(1);
workbook.recalculate();
console.log((await workbook.inspect({kind:'region',sheetId:sheet.name,range:'A1:C6',maxChars:1500})).ndjson);
const preview=await workbook.render({sheetName:sheet.name,range:'A1:C6',scale:1,format:'png'});
await fs.writeFile(path.join(out,'oficios-5-workbook.png'),new Uint8Array(await preview.arrayBuffer()));
await (await SpreadsheetFile.exportXlsx(workbook)).save(path.join(out,'oficios-5.xlsx'));
