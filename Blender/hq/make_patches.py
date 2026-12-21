"""Taches au sol des scènes du décor Modéré (2026-12-19) : Patch_Dirt (terre + mousse) et Patch_Scorch (brûlure de la tempête
+ fissures à lueur bleu-violet faible). 2 x 2 variantes de forme par texture, bords fondus dans l'herbe du sol (Tex_Ground_Day)."""
import numpy as np, sys
from PIL import Image
OUT = sys.argv[1]
N = 512
def vnoise(n, cells, rng):
    g = rng.random((cells + 1, cells + 1))
    x = np.linspace(0, cells, n, endpoint=False)
    i = x.astype(int); f = x - i; f = f * f * (3 - 2 * f)
    a = g[i][:, i]; b = g[i][:, i + 1]; c = g[i + 1][:, i]; d = g[i + 1][:, i + 1]
    fy = f[:, None]; fx = f[None, :]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy
def fbm(n, rng, base=4, oct=5):
    s = 0; w = 0.5; t = 0
    for o in range(oct):
        s += w * vnoise(n, base * 2 ** o, rng); t += w; w *= 0.5
    return s / t
yy, xx = np.mgrid[0:N, 0:N] / N * 2 - 1
ang = np.arctan2(yy, xx)
def shape(rng, wob=0.22):
    r = np.sqrt(xx ** 2 + yy ** 2)
    k = rng.random(4) * 6.28
    edge = 0.74 + wob * (0.6 * np.sin(2 * ang + k[0]) + 0.4 * np.sin(3 * ang + k[1]))
    e = edge + 0.35 * (fbm(N, rng, 4, 5) - 0.5)
    return np.clip((e - r) / 0.34, 0, 1), r
def lerp(a, b, t): return a + (b - a) * t[..., None]

def dirt(seed):
    rng = np.random.default_rng(seed)
    m, r = shape(rng, 0.10)
    n1 = fbm(N, rng, 6, 5); n2 = fbm(N, rng, 14, 3)
    earth_d = np.array([0.50, 0.45, 0.31]); earth_l = np.array([0.62, 0.56, 0.40])
    moss = np.array([0.50, 0.57, 0.31]); grass = np.array([0.58, 0.63, 0.38])
    col = lerp(earth_d, earth_l, np.clip(n1 * 1.4 - 0.2, 0, 1))
    # pierres/gravier épars, très doux
    col = lerp(col, np.array([0.55, 0.52, 0.44]), np.clip((n2 - 0.68) * 6, 0, 1) * 0.5)
    # mousse qui gagne vers le bord, puis l'herbe du sol
    mossy = np.clip((1 - m) * 1.6 + (fbm(N, rng, 8, 4) - 0.5) * 1.2, 0, 1)
    col = lerp(col, moss, mossy * 0.8)
    col = lerp(col, grass, np.clip(1 - m * 1.5, 0, 1))
    alpha = np.clip(m * 1.15, 0, 1) ** 1.6 * 0.62
    return col, alpha, None

def scorch(seed):
    rng = np.random.default_rng(seed)
    m, r = shape(rng, 0.08)
    n1 = fbm(N, rng, 7, 5)
    ash = np.array([0.44, 0.42, 0.40]); burnt = np.array([0.50, 0.43, 0.30]); grass = np.array([0.50, 0.50, 0.30])
    core = np.clip(m * 1.3 - 0.45 + (n1 - 0.5) * 0.9, 0, 1)
    col = lerp(burnt, ash, core)
    col = lerp(col, np.array([0.26, 0.24, 0.23]), np.clip((fbm(N, rng, 12, 3) - 0.55) * 3, 0, 1) * core * 0.6)
    col = lerp(col, grass, np.clip(1 - m * 1.6, 0, 1) * 0.8)
    # fissures rayonnantes irrégulières (pas un dessin : bruit déformé), lueur très faible au cœur
    warp = (fbm(N, rng, 5, 3) - 0.5) * 1.6
    rays = np.abs(np.sin((ang + warp) * 4.5 + rng.random() * 6))
    cr = np.clip((0.06 - rays) / 0.06, 0, 1) * np.clip((0.55 - r) / 0.4, 0, 1) * np.clip((fbm(N, rng, 10, 3) - 0.35) * 4, 0, 1)
    col = lerp(col, np.array([0.12, 0.10, 0.12]), cr * 0.8)
    emi = cr[..., None] * np.array([0.55, 0.32, 0.80]) * 0.45
    alpha = np.clip(m * 1.2, 0, 1) ** 1.6 * 0.6
    return col, alpha, emi

for name, fn in (("Patch_Dirt", dirt), ("Patch_Scorch", scorch)):
    atlas = np.zeros((2 * N, 2 * N, 4)); em = np.zeros((2 * N, 2 * N, 3)); has_em = False
    for v in range(4):
        col, a, e = fn(100 + v * 17)
        # (0,0) UV = bas gauche ; PIL = haut gauche -> ligne inversée
        oy = (1 - (v >> 1)) * N; ox = (v & 1) * N
        atlas[oy:oy + N, ox:ox + N, :3] = col; atlas[oy:oy + N, ox:ox + N, 3] = a
        if e is not None: em[oy:oy + N, ox:ox + N] = e; has_em = True
    Image.fromarray((np.clip(atlas, 0, 1) * 255).astype(np.uint8), "RGBA").save(OUT + "/" + name + ".png")
    if has_em: Image.fromarray((np.clip(em, 0, 1) * 255).astype(np.uint8), "RGB").save(OUT + "/" + name + "_emission.png")
    print("ok", name)
