# Planche de contrôle : assemble plusieurs rendus côte à côte sur un fond neutre (pour juger les trois éclairages).
import sys
from PIL import Image
out = sys.argv[1]
files = sys.argv[2:]
imgs = [Image.open(f).convert('RGBA') for f in files]
h = max(i.height for i in imgs)
w = sum(i.width for i in imgs)
bg = (58, 38, 24, 255)   # bois du menu
sheet = Image.new('RGBA', (w, h), bg)
x = 0
for im in imgs:
    sheet.alpha_composite(im, (x, h - im.height))
    x += im.width
sheet.convert('RGB').save(out)
print(sheet.size)
