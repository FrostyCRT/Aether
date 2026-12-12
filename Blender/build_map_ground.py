# Sols des 3 cartes (refonte 2026-12-12, 2e passe) : on repart de la texture peinte d'origine (Tex_Ground_GrassV7, très appréciée)
# et on en dérive les 3 ambiances par étalonnage de couleur (même dessin, donc même lisibilité, sans raccord : opérations par pixel).
#   python Blender/build_map_ground.py [jour|crepuscule|nuit]   (sans argument : les 3)
import sys, colorsys
import numpy as np
from PIL import Image

SRC = "Assets/Game/Assets 2D/Textures/Tex_Ground_GrassV7.png"
OUT = "Assets/Game/Assets 2D/Textures/Tex_Ground_%s.png"

def hsv(a):
    im = Image.fromarray(a.astype(np.uint8), "RGB").convert("HSV")
    return np.asarray(im).astype(np.float32)

def grade(a, dh, s_mul, v_mul, contrast=1.0, v_add=0.0, s_add=0.0):
    h = hsv(a)
    h[..., 0] = (h[..., 0] + dh * 255.0) % 255.0
    h[..., 1] = np.clip(h[..., 1] * s_mul + s_add * 255.0, 0, 255)
    v = h[..., 2]
    m = v.mean()
    v = (v - m) * contrast + m
    h[..., 2] = np.clip(v * v_mul + v_add * 255.0, 0, 255)
    return np.asarray(Image.fromarray(h.astype(np.uint8), "HSV").convert("RGB")).astype(np.float32)

def main():
    which = sys.argv[1] if len(sys.argv) > 1 else "tout"
    src = np.asarray(Image.open(SRC).convert("RGB")).astype(np.float32)
    jobs = {
        # jour : l'original, légèrement plus vif et plus contrasté
        "jour": ("Day", dict(dh=0.0, s_mul=1.12, v_mul=1.02, contrast=1.10)),
        # crépuscule : herbe dorée/olive (pas de brun : ça faisait "sale")
        "crepuscule": ("Dusk", dict(dh=-0.012, s_mul=1.08, v_mul=1.08, contrast=1.05)),
        # nuit : mêmes touffes, bleu-violet profond mais clair de lune lisible
        "nuit": ("Night", dict(dh=0.40, s_mul=0.90, v_mul=0.74, contrast=1.30, v_add=0.03)),
    }
    for key, (name, p) in jobs.items():
        if which not in ("tout", key): continue
        out = grade(src, **p)
        Image.fromarray(np.clip(out, 0, 255).astype(np.uint8), "RGB").save(OUT % name)
        l = out.mean(2)
        print(name, "moyenne RGB", out.reshape(-1, 3).mean(0).round(), "écart-type lum", round(float(l.std()), 1))

if __name__ == "__main__":
    main()
