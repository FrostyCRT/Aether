"""Fondue du bas du cristal du logo (Accueil), 2026-12-21. uv run --no-project --system-certs --with scipy --with pillow python Tools/logo_crystal_fade.py
Source~/CRYSTAL_original.png (détourage net, dégradé vertical seul) -> CRYSTAL_final_fondu_transparent.jpg (PNG malgré son nom)."""
import os
import numpy as np
from PIL import Image
from scipy import ndimage as nd
D = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "Game", "Assets 2D", "UI", "Steam")
im = np.array(Image.open(os.path.join(D, "Source~", "CRYSTAL_original.png")).convert("RGBA")).astype(np.float32)
h, w = im.shape[:2]
y, x = np.mgrid[0:h, 0:w].astype(np.float32)
smooth = lambda e0, e1, v: (lambda t: t * t * t * (t * (t * 6 - 15) + 10))(np.clip((v - e0) / (e1 - e0), 0, 1))

row = np.maximum(im[..., 3].max(axis=1, keepdims=True), 1)          # dégradé d'origine, le même sur toute la ligne
shape = np.clip(im[..., 3] / row, 0, 1)                            # silhouette seule
shape[1095:] = shape[1094]
solid = shape > 0.5
dist = nd.distance_transform_edt(np.pad(solid, ((0, 200), (0, 0)), mode="edge"))[:h]   # distance au bord (le bas de l'image n'en est pas un)

# Distance au contour EXTÉRIEUR seul : chaque ligne remplie de son premier à son dernier pixel, sinon les creux entre cristaux se creusent
filled = (np.maximum.accumulate(solid, 1) & np.maximum.accumulate(solid[:, ::-1], 1)[:, ::-1])
outer = nd.distance_transform_edt(np.pad(filled, ((0, 200), (0, 0)), mode="edge"))[:h]

# Liseré rose / sombre du détourage : les 3 px du bord reprennent la couleur juste à l'intérieur
_, (iy, ix) = nd.distance_transform_edt(~(dist > 3), return_indices=True)
rgb = np.where((dist > 3)[..., None], im[..., :3], im[iy, ix, :3])

# Fondue : verticale en courbe douce, plus tôt sur les côtés (bas arrondi) ; les bords se dissolvent de plus en plus en descendant
cx = 1128.0
drop = y + 110 * np.clip(np.abs(x - cx) / 520, 0, 1.2) ** 2
vertical = 1 - smooth(640, 1085, drop)
feather = 1 + 170 * smooth(690, 1050, drop)
edge = smooth(0, 1, outer / feather)
low = smooth(690, 760, drop)                                       # au-dessus : contour net d'origine
alpha = vertical * (shape * (1 - low) + np.minimum(shape, edge) * low)
out = np.dstack([rgb, alpha * 255])
Image.fromarray(np.clip(out + 0.5, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(D, "CRYSTAL_final_fondu_transparent.jpg"), format="PNG")
