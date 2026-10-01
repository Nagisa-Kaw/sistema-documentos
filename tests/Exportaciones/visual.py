# Inspección de PDFs/CSV/imágenes oficiales. Sin OCR ni regeneración documental.
import csv, json, sys, subprocess, hashlib, zipfile
from pathlib import Path
import numpy as np
from PIL import Image
from pypdf import PdfReader
import zxingcpp

out=Path(sys.argv[1])
expected=json.loads((out/'export-expected-private.json').read_text(encoding='utf-8'))
checks=0;qr=0;comparisons=[]
def render(path,page,target):
    subprocess.run(['pdftoppm','-f',str(page),'-l',str(page),'-singlefile','-r','150','-png',str(path),str(target)],check=True,capture_output=True)
    return Image.open(str(target)+'.png').convert('RGB')
def decode(image):
    codes=zxingcpp.read_barcodes(image)
    return next(x.text for x in codes if '/Validacion/Documento/' in x.text)
for lot in expected['lots']:
    stem=lot.get('stem',f"{lot['total']}-{len(lot['rows'])}-")
    with (out/(stem+'folios.csv')).open(encoding='utf-8-sig',newline='') as f: rows=list(csv.DictReader(f))
    assert len(rows)==lot['total']
    confirmed=[r for r in rows if r['Folio']]
    assert [int(r['Fila']) for r in confirmed]==[r['fila'] for r in lot['rows']]
    assert [r['Folio'] for r in confirmed]==[r['folio'] for r in lot['rows']]
    assert len(set(r['Folio'] for r in confirmed))==len(confirmed);checks+=4
    with zipfile.ZipFile(out/(stem+'pdfs.zip.zip')) as z:
        assert len(z.infolist())==len(lot['rows'])
        for info,source in zip(z.infolist(),lot['rows']): assert hashlib.sha256(z.read(info)).hexdigest()==source['sha']
        checks+=1
    combined=out/(stem+'pdf-combinado.pdf')
    reader=PdfReader(combined);assert len(reader.pages)==len(lot['rows']);checks+=1
    for index in sorted(set([0,len(lot['rows'])//2,len(lot['rows'])-1])):
        source=lot['rows'][index]
        visual=render(combined,index+1,out/(stem+f'pagina-{index+1}'))
        original=render(source['path'],1,out/(stem+f'original-{index+1}'))
        assert visual.size==original.size
        assert np.array_equal(np.array(visual),np.array(original)), 'Merge debe preservar los contenidos visuales'
        decoded=decode(visual);assert decoded==decode(original) and decoded.endswith(source['suffix']);
        if source.get('url'): assert decoded==source['url']
        qr+=1;checks+=3
source=expected['sample']
original=render(source['path'],1,out/'pdf-individual-reference')
for ext in ['png','jpg']:
    image=Image.open(out/('documento.'+ext)).convert('RGB')
    assert image.size==original.size
    assert decode(image)==decode(original) and decode(image).endswith(source['suffix']);qr+=1;checks+=2
    diff=np.asarray(image,dtype=float)-np.asarray(original,dtype=float)
    rmse=float(np.sqrt(np.mean(diff**2)))
    mae=float(np.mean(np.abs(diff)))
    small_diff=np.asarray(image.resize((320,414),Image.Resampling.LANCZOS),dtype=float)-np.asarray(original.resize((320,414),Image.Resampling.LANCZOS),dtype=float)
    thumbnail_rmse=float(np.sqrt(np.mean(small_diff**2)))
    comparisons.append({'format':ext,'dimensions':image.size,'rmseVsPoppler':rmse,'maeVsPoppler':mae,'thumbnailRmse':thumbnail_rmse})
    # Distintos motores muestrean bordes/QR de forma distinta. Comparación complementaria
    # a inspección humana, dimensiones y decodificación; no exige identidad de píxeles.
    changed=float(np.mean(np.any(np.abs(diff)>8,axis=2))*100)
    comparisons[-1]['percentPixelsDifferenceAbove8']=changed
    assert rmse<25 and mae<3.5 and thumbnail_rmse<12 and changed<5, 'Diferencia visual excesiva'
with (out/'formula-injection.csv').open(encoding='utf-8-sig',newline='') as f: dangerous=list(csv.DictReader(f))
assert dangerous[0]['Nombre']=="'=1+1"
assert dangerous[-1]['Nombre']=='María, "López"\nMéxico';checks+=2
for item in expected['invalidated']:
    ref=render(item['path'],1,out/(item['state'].lower()+'-reference'))
    for ext in ['png','jpg']:
        picture=Image.open(out/(item['state'].lower()+'.'+ext)).convert('RGB')
        assert picture.size==ref.size
        assert decode(picture)==decode(ref) and decode(picture).endswith(item['suffix']);checks+=2;qr+=1
for ext in ['png','jpg']:
    with zipfile.ZipFile(out/('multipagina-qa-'+ext+'.zip')) as archive:
        assert len(archive.infolist())==2
        for info in archive.infolist():
            with archive.open(info) as stream: picture=Image.open(stream).convert('RGB')
            assert '/Validacion/Documento/' in decode(picture);qr+=1;checks+=1
if (out/'export-complex-private.json').exists():
    for source in json.loads((out/'export-complex-private.json').read_text(encoding='utf-8')):
        reference=render(source['path'],1,out/(f"complex-{source['id']}-reference"))
        for ext in ['png','jpg']:
            picture=Image.open(out/(f"complex-{source['id']}."+ext)).convert('RGB')
            assert picture.size==reference.size
            assert decode(picture)==decode(reference) and decode(picture).endswith(source['suffix']);checks+=2;qr+=1
(out/'export-visual-result.json').write_text(json.dumps({'checks':checks,'qrDecoded':qr,'comparisons':comparisons,'combinedOrderAndVisualExact':True},indent=2),encoding='utf-8')
print(json.dumps({'checks':checks,'qrDecoded':qr,'comparisons':comparisons,'combinedOrderAndVisualExact':True}))
