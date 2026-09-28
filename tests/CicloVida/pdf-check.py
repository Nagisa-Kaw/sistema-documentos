"""Solo lectura: PDF emitidos, QR reales, ZIP histórico y respaldo pre-migración."""
import hashlib
import json
import subprocess
import sys
import urllib.request
import zipfile
from pathlib import Path
import cv2
import zxingcpp
from pypdf import PdfReader

directory = Path(sys.argv[1])
backup = Path(sys.argv[2])
repo = Path(__file__).resolve().parents[2]
manifest = json.loads((directory / 'manifest.json').read_text(encoding='utf-8'))
cases = [('cancel-after', 'cancel', 'Cancelado'), ('revoke-after', 'revoke', 'Revocado'),
         ('reemision', 'reissued', 'Vigente'), ('sustituto', 'replaced', 'Vigente')]
urls = set()
for name, key, state in cases:
    pdf = directory / (name + '.pdf')
    subprocess.run(['pdftoppm', '-scale-to', '1400', '-png', '-singlefile', str(pdf), str(pdf.with_suffix(''))], check=True, capture_output=True)
    reader = PdfReader(pdf)
    assert len(reader.pages) == 1
    box = reader.pages[0].mediabox
    assert (float(box.width), float(box.height)) == (612, 792)
    codes = zxingcpp.read_barcodes(cv2.imread(str(pdf.with_suffix('.png'))))
    assert len(codes) == 1
    url = codes[0].text
    assert url.startswith('http://localhost:5161/Validacion/Documento/') and url not in urls
    urls.add(url)
    with urllib.request.urlopen('http://localhost:5139/api/validacion/documentos/' + url.rsplit('/', 1)[1]) as response:
        result = json.load(response)
    assert result['folio'] == manifest[key]['folio'] and result['estado'] == state
    with urllib.request.urlopen(url) as response:
        assert response.status == 200
    print(f'{manifest[key]["folio"]}: PDF Carta, QR decodificado, estado público {state}')
for key, name in [('cancel','cancel-after'), ('revoke','revoke-after'), ('replaceSource','replaceSource-after'), ('reissueSource','original-reemitido-after')]:
    assert hashlib.sha256((directory / (name + '.pdf')).read_bytes()).hexdigest() == manifest[key]['hash']
with zipfile.ZipFile(backup) as archive:
    old_pdfs = {Path(i.filename).name: archive.read(i) for i in archive.infolist() if i.filename.lower().endswith('.pdf')}
current = repo / 'backend/SistemaDocumentos.Api/App_Data'
for name, contents in old_pdfs.items():
    files = list(current.rglob(name))
    assert len(files) == 1 and files[0].read_bytes() == contents, name
with zipfile.ZipFile(directory / 'lote-historico.zip') as archive:
    entries = [i for i in archive.infolist() if i.filename.lower().endswith('.pdf')]
    assert len(entries) == 5
    for entry in entries:
        assert archive.read(entry) in old_pdfs.values(), entry.filename
print(f'{len(old_pdfs)} PDF preexistentes idénticos al respaldo; ZIP de 5 PDF históricos intactos; 4 hashes QA idénticos.')
