# Inspección sin OCR: PDF estructural, tamaño de página, ZIP y QR físicos de muestra.
import sys, json, zipfile, hashlib, subprocess
from pathlib import Path
from pypdf import PdfReader
from PIL import Image
import zxingcpp
out=Path(sys.argv[1]); records=json.loads((out/'volume-pdfs.json').read_text(encoding='utf-8'))
assert len(records)==1000
for record in records:
    file=Path(record['path']); raw=file.read_bytes()
    assert raw.startswith(b'%PDF-') and len(raw)>1000
    assert hashlib.sha256(raw).hexdigest()==record['sha']
    pdf=PdfReader(file); assert len(pdf.pages)==1
    box=pdf.pages[0].mediabox
    assert abs(float(box.width)-612)<.02 and abs(float(box.height)-792)<.02
with zipfile.ZipFile(out/'lote-1000.zip') as archive:
    entries=archive.namelist(); assert len(entries)==1000 and len(set(entries))==1000
    assert archive.testzip() is None
samples=json.loads((out/'qr-samples.json').read_text(encoding='utf-8')); decoded=[]
for i,sample in enumerate(samples):
    prefix=out/f'volume-qr-{i:02}'
    subprocess.run(['pdftoppm','-f','1','-singlefile','-r','144','-png',sample['path'],str(prefix)],check=True,capture_output=True)
    image=Image.open(str(prefix)+'.png'); codes=zxingcpp.read_barcodes(image)
    url=next((code.text for code in codes if '/Validacion/Documento/' in code.text),None); assert url
    decoded.append({'id':sample['id'],'url':url})
(out/'volume-qr-private.json').write_text(json.dumps(decoded),encoding='utf-8')
(out/'pdf-volume-result.json').write_text(json.dumps({'pdfs':1000,'pagesPerPdf':1,'page':'Carta vertical','hashes':1000,'zipEntries':1000,'qrDecoded':len(decoded)}),encoding='utf-8')
print('1000 PDF: estructura/página/SHA/ZIP correctos; 20 QR físicos decodificados, tokens solo en evidencia externa.')
