"""Sin OCR: inspección de páginas, raster, enlaces y decodificación física QR."""
import json, sys, subprocess, zipfile
from pathlib import Path
from pypdf import PdfReader
from PIL import Image, ImageDraw, ImageChops, ImageFilter
import numpy as np
import zxingcpp
out=Path(sys.argv[1]);results=[];samples=[]
for case in json.loads((out/'oficio-preview-metrics.json').read_text(encoding='utf8')):
    name=case['name'];reader=PdfReader(out/f'{name}-server.pdf');assert len(reader.pages)==case['pages']
    for page in sorted(set([1,case['pages']])):
        prefix=out/f'{name}-raster-{page}'
        subprocess.run(['pdftoppm','-f',str(page),'-l',str(page),'-singlefile','-r','96','-png',str(out/f'{name}-server.pdf'),str(prefix)],check=True,capture_output=True)
        a=Image.open(out/f'{name}-preview-{page}.png').convert('RGB');b=Image.open(prefix.with_suffix('.png')).convert('RGB');w=min(a.width,b.width);hh=min(a.height,b.height)
        ar=np.asarray(a.crop((0,0,w,hh)),dtype=np.int16);br=np.asarray(b.crop((0,0,w,hh)),dtype=np.int16)
        error=float(np.abs(ar-br).mean());changed=float(np.mean(np.max(np.abs(ar-br),axis=2)>35))
        # Browser ClearType and Poppler font antialiasing are different; compare spatial appearance too,
        # explicitly retaining the raw delta rather than pretending pixel identity.
        aa=np.asarray(a.crop((0,0,w,hh)).convert('L').filter(ImageFilter.GaussianBlur(1)),dtype=np.int16)
        bb=np.asarray(b.crop((0,0,w,hh)).convert('L').filter(ImageFilter.GaussianBlur(1)),dtype=np.int16)
        spatialError=float(np.abs(aa-bb).mean())
        assert spatialError<7,(name,page,error,spatialError)
        results.append({'case':name,'page':page,'meanPixelError':error,'changedRatio':changed,'grayBlur1pxError':spatialError})
        if page==1:samples.append((name,b.copy()))
    if name=='one-page':assert any(a.get_object().get('/A',{}).get('/URI')=='https://example.invalid/institucion' for a in reader.pages[0].get('/Annots',[]))
    if name=='literal-xss':assert '<script>alert(1)</script>' in reader.pages[0].extract_text()
qr=json.loads((out/'oficio-qr-private.json').read_text(encoding='utf8'));official=[]
for item in qr:
    id=item['document'];pdf=out/f'oficio-document-{id}.pdf';reader=PdfReader(pdf)
    assert len(reader.pages)>0
    # Footer QR repeats on all pages. Decode the last page for signature and pagination coverage.
    prefix=out/f'oficio-qr-{id}';page=len(reader.pages)
    subprocess.run(['pdftoppm','-f',str(page),'-l',str(page),'-singlefile','-r','144','-png',str(pdf),str(prefix)],check=True,capture_output=True)
    im=Image.open(prefix.with_suffix('.png')).convert('RGB');codes=zxingcpp.read_barcodes(im)
    assert any(c.valid and c.text==item['url'] for c in codes),id
    official.append({'document':id,'pages':len(reader.pages),'qrDecoded':True,'physicalSize':[float(reader.pages[0].mediabox.width),float(reader.pages[0].mediabox.height)]})
    if id in [qr[0]['document'],qr[2]['document']]:samples.append((f'Oficio oficial {len(reader.pages)}p / cierre',im.copy()))
with zipfile.ZipFile(out/'oficio-lote-pdfs.zip') as z:
    names=[n for n in z.namelist() if n.endswith('.pdf')];assert len(names)==5
    total=sum(len(PdfReader(__import__('io').BytesIO(z.read(n))).pages) for n in names)
assert len(PdfReader(out/'oficio-lote-pdf-combinado.pdf').pages)==total==10
for kind in ['png','jpg']:
    with zipfile.ZipFile(out/f'oficio-pages-{kind}.zip') as z:
        images=[n for n in z.namelist() if n.endswith('.'+kind)];assert len(images)==2
        for n in images:Image.open(__import__('io').BytesIO(z.read(n))).verify()
legacy=[]
for i in range(3):
    a=PdfReader(out/f'legacy-{i}-before.pdf').pages[0].images[0].image.convert('RGB');b=PdfReader(out/f'legacy-{i}-after.pdf').pages[0].images[0].image.convert('RGB')
    assert a.size==b.size and ImageChops.difference(a,b).getbbox() is None;legacy.append({'sample':i,'pixelsIdentical':True})
sheet=Image.new('RGB',(360*4,480*4),'#e8eef5');draw=ImageDraw.Draw(sheet)
for i,(label,im)in enumerate(samples):
    im.thumbnail((330,430));x=(i%4)*360;y=(i//4)*480;sheet.paste(im,(x+(360-im.width)//2,y+30));draw.text((x+10,y+8),label,fill='#173b65')
sheet.save(out/'oficio-contact-sheet.png')
(out/'oficio-visual-result.json').write_text(json.dumps({'comparison':results,'official':official,'qrSamples':len(official),'batchPdfPages':total,'legacy':legacy},indent=2),encoding='utf8')
print(json.dumps({'comparedPages':len(results),'maxMeanError':max(x['meanPixelError']for x in results),'qrDecoded':len(official),'combinedPages':total,'legacyPixelsIdentical':3}))
