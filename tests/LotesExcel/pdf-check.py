"""QA de PDF/QR locales: no imprime tokens ni credenciales."""
import json
import sys
import urllib.request
from pathlib import Path
import cv2
import zxingcpp
from pypdf import PdfReader

directory = Path(sys.argv[1])
urls = set()
for file in sorted(directory.glob("CONSTANCIA-*.pdf")):
    reader = PdfReader(file)
    assert len(reader.pages) == 1
    box = reader.pages[0].mediabox
    assert float(box.width) == 612 and float(box.height) == 792
    image = cv2.imread(str(file.with_suffix(".png")))
    result = zxingcpp.read_barcodes(image)
    assert len(result) == 1, file.name
    url = result[0].text
    assert url.startswith("http://localhost:5161/Validacion/Documento/")
    assert url not in urls, "QR repetido"
    urls.add(url)
    token = url.rsplit("/", 1)[-1]
    with urllib.request.urlopen("http://localhost:5139/api/validacion/documentos/" + token) as response:
        dto = json.load(response)
    assert dto["esValido"] and dto["folio"] == file.stem
    print(f"{file.stem}: Carta, 1 página, QR distinto, validación anónima correcta")
print(f"PDF y QR comprobados: {len(urls)}")
