# Fond de l'etiquette "NOUVEAU !" (NewCardBadge) : bande sombre fondue aux deux bouts + filets et halo lumineux.
# -> Assets/Resources/NewBadge/Band.png (fond, blanc a teinter) et BandGlow.png (filets + halo, blanc a teinter)
import numpy as np, os
from PIL import Image
W, H = 640, 160; Y, X = np.mgrid[0:H, 0:W] + .5; x = np.abs(X / W * 2 - 1); y = np.abs(Y - H / 2)
sm = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))
hh = 40                                                   # demi-hauteur de la bande
fade = 1 - sm(.50, .97, x)
band = fade * (1 - sm(hh - 2, hh + 2, y))
line = (1 - sm(.15, .92, x)) * np.exp(-((y - hh) / 1.9) ** 2)
halo = (1 - sm(.10, .98, x)) * np.exp(-np.clip(y - hh, 0, None) / 9) * (y > hh) * .55 * (1 - sm(hh + 22, H / 2, y))
inner = (1 - sm(.10, .9, x)) * np.exp(-np.clip(hh - y, 0, None) / 8) * (y <= hh) * .40
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Resources", "NewBadge")
def save(a, n): im = np.full((H, W, 4), 255, "uint8"); im[..., 3] = np.clip(a, 0, 1) * 255; Image.fromarray(im).save(os.path.join(out, n))
save(band, "Band.png"); save(np.maximum(line, halo + inner), "BandGlow.png")
