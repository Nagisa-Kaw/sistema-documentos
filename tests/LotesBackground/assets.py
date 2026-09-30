# Fixtures únicamente sintéticos. XLS es una capacidad no ofrecida por exportXlsx.
import sys
from pathlib import Path
from PIL import Image, ImageDraw
out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True)
image = Image.new('RGBA', (300, 90), (255, 255, 255, 0))
draw = ImageDraw.Draw(image); draw.line([(15, 55), (55, 20), (80, 58), (140, 18), (155, 53), (230, 35), (285, 45)], fill='#183653', width=4)
draw.text((110, 65), 'FIRMA QA', fill='#183653')
image.save(out/'firma-qa.png')
sys.path.insert(0, str(out/'qa-dependencies'))
import xlwt
book = xlwt.Workbook(); sheet = book.add_sheet('Participantes')
rows = [['NOMBRE','CURSO','FECHA','HORAS','APROBADO']]+[[f'QA XLS {i+1}', 'Curso BIFF8', '2026-09-29', 8, True] for i in range(5)]
for r, row in enumerate(rows):
    for c, value in enumerate(row): sheet.write(r,c,value)
book.save(str(out/'lote-real.xls'))
print('Firma sintética y XLS BIFF8 real, fuera de Git.')
