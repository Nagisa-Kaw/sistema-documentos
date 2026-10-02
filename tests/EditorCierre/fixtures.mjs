import fs from 'node:fs/promises';
import path from 'node:path';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
const out=path.resolve(process.argv[2]);
const require=createRequire(path.join(out,'fixture-loader.cjs'));
const {Workbook,SpreadsheetFile}=await import(pathToFileURL(require.resolve('@oai/artifact-tool')));
const wb=Workbook.create(),sheet=wb.worksheets.add('Emisiones');
sheet.showGridLines=false;
sheet.getRange('A1:E6').values=[
 ['NOMBRE','CURSO','FECHA','HORAS','APROBADO'],
 ['ANA LÓPEZ','Editor QA','2026-10-02',8,true],
 ['MARÍA FERNANDA GARCÍA LÓPEZ','Editor QA','2026-10-02',8,true],
 ['JOSÉ ANTONIO DE LA PEÑA MUÑOZ HERNÁNDEZ RODRÍGUEZ','Editor QA','2026-10-02',8,true],
 ['ÑANDÚ ÁLVAREZ','Editor QA','2026-10-02',8,true],
 ['Ana María de los Ángeles Martínez del Río López','Editor QA','2026-10-02',8,true]
];
sheet.getRange('A1:E6').format.font={name:'Arial',size:11};
sheet.getRange('A1:E1').format={fill:'#183653',font:{name:'Arial',size:11,bold:true,color:'#ffffff'}};
sheet.getRange('A1:A6').format.columnWidth=72;sheet.getRange('B1:E6').format.columnWidth=18;
sheet.getRange('A1:E6').format.rowHeight=24;
wb.recalculate();
const preview=await wb.render({sheetName:'Emisiones',range:'A1:E6',scale:1});await fs.writeFile(path.join(out,'xlsx-preview.png'),new Uint8Array(await preview.arrayBuffer()));
const xlsx=await SpreadsheetFile.exportXlsx(wb);await xlsx.save(path.join(out,'editor-nombres-5.xlsx'));
console.log('XLSX QA externo: cinco filas tipadas, nombres acentuados.');
