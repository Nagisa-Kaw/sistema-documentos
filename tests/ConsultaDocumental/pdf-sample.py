# Lectura únicamente: muestra de PDF/QR existentes, sin reemitir ni cambiar el archivo.
import sys,json,subprocess,hashlib
from pathlib import Path
from pypdf import PdfReader
from PIL import Image
import zxingcpp
out=Path(sys.argv[1]);old=out.parent/'2026-09-29-lotes-background'
samples=json.loads((old/'qr-samples.json').read_text(encoding='utf-8'))
canonical={x['id']:x['url'] for x in json.loads((old/'volume-qr-private.json').read_text(encoding='utf-8'))}
for i,sample in enumerate(samples):
    raw=Path(sample['path']).read_bytes();assert raw.startswith(b'%PDF-');assert len(PdfReader(sample['path']).pages)==1
    prefix=out/f'historical-qr-{i:02}'
    subprocess.run(['pdftoppm','-f','1','-singlefile','-r','144','-png',sample['path'],str(prefix)],check=True,capture_output=True)
    codes=zxingcpp.read_barcodes(Image.open(str(prefix)+'.png'))
    url=next(x.text for x in codes if '/Validacion/Documento/' in x.text)
    assert url==canonical[sample['id']]
(out/'historical-qr-result.json').write_text(json.dumps({'sampledPdfs':len(samples),'canonicalQrMatches':len(samples),'readOnly':True}),encoding='utf-8')
print(f'{len(samples)} QR históricos decodificados: coinciden con evidencia canónica; PDF originales sin editar.')
