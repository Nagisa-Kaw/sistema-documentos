"""PDF inspection without OCR; resources/QR remain private external QA evidence."""
import json,sys,io,zipfile
from pathlib import Path
from pypdf import PdfReader
import pypdfium2 as pdfium
import zxingcpp
from PIL import Image
out=Path(sys.argv[1]);m=json.loads((out/'service-smoke-manifest.json').read_text());rows=[]
for item in m['qr']:
    name=f"installation-{item['id']}";reader=PdfReader(out/(name+'.pdf'));assert len(reader.pages)>0
    doc=pdfium.PdfDocument(str(out/(name+'.pdf')));images=[]
    for p in sorted(set([0,len(doc)-1])):
        page=doc[p];bitmap=page.render(scale=2);im=bitmap.to_pil().convert('RGB');im.save(out/f'{name}-page-{p+1}.png');images.append(im);bitmap.close();page.close()
    codes=[c for im in images for c in zxingcpp.read_barcodes(im)]
    assert any(c.valid and c.text==item['url'] for c in codes),item['id']
    rows.append({'document':item['id'],'pages':len(reader.pages),'qrDecoded':True,'sizePt':[float(reader.pages[0].mediabox.width),float(reader.pages[0].mediabox.height)]});doc.close()
with zipfile.ZipFile(out/'installation-batch-pdfs.zip') as z:
    names=[n for n in z.namelist() if n.endswith('.pdf')];assert len(names)==5
    assert all(len(PdfReader(io.BytesIO(z.read(n))).pages)>0 for n in names)
for kind in ['png','jpg']:Image.open(out/f'installation-document.{kind}').verify()
# A historical document is inspected but not regenerated.
historical=pdfium.PdfDocument(str(out/'restored-historical.pdf'));page=historical[0];im=page.render(scale=2).to_pil().convert('RGB');codes=zxingcpp.read_barcodes(im);assert any(c.valid for c in codes);im.save(out/'restored-historical-page.png');page.close();historical.close()
lan_decoded=False
if (out/'lan-qr-private.json').exists():
    lan=json.loads((out/'lan-qr-private.json').read_text());doc=pdfium.PdfDocument(str(out/'lan-emitted.pdf'));page=doc[0];bitmap=page.render(scale=2);im=bitmap.to_pil().convert('RGB');im.save(out/'lan-emitted-page-1.png')
    assert any(c.valid and c.text==lan['url'] for c in zxingcpp.read_barcodes(im));lan_decoded=True;bitmap.close();page.close();doc.close()
(out/'installation-visual-result.json').write_text(json.dumps({'documents':rows,'qrDecoded':len(rows),'zipPdfs':5,'pngJpgValid':True,'historicalQrDecoded':True,'lanEmissionQrDecoded':lan_decoded},indent=2),encoding='utf8')
print(json.dumps({'qrDecoded':len(rows),'zipPdfs':5,'pngJpgValid':True,'historicalQrDecoded':True,'lanEmissionQrDecoded':lan_decoded}))
