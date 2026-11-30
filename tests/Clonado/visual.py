"""QA only. No OCR; physical QR decode, PDF page structure, ZIP and image exports."""
import json, sys, subprocess, io, zipfile
from pathlib import Path
from pypdf import PdfReader
from PIL import Image, ImageDraw
import zxingcpp
out=Path(sys.argv[1]);m=json.loads((out/'clonado-manifest.json').read_text(encoding='utf8'))
samples=[];checked=[]
for item in m['qr']:
    pdf=out/f"clonado-document-{item['id']}.pdf";reader=PdfReader(pdf)
    assert len(reader.pages)>=1
    prefix=out/f"clonado-raster-{item['id']}"
    subprocess.run(['pdftoppm','-f','1','-l','1','-singlefile','-r','144','-png',str(pdf),str(prefix)],check=True,capture_output=True)
    im=Image.open(prefix.with_suffix('.png')).convert('RGB');codes=zxingcpp.read_barcodes(im)
    assert any(c.valid and c.text==item['url'] for c in codes),f"QR physical missing in QA document {item['id']}"
    checked.append({'document':item['id'],'pages':len(reader.pages),'qrDecoded':True})
    if len(samples)<4:samples.append((f"QA document {item['id']}",im.copy()))
with zipfile.ZipFile(out/'clonado-lote-pdfs.zip') as z:
    files=[n for n in z.namelist() if n.endswith('.pdf')];assert len(files)==5
    pages=sum(len(PdfReader(io.BytesIO(z.read(n))).pages) for n in files)
assert len(PdfReader(out/'clonado-lote-pdf-combinado.pdf').pages)==pages
for kind in ['png','jpg']:Image.open(out/f'clonado.{kind}').verify()
sheet=Image.new('RGB',(1440,600),'#e8eef5');draw=ImageDraw.Draw(sheet)
for i,(label,im)in enumerate(samples):
    im.thumbnail((330,550));sheet.paste(im,(i*360+(360-im.width)//2,30));draw.text((i*360+12,8),label,fill='#173b65')
sheet.save(out/'clonado-contact-sheet.png')
(out/'clonado-visual-result.json').write_text(json.dumps({'pdfs':checked,'qrDecoded':len(checked),'zipPdfCount':len(files),'combinedPages':pages,'imageExportsVerified':True},indent=2),encoding='utf8')
print(json.dumps({'pdfs':len(checked),'qrDecoded':len(checked),'zipPdfCount':len(files),'combinedPages':pages}))
