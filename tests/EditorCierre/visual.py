"""QA sin OCR. Dimensiones físicas y comparación de raster preview/renderer oficial."""
import json, subprocess, sys
from pathlib import Path
from pypdf import PdfReader
from PIL import Image, ImageChops, ImageOps, ImageDraw
import numpy as np

out = Path(sys.argv[1])
results=[]
for case in json.loads((out/'qa-designs.json').read_text(encoding='utf8')):
    name=case['name']; design=case['design']
    pdf=PdfReader(out/f'{name}-server.pdf'); assert len(pdf.pages)==1
    box=pdf.pages[0].mediabox
    assert abs(float(box.width)-design['pageWidth'])<.02
    assert abs(float(box.height)-design['pageHeight'])<.02
    prefix=out/f'{name}-server'
    subprocess.run(['pdftoppm','-singlefile','-r','216','-png',str(out/f'{name}-server.pdf'),str(prefix)],check=True,capture_output=True)
    a=Image.open(out/f'{name}-preview.png').convert('RGB'); b=Image.open(prefix.with_suffix('.png')).convert('RGB')
    # jsPDF rasteriza con tres píxeles por punto; tolerar último píxel de redondeo de MediaBox.
    w=min(a.width,b.width); h=min(a.height,b.height)
    ar=np.asarray(a.crop((0,0,w,h)),dtype=np.int16); br=np.asarray(b.crop((0,0,w,h)),dtype=np.int16)
    error=float(np.abs(ar-br).mean()); changed=float(np.mean(np.max(np.abs(ar-br),axis=2)>25))
    assert error<3 and changed<.03,(name,error,changed)
    results.append({'name':name,'pageCount':1,'widthPt':float(box.width),'heightPt':float(box.height),'meanPixelError':error,'changedPixelsRatio':changed})
(out/'visual-result.json').write_text(json.dumps(results,indent=2),encoding='utf8')
thumbs=[]
for case in results:
    im=Image.open(out/f"{case['name']}-server.png").convert('RGB');im.thumbnail((340,430))
    cell=Image.new('RGB',(360,465),'#e8eef5');cell.paste(im,((360-im.width)//2,25));ImageDraw.Draw(cell).text((10,5),case['name'],fill='#183653');thumbs.append(cell)
sheet=Image.new('RGB',(360*4,465*2),'#e8eef5')
for i,im in enumerate(thumbs):sheet.paste(im,((i%4)*360,(i//4)*465))
sheet.save(out/'papers-contact-sheet.png')
print(json.dumps({'papers':len(results),'maxMeanPixelError':max(x['meanPixelError']for x in results)}))
legacy=[]
for i in range(3):
    a=PdfReader(out/f'legacy-{i}-before.pdf');b=PdfReader(out/f'legacy-{i}-after.pdf')
    aa=a.pages[0].images[0].image.convert('RGB');bb=b.pages[0].images[0].image.convert('RGB')
    assert aa.size==bb.size and ImageChops.difference(aa,bb).getbbox() is None
    legacy.append({'sample':i,'imagePixelsIdentical':True,'size':aa.size})
(out/'legacy-visual-result.json').write_text(json.dumps(legacy,indent=2),encoding='utf8')
print('Tres plantillas históricas: raster idéntico antes/después.')
import zxingcpp
emissions=[]
for case in results:
    p=out/f"{case['name']}-emission.pdf"
    if not p.exists():continue
    pdf=PdfReader(p);box=pdf.pages[0].mediabox
    assert abs(float(box.width)-case['widthPt'])<.02 and abs(float(box.height)-case['heightPt'])<.02
    image=pdf.pages[0].images[0].image
    codes=zxingcpp.read_barcodes(image)
    valid=[code.text for code in codes if code.valid and code.text.startswith('http://localhost:5188/Validacion/Documento/')]
    assert len(valid)==1,case['name']
    image.thumbnail((500,650));image.save(out/f"{case['name']}-emission-sample.png")
    emissions.append({'name':case['name'],'physicalSizeVerified':True,'qrDecoded':True,'url':valid[0]})
(out/'emission-qr-private.json').write_text(json.dumps(emissions,indent=2),encoding='utf8')
print(f'{len(emissions)} emisiones reales disponibles: tamaño físico y QR decodificados.')
batch=[]
manifest=json.loads((out/'emissions-manifest.json').read_text(encoding='utf8'))
for row in manifest.get('lotDocuments',[]):
    id=row['id']; pdf_path=out/f'batch-{id}.pdf'; preview_path=out/f'batch-{id}-name-preview.png'
    if not pdf_path.exists() or not preview_path.exists():continue
    pdf=PdfReader(pdf_path);assert len(pdf.pages)==1
    official=pdf.pages[0].images[0].image.convert('RGB');preview=Image.open(preview_path).convert('RGB')
    # Caja canónica conocida: comprobar sus píxeles, sin OCR ni deducir tipografía del texto PDF rasterizado.
    box=(60*3,130*3,(60+360)*3,(130+48)*3)
    a=preview.crop(box);b=official.crop(box)
    error=float(np.abs(np.asarray(a,dtype=np.int16)-np.asarray(b,dtype=np.int16)).mean())
    assert error<1,(id,error)
    batch.append({'document':id,'nameBoxMeanPixelError':error,'qrDecoded':bool(zxingcpp.read_barcodes(official))})
assert len(batch) in (0,5)
(out/'batch-visual-result.json').write_text(json.dumps(batch,indent=2),encoding='utf8')
print(f'{len(batch)} nombres de lote comparados contra su PDF oficial.')
