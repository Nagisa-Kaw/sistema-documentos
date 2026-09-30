import sys,json,subprocess
from pathlib import Path
from PIL import Image
import zxingcpp
out=Path(sys.argv[1]); samples=json.loads((out/'qr-samples.json').read_text(encoding='utf-8'));results=[]
for index,sample in enumerate(samples):
    prefix=out/f'qr-check-{index}'
    subprocess.run(['pdftoppm','-f','1','-singlefile','-r','144','-png',sample['path'],str(prefix)],capture_output=True,check=True)
    codes=zxingcpp.read_barcodes(Image.open(str(prefix)+'.png'))
    match=next((q.text for q in codes if '/Validacion/Documento/' in q.text),None)
    assert match,f'QR ilegible en muestra {index}, documento {sample["id"]}'
    results.append({'id':sample['id'],'url':match,'historical':sample['historical']})
(out/'qr-decoded-private.json').write_text(json.dumps(results),encoding='utf-8')
print(f'QR decodificados: {len(results)}; tokens solo en evidencia externa privada')
