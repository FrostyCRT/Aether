# Gravures des pierres de la Constellation Orageuse (d'après l'illustration de la carte « Foudre + Orbitaux ») :
# 0 = cadre de runes, 1 = double spirale et triangles, 2 = sapin et étoiles. Python normal (Pillow).
import math, os
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "thunder_masks")
os.makedirs(OUT, exist_ok=True)
S = 1024


def canvas():
    img = Image.new("L", (S, S), 0)
    return img, ImageDraw.Draw(img)


def line(d, pts, w=26):
    pts = [((x + 1) * S / 2, (1 - y) * S / 2) for x, y in pts]
    w = round(w * 0.9)
    d.line(pts, fill=255, width=w, joint="curve")
    for x, y in (pts[0], pts[-1]):
        d.ellipse([x - w / 2, y - w / 2, x + w / 2, y + w / 2], fill=255)


def save(img, i):
    img.resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "rune%d.png" % i))


# 0 : cadre et deux rangées de runes
img, d = canvas()
line(d, [(-0.82, 0.50), (0.82, 0.50), (0.82, -0.50), (-0.82, -0.50), (-0.82, 0.50)], 30)
glyphs = [
    [[(-1, -1), (1, 1)], [(-1, 1), (1, -1)]],
    [[(-0.5, -1), (-0.5, 1)], [(-0.5, 0.9), (0.8, 0.3), (-0.5, -0.2)]],
    [[(0, 1), (1, 0.2), (0, -0.5), (-1, 0.2), (0, 1)], [(0, -0.5), (-0.7, -1)], [(0, -0.5), (0.7, -1)]],
    [[(0, -1), (0, 1)], [(0, 0.2), (-0.9, 1)], [(0, 0.2), (0.9, 1)]],
    [[(-0.8, -1), (-0.8, 1), (0.8, -1), (0.8, 1)]],
]
for k, g in enumerate((glyphs[2], glyphs[0], glyphs[3])):
    cx = -0.46 + k * 0.46
    for stroke in g:
        line(d, [(cx + px * 0.13, py * 0.28) for px, py in stroke], 30)
save(img, 0)

# 1 : double spirale et triangles
img, d = canvas()


def spiral(cx, cy, r, turn, start):
    pts = []
    for i in range(121):
        t = i / 120
        a = start + turn * t * math.tau * 2.1
        rr = r * (1 - 0.88 * t)
        pts.append((cx + math.cos(a) * rr, cy + math.sin(a) * rr))
    line(d, pts, 28)


spiral(-0.36, 0.22, 0.34, 1, math.pi * 1.7)
spiral(0.36, -0.22, 0.34, 1, math.pi * 0.7)
line(d, [(-0.16, -0.06), (0.16, 0.06)], 28)


def triangle(cx, cy, r, a0):
    pts = [(cx + math.cos(a0 + k * math.tau / 3) * r, cy + math.sin(a0 + k * math.tau / 3) * r) for k in range(4)]
    line(d, pts, 24)


triangle(0.46, 0.36, 0.23, math.pi / 2)
triangle(-0.46, -0.36, 0.23, -math.pi / 2)
triangle(0.0, 0.52, 0.13, math.pi / 2)
triangle(0.0, -0.52, 0.13, -math.pi / 2)
save(img, 1)

# 2 : sapin (flèche) et étoiles
img, d = canvas()
line(d, [(-0.72, -0.12), (0.74, 0.12)], 32)
for k in range(4):
    x = -0.45 + k * 0.30
    y = -0.12 + (x + 0.72) / 1.46 * 0.24
    reach = 0.46 - k * 0.07
    line(d, [(x - 0.18, y + reach), (x, y), (x - 0.18 + 0.36, y - reach * 0.0)] if False else [(x + 0.22, y + reach), (x, y), (x + 0.22, y - reach)], 28)


def star(cx, cy, r):
    for k in range(3):
        a = k * math.pi / 3 + 0.2
        line(d, [(cx - math.cos(a) * r, cy - math.sin(a) * r), (cx + math.cos(a) * r, cy + math.sin(a) * r)], 18)


star(-0.55, 0.34, 0.14)
star(-0.50, -0.40, 0.12)
star(0.62, -0.30, 0.11)
save(img, 2)
print("ok")
