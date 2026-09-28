"""Inspección de PDF ya emitidos: QR reales, tamaño e invariancia de respaldo completo."""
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

directory, backup = Path(sys.argv[1]), Path(sys.argv[2])
repo = Path(__file__).resolve().parents[2]
m = json.loads((directory / 'manifest.json').read_text(encoding='utf-8'))
docs = [m[k] for k in ['documentA', 'documentB', 'documentD', 'preparedBeforeChange', 'concurrent0', 'concurrent1', 'concurrent2', 'reissued']]
docs += m['batch'] + m.get('concurrentConfirm', [])
urls = set()
for doc in docs:
    pdf = directory / (doc['folio'] + '.pdf')
    subprocess.run(['pdftoppm', '-scale-to', '1400', '-png', '-singlefile', str(pdf), str(pdf.with_suffix(''))], check=True, capture_output=True)
    reader = PdfReader(pdf)
    assert len(reader.pages) == 1
    box = reader.pages[0].mediabox
    assert (float(box.width), float(box.height)) == (612, 792)
    codes = zxingcpp.read_barcodes(cv2.imread(str(pdf.with_suffix('.png'))))
    assert len(codes) == 1, doc['folio']
    url = codes[0].text
    assert url.startswith('http://localhost:5161/Validacion/Documento/') and url not in urls
    urls.add(url)
    with urllib.request.urlopen('http://localhost:5139/api/validacion/documentos/' + url.rsplit('/', 1)[1]) as response:
        result = json.load(response)
    assert result['folio'] == doc['folio'] and result['esValido']
    expected = 'Instituto de Pruebas Documentales'
    if doc not in [m['documentA'], m['concurrent0'], m['concurrent1'], m['concurrent2']]:
        expected += ' A.C.'
    assert result['institucion'] == expected
    print(doc['folio'] + ': Carta, una página, QR único y validación histórica correctos')
assert hashlib.sha256((directory / (m['documentA']['folio'] + '.pdf')).read_bytes()).hexdigest() == m['hashA']
with zipfile.ZipFile(backup) as archive:
    historical = {Path(i.filename).name: archive.read(i) for i in archive.infolist() if i.filename.lower().endswith('.pdf')}
current = repo / 'backend/SistemaDocumentos.Api/App_Data'
for name, content in historical.items():
    matches = list(current.rglob(name))
    assert len(matches) == 1 and matches[0].read_bytes() == content, name
with zipfile.ZipFile(directory / 'lote-qa.zip') as archive:
    entries = [i for i in archive.infolist() if i.filename.lower().endswith('.pdf')]
    assert len(entries) == 5
    expected = {(directory / (d['folio'] + '.pdf')).read_bytes() for d in m['batch']}
    assert {archive.read(i) for i in entries} == expected
print(f'{len(docs)} PDF/QR QA correctos; {len(historical)} PDF históricos idénticos al respaldo; ZIP de 5 PDF correcto.')
