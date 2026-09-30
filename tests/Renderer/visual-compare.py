"""Inspección de PDFs QA existentes: no modifica PDFs ni base de datos."""
import sys,json,subprocess
from pathlib import Path
from PIL import Image,ImageChops,ImageStat
from pypdf import PdfReader
import zxingcpp
out=Path(sys.argv[1]); manifest=json.loads((out/('fidelity-manifest.json' if '--fidelity-corrected' in sys.argv else 'functional-manifest.json')).read_text(encoding='utf-8'))
results=[]; thumbs=[]
for document in manifest['documents']:
    name=document['name']; images=[]
    for kind in ['client','server']:
        pdf=out/f'{name}-{kind}.pdf'; reader=PdfReader(pdf); assert len(reader.pages)==1
        box=reader.pages[0].mediabox
        assert abs(float(box.width)-document['width'])<.02 and abs(float(box.height)-document['height'])<.02
        prefix=out/f'{name}-{kind}'
        subprocess.run(['pdftoppm','-f','1','-singlefile','-r','144','-png',str(pdf),str(prefix)],check=True,capture_output=True)
        images.append(Image.open(str(prefix)+'.png').convert('RGB'))
    assert images[0].size==images[1].size
    difference=ImageChops.difference(*images); rms=sum(ImageStat.Stat(difference).rms)/3
    assert rms<1,'Fidelidad visual fuera de tolerancia'
    qr=zxingcpp.read_barcodes(images[1]); assert any(q.text==document['prepared']['urlValidacion'] for q in qr),'QR no coincide'
    # No imprimir ni copiar el token en el informe.
    results.append({'format':name,'pages':1,'widthPt':document['width'],'heightPt':document['height'],'pixelRms':rms,'qrMatchesCanonicalUrl':True})
    thumb=images[1].copy();thumb.thumbnail((480,650));thumbs.append(thumb)
sheet=Image.new('RGB',(1000,1350),'#d8dde5')
for i,im in enumerate(thumbs):sheet.paste(im,((i%2)*500,(i//2)*675))
sheet.save(out/'fidelity-contact-sheet.png')
(out/'visual-result.json').write_text(json.dumps(results,indent=2),encoding='utf-8')
print(json.dumps(results))
