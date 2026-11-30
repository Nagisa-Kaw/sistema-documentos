// Importa y renderiza el .xlsx de la API; no lo reescribe ni sustituye su contenido.
import fs from 'node:fs/promises';
import path from 'node:path';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
const out=path.resolve(process.argv[2]);
const runtime=createRequire(path.join(out,'qa-loader.cjs'));
const {FileBlob,SpreadsheetFile}=await import(pathToFileURL(runtime.resolve('@oai/artifact-tool')).href);
const wb=await SpreadsheetFile.importXlsx(await FileBlob.load(path.join(out,'10-10-reporte-excel.xlsx')));
for(const [sheetName,range,label] of [['Resumen','A1:B17','resumen'],['Documentos','A1:F12','documentos'],['Documentos','G1:N12','resultados']]){
 const preview=await wb.render({sheetName,range,scale:1,format:'png'});
 await fs.writeFile(path.join(out,'reporte-'+label+'.png'),new Uint8Array(await preview.arrayBuffer()));
}
console.log('Workbook de API importado y tres vistas renderizadas para inspección.');
