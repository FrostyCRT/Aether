# Post-traitement du diorama : lueur (bloom) sur les zones très claires, recadrage commun, export vers Unity.
import sys, os
import numpy as np
from PIL import Image, ImageFilter

D = r'C:\Users\jules\My project\Aether\Blender\diorama'
OUT = r'C:\Users\jules\My project\Aether\Assets\Game\Assets 2D\UI\Difficulty'
names = [('final_moderate_raw.png', 'Diorama_Moderate.png', 0.0),
         ('final_violent_raw.png', 'Diorama_Violent.png', 0.35),
         ('final_apoc_raw.png', 'Diorama_Apocalyptic.png', 0.6)]


def bloom(im, strength, thr=0.985):
    a = np.asarray(im).astype(np.float32) / 255.0
    rgb, al = a[..., :3], a[..., 3:]
    lum = rgb.max(axis=2, keepdims=True)
    mask = np.clip((lum - thr) / (1 - thr), 0, 1) * al
    glow = Image.fromarray((np.clip(rgb * mask, 0, 1) * 255).astype(np.uint8))
    acc = np.zeros_like(rgb)
    for r, w in ((6, 0.8), (18, 0.6), (42, 0.5)):
        acc += np.asarray(glow.filter(ImageFilter.GaussianBlur(r))).astype(np.float32) / 255.0 * w
    warm = np.array([1.0, 0.82, 0.55], dtype=np.float32)
    out = rgb + acc * strength * 1.2 * warm
    # alpha : le halo peut déborder du socle
    halo_a = np.clip(acc.max(axis=2, keepdims=True) * strength * 1.2, 0, 1)
    al2 = np.clip(np.maximum(al, halo_a), 0, 1)
    return np.concatenate([np.clip(out, 0, 1), al2], axis=2)


ims = []
for src, dst, s in names:
    im = Image.open(os.path.join(D, src)).convert('RGBA')
    arr = bloom(im, s) if s > 0 else np.asarray(im).astype(np.float32) / 255.0
    ims.append(Image.fromarray((arr * 255).astype(np.uint8)))
# recadrage commun
boxes = [i.split()[3].point(lambda v: 255 if v > 24 else 0).getbbox() for i in ims]
x0 = min(b[0] for b in boxes) - 10; y0 = min(b[1] for b in boxes) - 10
x1 = max(b[2] for b in boxes) + 10; y1 = max(b[3] for b in boxes) + 10
print('crop', x0, y0, x1, y1)
for (src, dst, s), im in zip(names, ims):
    c = im.crop((x0, y0, x1, y1))
    c.save(os.path.join(D, dst))
    c.save(os.path.join(OUT, dst))
    print(dst, c.size)
