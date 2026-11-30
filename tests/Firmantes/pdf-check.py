"""Inspección de PDF ya emitidos: geometría, QR real y conservación histórica."""
import hashlib
import json
import sys
import urllib.request
from pathlib import Path
import cv2
import zxingcpp
from pypdf import PdfReader

directory = Path(sys.argv[1])
manifest = json.loads((directory / "manifest.json").read_text(encoding="utf-8"))
files = [("documentA", manifest["documentA"]["folio"]),
         ("documentB", manifest["documentB"]["folio"])]
files += [(doc["folio"], doc["folio"]) for doc in manifest["batch"]]
urls = set()
for filename, folio in files:
    pdf = directory / (filename + ".pdf")
    reader = PdfReader(pdf)
    assert len(reader.pages) == 1
    box = reader.pages[0].mediabox
    assert (float(box.width), float(box.height)) == (612, 792)
    codes = zxingcpp.read_barcodes(cv2.imread(str(pdf.with_suffix(".png"))))
    assert len(codes) == 1, filename
    url = codes[0].text
    assert url.startswith("http://localhost:5161/Validacion/Documento/")
    assert url not in urls, "QR duplicado"
    urls.add(url)
    with urllib.request.urlopen("http://localhost:5139/api/validacion/documentos/" + url.rsplit("/", 1)[1]) as response:
        result = json.load(response)
    assert result["esValido"] and result["folio"] == folio
    with urllib.request.urlopen(url) as response:
        assert response.status == 200
    print(f"{folio}: Carta, una página, QR único decodificado, validación anónima correcta")
assert hashlib.sha256((directory / "documentA.pdf").read_bytes()).hexdigest() == manifest["hashA"] == manifest["hashAAfter"]
print(f"{len(urls)} PDF/QR correctos; SHA histórico A idéntico.")
