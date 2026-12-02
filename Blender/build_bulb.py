import bpy, math, random, struct
import numpy as np
from mathutils import Vector, Matrix

# BULBE CRACHEUR (2026-11-28) : plante à bulbe - corps nervuré crème / orange brûlé, bractées, corolle-gueule, yeux ambre,
# verrues à spores, racines noueuses, feuilles bordeaux. Texture PEINTE procéduralement (atlas) et animations calculées
# ici, exportées au format du jeu (Unity : Assets/Editor/BulbImporter.cs lit le .bytes et crée mesh + textures VAT).
# Repère Blender : +Y = devant (la gueule), +Z = haut. Export Unity : (x, z, y).

ROOT = r"C:\Users\jules\My project\Aether"
OUT_BYTES = ROOT + r"\Blender\Export\Bulb_bake.bytes"
OUT_TEX = ROOT + r"\Assets\Game\VAT\Bulb\Bulb_Albedo.png"
FPS = 20
CLIPS = [("Idle", 2.0), ("Attack", 3.0)]   # Attack = intervalle de tir ; crachat à 0,70 s
SPIT = 0.70
SCALE = 0.75   # taille dans le jeu (retour du 2026-11-28 : trop gros à côté des autres ennemis)

rnd = random.Random(5)
ATLAS = 2048
# tuiles de l'atlas : (x, y, largeur, hauteur) en pixels, origine en bas
TILES = {
    'bulb': (0, 1024, 1024, 1024), 'petal': (1024, 1536, 512, 512), 'petal_in': (1536, 1536, 512, 512),
    'bract': (1024, 1024, 512, 512), 'leaf': (1536, 1024, 512, 512), 'root': (0, 512, 1024, 512),
    'neck': (1024, 512, 512, 512), 'throat': (1536, 512, 512, 512), 'eye': (0, 256, 256, 256),
    'wart': (256, 256, 256, 256), 'tooth': (512, 256, 256, 256), 'stamen': (768, 256, 256, 256),
}


# ------------------------------------------------------------------------------------------------ géométrie
class Model:
    def __init__(self):
        self.P, self.UV, self.F, self.part, self.attr = [], [], [], [], []

    def add_grid(self, pts, tile, kind, attr, uvs=None):
        """pts[j][i] : grille fermée sur i (la colonne 0 est répétée pour la couture UV). attr(j, i) -> dict."""
        nj, ni = len(pts), len(pts[0])
        tx, ty, tw, th = TILES[tile]
        base = len(self.P)
        for j in range(nj):
            for i in range(ni + 1):
                p = pts[j][i % ni]
                u, v = uvs(j, i) if uvs else (i / ni, j / (nj - 1))
                u = 0.008 + 0.984 * u; v = 0.008 + 0.984 * v
                self.P.append(Vector(p))
                self.UV.append(((tx + u * tw) / ATLAS, (ty + v * th) / ATLAS))
                self.part.append(kind)
                self.attr.append(attr(j, i % ni))
        faces = []
        for j in range(nj - 1):
            for i in range(ni):
                a = base + j * (ni + 1) + i
                b, c, d = a + 1, a + ni + 2, a + ni + 1
                faces.append((a, b, c)); faces.append((a, c, d))
        # bouchons
        for j, flip in ((0, True), (nj - 1, False)):
            ring = [base + j * (ni + 1) + i for i in range(ni + 1)]
            centre = sum((self.P[k] for k in ring[:-1]), Vector()) / ni
            cid = len(self.P)
            self.P.append(centre); self.UV.append(self.UV[ring[0]]); self.part.append(kind); self.attr.append(attr(j, 0))
            for i in range(ni):
                faces.append((cid, ring[i + 1], ring[i]) if flip else (cid, ring[i], ring[i + 1]))
        # orientation : volume signé positif = normales vers l'extérieur
        ref = self.P[base]
        vol = sum((self.P[a] - ref).dot((self.P[b] - ref).cross(self.P[c] - ref)) for a, b, c in faces)
        if vol < 0:
            faces = [(a, c, b) for a, b, c in faces]
        self.F.extend(faces)

    def tube(self, path, radius, tile, kind, attr, seg=10, flat=1.0, uvscale=1.0):
        n = len(path)
        pts = []
        for k, p in enumerate(path):
            d = (path[min(k + 1, n - 1)] - path[max(k - 1, 0)]).normalized()
            up = Vector((0, 0, 1)) if abs(d.z) < 0.92 else Vector((1, 0, 0))
            side = d.cross(up).normalized(); top = side.cross(d).normalized()
            r = radius(k / (n - 1))
            pts.append([p + side * math.cos(2 * math.pi * i / seg) * r + top * math.sin(2 * math.pi * i / seg) * r * flat for i in range(seg)])
        self.add_grid(pts, tile, kind, lambda j, i: attr(j / (n - 1)), uvs=lambda j, i: ((j / (n - 1)) * uvscale % 1.0001, i / seg))

    def blade(self, base, fwd, out, length, width, tile, kind, attr, thick=0.05, curl=0.2, cup=0.12, nu=9, nv=10, tip=0.0):
        """pétale / bractée / feuille épaisse : u = travers, v = base -> pointe ; curl = courbure vers 'out'."""
        fwd = fwd.normalized(); out = (out - fwd * out.dot(fwd)).normalized(); side = fwd.cross(out).normalized()
        pts = []
        for j in range(nv):
            t = j / (nv - 1)
            w = width * 0.5 * max(0.04, math.sin(math.pi * (0.12 + 0.88 * t) * 0.985) ** 0.8) * (1 - tip * t ** 4)
            ring = []
            for i in range(2 * nu - 2):
                if i < nu:
                    s = -1 + 2 * i / (nu - 1); layer = 1
                else:
                    s = 1 - 2 * (i - nu + 1) / (nu - 1); layer = -1
                edge = 1 - s * s
                h = curl * length * t * t + cup * width * s * s + layer * thick * (0.15 + 0.85 * edge) * (1 - 0.7 * t)
                ring.append(base + fwd * (t * length) + side * (s * w) + out * h)
            pts.append(ring)
        n = 2 * nu - 2

        def uv(j, i):
            i2 = i % n
            s = (i2 / (nu - 1)) if i2 < nu else 1 - (i2 - nu + 1) / (nu - 1)
            return (min(1, max(0, s)), j / (nv - 1))
        self.add_grid(pts, tile, kind, lambda j, i: attr(j / (nv - 1)), uvs=uv)

    def ball(self, centre, radii, tile, kind, attr, seg=12, rings=8, rot=None):
        M = rot or Matrix.Identity(3)
        pts = []
        for j in range(rings + 1):
            th = math.pi * (0.04 + 0.92 * j / rings)
            pts.append([centre + M @ Vector((math.sin(th) * math.cos(2 * math.pi * i / seg) * radii[0],
                                             math.sin(th) * math.sin(2 * math.pi * i / seg) * radii[1],
                                             -math.cos(th) * radii[2])) for i in range(seg)])
        self.add_grid(pts, tile, kind, lambda j, i: attr(j / rings))


def bez(p0, p1, p2, p3, n):
    out = []
    for k in range(n):
        t = k / (n - 1); u = 1 - t
        out.append(p0 * u ** 3 + p1 * 3 * u * u * t + p2 * 3 * u * t * t + p3 * t ** 3)
    return out


V = lambda x, y, z: Vector((x, y, z))
m = Model()

# ---- corps : bulbe nervuré
PROFILE = [(0.06, 0.34), (0.16, 0.60), (0.30, 0.76), (0.48, 0.83), (0.68, 0.82), (0.86, 0.74), (1.04, 0.62), (1.20, 0.49), (1.34, 0.36), (1.45, 0.25), (1.52, 0.14)]
RIBS = 11


def body_radius(z):
    for (z0, r0), (z1, r1) in zip(PROFILE, PROFILE[1:]):
        if z0 <= z <= z1:
            return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return PROFILE[0][1] if z < PROFILE[0][0] else PROFILE[-1][1]


def body_point(a, z, push=0.0):
    rib = 1 + 0.075 * (abs(math.sin(a * RIBS / 2)) ** 0.6 - 0.6)
    r = body_radius(z) * rib + push
    return V(math.cos(a) * r, math.sin(a) * r, z)


SEG = 66
zs = [0.06 + (1.52 - 0.06) * j / 21 for j in range(22)]
m.add_grid([[body_point(2 * math.pi * i / SEG, z) for i in range(SEG)] for z in zs], 'bulb', 'body', lambda j, i: {})

# ---- bractées : trois rangs d'écailles qui enveloppent le bas du bulbe
for row, (z, n, ln, wd, off, curl) in enumerate(((0.12, 11, 0.62, 0.46, 0.0, 0.16), (0.34, 10, 0.56, 0.42, 0.5, 0.13), (0.62, 8, 0.46, 0.36, 0.25, 0.11))):
    for k in range(n):
        a = 2 * math.pi * (k + off) / n
        # ouverture devant, pour dégager les yeux
        if row == 2 and abs(math.atan2(math.sin(a - math.pi / 2), math.cos(a - math.pi / 2))) < 0.75:
            continue
        base = body_point(a, z, -0.01)
        nxt = body_point(a, z + 0.3, 0.0)
        fwd = (nxt - base).normalized()
        outw = V(math.cos(a), math.sin(a), 0.15)
        m.blade(base, fwd, outw, ln * rnd.uniform(0.9, 1.1), wd, 'bract', 'bract', lambda t, a=a: {'a': a, 'u': t}, thick=0.035, curl=curl, cup=-0.05, nu=6, nv=7)

# ---- col et gueule
MOUTH_DIR = V(0, 0.55, 0.84).normalized()
NECK0 = V(0, 0.06, 1.36)
MOUTH = NECK0 + MOUTH_DIR * 0.58
neck_path = bez(NECK0 - V(0, 0.1, 0.15), NECK0 + V(0, 0.0, 0.14), MOUTH - MOUTH_DIR * 0.2, MOUTH, 9)
m.tube(neck_path, lambda t: 0.30 - 0.09 * math.sin(math.pi * t) + 0.06 * t ** 3, 'neck', 'neck', lambda t: {'u': t}, seg=20)
S = MOUTH_DIR.cross(V(1, 0, 0)).normalized()   # base du plan de la gueule
X = V(1, 0, 0)


def ring_dir(a):
    return (X * math.cos(a) + S * math.sin(a)).normalized()


# lèvre
lip = [MOUTH + ring_dir(2 * math.pi * k / 32) * 0.235 for k in range(33)]
m.tube(lip, lambda t: 0.062, 'petal_in', 'lip', lambda t: {'u': t}, seg=10, uvscale=6.0)
# gorge : cône sombre qui s'enfonce
throat = []
for j, (depth, rad) in enumerate(((0.02, 0.225), (-0.05, 0.18), (-0.15, 0.12), (-0.24, 0.055))):
    throat.append([MOUTH + MOUTH_DIR * depth + ring_dir(2 * math.pi * i / 20) * rad for i in range(20)])
m.add_grid(throat, 'throat', 'throat', lambda j, i: {'u': j / 3})
# dents
for k in range(9):
    a = 2 * math.pi * (k + 0.5) / 9
    d = ring_dir(a)
    p0 = MOUTH + d * 0.215 + MOUTH_DIR * 0.03
    ln = 0.12 if k % 2 == 0 else 0.08
    m.tube([p0, p0 - d * ln * 0.45 + MOUTH_DIR * ln * 0.55, p0 - d * ln * 0.9 + MOUTH_DIR * ln * 0.62], lambda t: 0.040 * (1 - t) + 0.005, 'tooth', 'tooth', lambda t: {'u': t}, seg=7)
# étamines à spores
for k in range(3):
    a = 2 * math.pi * k / 3 + 0.4
    d = ring_dir(a)
    path = bez(MOUTH - MOUTH_DIR * 0.14 + d * 0.04, MOUTH + MOUTH_DIR * 0.08 + d * 0.05, MOUTH + MOUTH_DIR * 0.20 + d * 0.09, MOUTH + MOUTH_DIR * 0.24 + d * 0.17, 8)
    m.tube(path, lambda t: 0.032 - 0.01 * t, 'stamen', 'stamen', lambda t, a=a: {'a': a, 'u': t * 0.9}, seg=7)
    m.ball(path[-1], (0.07, 0.07, 0.07), 'wart', 'stamen', lambda t, a=a: {'a': a, 'u': 0.9}, seg=10, rings=6)
# corolle : 6 grands pétales + 6 petits
for k in range(6):
    for inner in (0, 1):
        a = 2 * math.pi * (k + 0.5 * inner) / 6 + math.pi / 2
        d = ring_dir(a)
        base = MOUTH + d * (0.22 if inner else 0.24) - MOUTH_DIR * (0.0 if inner else 0.06)
        fwd = (d * (0.62 if inner else 1.0) + MOUTH_DIR * (0.78 if inner else 0.36)).normalized()
        outn = MOUTH_DIR * 1.0 - d * 0.1
        face = max(0.0, -d.dot(S) if S.y < 0 else d.dot(-S))   # 1 = pétale qui retombe vers les yeux
        face = max(0.0, -(d.z))
        fwd = (fwd + MOUTH_DIR * 0.55 * face).normalized()
        ln = (0.38 if inner else 0.64) * (1 - 0.30 * face)
        wd = 0.27 if inner else 0.45
        m.blade(base, fwd, outn, ln, wd, 'petal_in' if inner else 'petal', 'petal',
                lambda t, a=a, inner=inner, d=d, base=base: {'a': a, 'u': t, 'inner': inner, 'd': d.copy(), 'base': base.copy()},
                thick=0.036, curl=0.20 if inner else -0.12, cup=0.20, nu=7 if inner else 8, nv=8 if inner else 10, tip=0.35)

# ---- yeux et arcades
for sx in (-1, 1):
    a = math.pi / 2 - sx * 0.40
    n = V(math.cos(a), math.sin(a), 0.12).normalized()
    c = body_point(a, 0.82, -0.030)
    tilt = Matrix.Rotation(sx * 0.35, 3, n)
    side = n.cross(V(0, 0, 1)).normalized(); up = side.cross(n).normalized()
    R = Matrix((side, n, up)).transposed()
    m.ball(c, (0.145, 0.095, 0.10), 'eye', 'eye', lambda t: {}, seg=16, rings=10, rot=tilt @ R)
    # arcade : une bractée dure au-dessus de l'oeil
    p0 = body_point(math.pi / 2 - sx * 0.13, 0.915, 0.055); p3 = body_point(math.pi / 2 - sx * 0.74, 1.05, 0.02)
    m.tube(bez(p0, p0 + n * 0.10 + V(0, 0, 0.035), p3 + n * 0.08, p3, 10), lambda t: 0.040 * (1 - t) ** 0.7 + 0.008, 'root', 'brow', lambda t: {'u': t}, seg=9)

# ---- verrues à spores sur le haut du bulbe
for k in range(11):
    a = rnd.uniform(0, 2 * math.pi)
    z = rnd.uniform(0.80, 1.28)
    if abs(math.atan2(math.sin(a - math.pi / 2), math.cos(a - math.pi / 2))) < 0.95:
        continue
    r = rnd.uniform(0.065, 0.095)
    m.ball(body_point(a, z, r * 0.1), (r, r, r * 0.85), 'wart', 'wart', lambda t: {}, seg=8, rings=5)

# ---- racines noueuses (pattes)
for k in range(7):
    a = 2 * math.pi * k / 7 + 0.22
    d = V(math.cos(a), math.sin(a), 0); s = V(-d.y, d.x, 0)
    bend = rnd.uniform(-0.18, 0.18)
    path = bez(d * 0.30 + V(0, 0, 0.30), d * 0.80 + s * bend + V(0, 0, 0.34), d * 0.98 + s * bend * 1.6 + V(0, 0, 0.06), d * rnd.uniform(1.18, 1.36) + s * bend * 0.3 + V(0, 0, 0.025), 14)
    m.tube(path, lambda t: (0.15 * (1 - t) ** 1.2 + 0.016) * (1 + 0.16 * math.sin(t * 23)), 'root', 'root', lambda t, a=a: {'a': a, 'u': t}, seg=11)
    for j, i in enumerate((6, 9)):
        p = path[i]; sd = s * (1 if (k + j) % 2 else -1)
        m.tube(bez(p, p + sd * 0.10 + d * 0.02, p + sd * 0.17 + d * 0.08 - V(0, 0, p.z * 0.6), p + sd * 0.21 + d * 0.16 - V(0, 0, p.z - 0.02), 8),
               lambda t: 0.045 * (1 - t) + 0.007, 'root', 'root', lambda t, a=a, i=i: {'a': a, 'u': i / 13}, seg=7)

# ---- feuilles bordeaux étalées au sol
for k in range(6):
    a = 2 * math.pi * k / 6 + 0.75
    d = V(math.cos(a), math.sin(a), 0)
    base = d * 0.52 + V(0, 0, 0.16)
    m.blade(base, (d + V(0, 0, 0.42)).normalized(), V(0, 0, 1), rnd.uniform(0.82, 1.02), 0.50, 'leaf', 'leaf',
            lambda t, a=a, base=base, d=d: {'a': a, 'u': t, 'base': base.copy(), 'd': d.copy()}, thick=0.022, curl=-0.26, cup=0.24, nu=8, nv=10, tip=0.5)


# ------------------------------------------------------------------------------------------------ texture peinte
def noise(h, w, scale, seed):
    r = np.random.default_rng(seed)
    gh, gw = int(h / scale) + 3, int(w / scale) + 3
    g = r.random((gh, gw))
    y = np.arange(h) / scale; x = np.arange(w) / scale
    y0 = y.astype(int); x0 = x.astype(int)
    fy = (y - y0)[:, None]; fx = (x - x0)[None, :]
    fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
    a = g[y0][:, x0]; b = g[y0][:, x0 + 1]; c = g[y0 + 1][:, x0]; d = g[y0 + 1][:, x0 + 1]
    return a * (1 - fx) * (1 - fy) + b * fx * (1 - fy) + c * (1 - fx) * fy + d * fx * fy


def col(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def ramp(t, stops):
    xs = [s[0] for s in stops]
    out = np.zeros(t.shape + (3,))
    for c in range(3):
        out[..., c] = np.interp(t, xs, [col(s[1])[c] for s in stops])
    return out


def mix(img, colour, mask):
    mask = np.clip(mask, 0, 1)[..., None]
    return img * (1 - mask) + col(colour) * mask


def spots(h, w, count, rmin, rmax, seed, vmin=0.0, vmax=1.0):
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w]
    out = np.zeros((h, w))
    for _ in range(count):
        cx = r.uniform(0, w); cy = r.uniform(vmin * h, vmax * h); rad = r.uniform(rmin, rmax)
        d = np.hypot((xx - cx), (yy - cy) * 1.2) / rad
        out = np.maximum(out, np.clip((1 - d) * 3, 0, 1))
    return out


def paint():
    atlas = np.zeros((ATLAS, ATLAS, 3))

    def put(name, img, seed):
        x, y, w, h = TILES[name]
        brush = (noise(h, w, 46, seed) - 0.5) * 0.08
        img = img * (1 + brush[..., None])
        if name not in ('eye',):   # couleurs plus sourdes, comme les autres ennemis (les yeux gardent leur éclat)
            grey = (img * np.array([0.30, 0.59, 0.11])).sum(axis=2, keepdims=True)
            img = (grey + (img - grey) * 0.74) * 0.88
        atlas[y:y + h, x:x + w] = np.clip(img, 0, 1)

    def uv(name):
        x, y, w, h = TILES[name]
        return list(np.meshgrid(np.linspace(0, 1, w), np.linspace(0, 1, h))) + [h, w]

    u, v, h, w = uv('bulb')
    img = ramp(v, [(0, '3a1a12'), (0.20, '6e3018'), (0.46, 'ab5a26'), (0.70, 'c98a44'), (1, 'd8b77a')])
    rib = np.abs(np.sin(u * math.pi * RIBS)) ** 0.6
    img = img * (0.66 + 0.44 * rib)[..., None]                                     # sillons des nervures
    wav = noise(h, w, 60, 3) * 3 + noise(h, w, 17, 4)
    veins = np.clip(1 - np.abs(np.sin(u * math.pi * RIBS * 5 + wav * 3.2)) * 3.2, 0, 1)
    img = mix(img, '7c2e18', veins * np.interp(v, [0, 0.5, 0.9, 1], [0.16, 0.10, 0.03, 0]))
    img = mix(img, 'fff0c4', np.clip((rib - 0.93) * 14, 0, 1) * 0.18 * np.interp(v, [0, 0.4, 1], [0, 0.6, 1]))
    img = mix(img, '8e3416', spots(h, w, 38, 14, 30, 11, 0.50, 0.90) * 0.45)
    img = mix(img, '3c1a10', np.clip((0.14 - v) * 7, 0, 1) * 0.8)
    put('bulb', img, 20)

    for name, stops, edge, vein, seed in (
            ('petal', [(0, '5c1a1e'), (0.25, 'a23524'), (0.55, 'dd6a28'), (0.8, 'f09a3a'), (1, 'ffd47a')], 'ffe3a0', '7a1f1a', 31),
            ('petal_in', [(0, '3d0d16'), (0.35, '82202a'), (0.7, 'cf5130'), (1, 'f6a350')], 'ffc878', '4a0d14', 32),
            ('bract', [(0, '4a2014'), (0.3, '9a4422'), (0.62, 'd4833c'), (0.86, 'efc382'), (1, '86301c')], 'f5dfae', '5e2a16', 33),
            ('leaf', [(0, '2e1018'), (0.3, '5c1b2b'), (0.65, '86293a'), (1, 'a8443c')], 'd8845c', '2a0a12', 34)):
        u, v, h, w = uv(name)
        s = u * 2 - 1
        img = ramp(v, stops) * (0.86 + 0.2 * (1 - np.abs(s)))[..., None]
        mid = np.clip(1 - np.abs(s) * 22, 0, 1) * (1 - v)
        side = np.clip(1 - np.abs(np.sin((v * 9 - np.abs(s) * 4.2 + noise(h, w, 40, seed) * 0.5) * math.pi)) * 5, 0, 1) * np.clip(1 - np.abs(s), 0, 1)
        fine = np.clip(1 - np.abs(np.sin(s * 34 + noise(h, w, 30, seed + 5) * 5)) * 3, 0, 1) * (1 - v) * 0.5
        img = mix(img, vein, np.maximum(mid * 0.7, side * 0.18) + fine * 0.0)
        img = mix(img, edge, np.clip((np.abs(s) - 0.80) * 5.5, 0, 1) * (0.35 + 0.65 * v))
        if name in ('petal', 'petal_in'):
            img = mix(img, 'ffe9b0', spots(h, w, 9, 9, 18, seed + 2, 0.2, 0.6) * 0.45)
        else:
            img = mix(img, '2e120a', spots(h, w, 8, 12, 24, seed + 2) * 0.2)
        put(name, img, seed + 10)

    u, v, h, w = uv('root')
    img = ramp(u, [(0, '5a3a22'), (0.4, '6e4a2c'), (0.8, '4c2f1c'), (1, '2e1c12')])
    grain = np.clip(1 - np.abs(np.sin(v * 46 + noise(h, w, 50, 41) * 9)) * 2.6, 0, 1)
    img = mix(img, '24140c', grain * 0.45)
    img = mix(img, 'a77d4c', np.clip(1 - np.abs(np.sin(v * 46 + noise(h, w, 50, 41) * 9 + 0.7)) * 3.4, 0, 1) * 0.2)
    img = mix(img, '8a5a3a', spots(h, w, 20, 8, 16, 42) * 0.3)
    put('root', img, 43)

    u, v, h, w = uv('neck')
    img = ramp(u, [(0, 'e9c47c'), (0.5, 'd57f34'), (1, '8e2c22')])
    img = img * (0.72 + 0.36 * np.abs(np.sin(v * math.pi * 12)) ** 0.5)[..., None]
    img = mix(img, '6a1f16', spots(h, w, 14, 10, 20, 51) * 0.4)
    put('neck', img, 52)

    u, v, h, w = uv('throat')
    img = ramp(v, [(0, 'b13a30'), (0.3, '66131c'), (0.75, '22040c'), (1, '0e0106')])
    img = mix(img, 'e0703c', np.clip(1 - np.abs(np.sin(u * math.pi * 14)) * 4, 0, 1) * (1 - v) * 0.7)
    img = mix(img, 'ffb040', np.clip((v - 0.8) * 5, 0, 1) * 0.55)
    put('throat', img, 61)

    # oeil : u = tour (devant = 0,25), v = bas -> haut
    u, v, h, w = uv('eye')
    d = np.hypot((u - 0.25) * 2.4, (v - 0.5) * 1.35)
    img = ramp(d, [(0, 'fff3a8'), (0.18, 'ffbe2e'), (0.36, 'd96a12'), (0.5, '3a0e06'), (2, '1c0804')])
    slit = np.clip((1 - np.hypot((u - 0.25) / 0.028, (v - 0.5) / 0.22)) * 4, 0, 1)
    img = mix(img, '140402', slit)
    img = mix(img, 'ffffff', np.clip((1 - np.hypot((u - 0.215) / 0.022, (v - 0.64) / 0.045)) * 4, 0, 1))
    put('eye', img, 71)

    u, v, h, w = uv('wart')
    img = ramp(v, [(0, '7a2a12'), (0.45, 'e0661c'), (0.75, 'ffab3c'), (1, 'ffe08a')])
    img = mix(img, 'fff0bc', spots(h, w, 6, 10, 20, 81, 0.5, 1.0) * 0.5)
    put('wart', img, 82)
    u, v, h, w = uv('tooth')
    put('tooth', ramp(u, [(0, '8a5a32'), (0.35, 'e3cc9a'), (1, 'fff6da')]), 91)
    u, v, h, w = uv('stamen')
    put('stamen', ramp(u, [(0, '7a1e1c'), (0.6, 'e8862e'), (1, 'ffd070')]), 92)
    return atlas


# ------------------------------------------------------------------------------------------------ animation
def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def keys(k, x):
    if x <= k[0][0]:
        return k[0][1]
    for (a, va), (b, vb) in zip(k, k[1:]):
        if x <= b:
            return va + (vb - va) * smooth(a, b, x)
    return k[-1][1]


def pose(clip, t):
    """paramètres globaux de la pose : gonflement, écrasement, bascule avant (rad), ouverture de la corolle (rad)."""
    br = math.sin(2 * math.pi * t / 2.0)
    if clip == "Idle":
        return dict(swell=0.032 * br, squash=-0.022 * br, lean=0.025 * math.sin(2 * math.pi * t / 2.0 + 1.2),
                    open=0.10 * math.sin(2 * math.pi * t / 2.0 - 0.6), shake=0.0, phase=2 * math.pi * t / 2.0, kick=0.0)
    # attaque : inspiration, crachat à SPIT, rebond, retour au calme (début et fin = pose neutre)
    calm = smooth(1.5, 2.2, t) * (1 - smooth(2.75, 3.0, t))
    b2 = math.sin(2 * math.pi * (t - 1.5) / 1.5) if t > 1.5 else 0.0
    return dict(
        swell=keys([(0, 0), (0.50, 0.17), (0.62, 0.20), (0.70, -0.05), (0.86, 0.06), (1.05, -0.03), (1.35, 0.01), (1.5, 0)], t) + 0.03 * b2 * calm,
        squash=keys([(0, 0), (0.50, 0.06), (0.62, 0.09), (0.70, -0.16), (0.86, 0.07), (1.05, -0.04), (1.35, 0.01), (1.5, 0)], t) - 0.02 * b2 * calm,
        lean=keys([(0, 0), (0.45, -0.22), (0.62, -0.27), (0.70, 0.30), (0.88, -0.10), (1.10, 0.06), (1.5, 0)], t),
        open=keys([(0, 0), (0.30, -0.55), (0.62, -0.72), (0.70, 0.55), (0.95, 0.34), (1.25, 0.10), (1.6, 0)], t) + 0.09 * b2 * calm,
        shake=keys([(0, 0), (0.30, 0.4), (0.62, 1.0), (0.70, 0.0), (3.0, 0.0)], t),
        phase=2 * math.pi * t / 1.5,
        kick=keys([(0, 0), (0.62, 0), (0.72, 1.0), (1.1, 0.0), (3.0, 0)], t))


def deform(p, kind, at, P):
    p = p.copy()
    if kind == 'petal':
        # rotation autour de la charnière (tangente à la lèvre) : positif = s'ouvre
        axis = at['d'].cross(MOUTH_DIR).normalized()
        ang = -P['open'] * (0.75 if at['inner'] else 1.0) * (0.35 + 0.65 * at['u']) - 0.05 * math.sin(P['phase'] + at['a'] * 2) * at['u']
        p = at['base'] + Matrix.Rotation(ang, 3, axis) @ (p - at['base'])
    elif kind == 'stamen':
        d = ring_dir(at['a'])
        p += d * (0.09 * P['open'] + 0.025 * math.sin(P['phase'] * 2 + at['a'] * 3)) * at['u'] ** 2
        p += MOUTH_DIR * 0.12 * P['kick'] * at['u']
    elif kind == 'leaf':
        axis = at['d'].cross(V(0, 0, 1)).normalized()
        ang = (0.07 * math.sin(P['phase'] + at['a'] * 3) + 0.5 * max(0.0, -P['squash']) - 0.25 * P['swell']) * at['u']
        p = at['base'] + Matrix.Rotation(ang, 3, axis) @ (p - at['base'])
        return p
    elif kind == 'root':
        d = V(math.cos(at['a']), math.sin(at['a']), 0); s = V(-d.y, d.x, 0)
        w = at['u']
        p += s * 0.022 * math.sin(P['phase'] + at['a'] * 4) * w * w
        p += d * (0.05 * P['swell'] / 0.17 - 0.04 * P['kick']) * math.sin(math.pi * w)
        p.z += max(0.0, P['kick']) * 0.07 * math.sin(math.pi * min(1.0, w * 1.4))
        return p
    elif kind in ('mouthpart',):
        pass
    if kind in ('lip', 'throat', 'tooth'):
        # la gueule se dilate à l'ouverture
        rel = p - MOUTH
        radial = rel - MOUTH_DIR * rel.dot(MOUTH_DIR)
        p += radial * max(-0.25, 0.28 * P['open'])
    # corps : gonflement + écrasement au-dessus du sol, puis bascule autour de la base
    w = smooth(0.08, 0.55, p.z)
    belly = math.exp(-((p.z - 0.65) / 0.45) ** 2)
    sx = 1 + (P['swell'] * (0.45 + 0.75 * belly) - 0.35 * P['squash']) * w
    sz = 1 + P['squash'] * w
    q = V(p.x * sx, p.y * sx, 0.10 + (p.z - 0.10) * sz)
    pivot = V(0, 0, 0.25)
    q = pivot + Matrix.Rotation(-P['lean'] * w, 3, 'X') @ (q - pivot)
    if P['shake'] > 0:
        q.x += 0.028 * P['shake'] * math.sin(P['phase'] * 19) * w
    return q


# ------------------------------------------------------------------------------------------------ normales + export
F = np.array(m.F, dtype=np.int32)
N = len(m.P)
# sommets confondus au repos (coutures UV) : normale commune
group = np.arange(N)
seen = {}
for i, (p, k) in enumerate(zip(m.P, m.part)):
    key = (k, round(p.x, 4), round(p.y, 4), round(p.z, 4))
    group[i] = seen.setdefault(key, i)


def normals(pos):
    n = np.zeros((N, 3))
    fn = np.cross(pos[F[:, 1]] - pos[F[:, 0]], pos[F[:, 2]] - pos[F[:, 0]])
    for c in range(3):
        np.add.at(n, group[F[:, c]], fn)
    n = n[group]
    n /= np.maximum(1e-9, np.linalg.norm(n, axis=1))[:, None]
    return n


rest = np.array([[p.x, p.y, p.z] for p in m.P])
clips = []
for name, length in CLIPS:
    count = int(round(length * FPS))
    frames = []
    for f in range(count):
        t = length * f / count
        P = pose(name, t)
        pos = np.array([tuple(deform(p, k, a, P)) for p, k, a in zip(m.P, m.part, m.attr)])
        frames.append((pos, normals(pos)))
    clips.append((name, length, frames))


def to_unity(a):
    return a[:, [0, 2, 1]].astype(np.float32)


def to_unity_pos(a):
    return (a[:, [0, 2, 1]] * SCALE).astype(np.float32)


def export():
    import os
    os.makedirs(os.path.dirname(OUT_BYTES), exist_ok=True)
    with open(OUT_BYTES, 'wb') as fh:
        fh.write(struct.pack('<iii', N, len(F), len(clips)))
        fh.write(np.array(m.UV, dtype=np.float32).tobytes())
        fh.write(F[:, [0, 2, 1]].astype(np.int32).tobytes())   # échange d'axes = miroir : sens des triangles inversé
        p0, n0 = clips[0][2][0]
        fh.write(to_unity_pos(p0).tobytes()); fh.write(to_unity(n0).tobytes())
        for name, length, frames in clips:
            b = name.encode('ascii')
            fh.write(struct.pack('<i', len(b))); fh.write(b)
            fh.write(struct.pack('<fi', length, len(frames)))
            for pos, nrm in frames:
                fh.write(to_unity_pos(pos).tobytes()); fh.write(to_unity(nrm).tobytes())
        m_pt = deform(MOUTH, 'neck', {}, pose("Attack", SPIT))
        fh.write(struct.pack('<fff', m_pt.x * SCALE, m_pt.z * SCALE, m_pt.y * SCALE))   # bouche à l'instant du crachat


atlas = paint()
img = bpy.data.images.get('Bulb_Albedo') or bpy.data.images.new('Bulb_Albedo', ATLAS, ATLAS, alpha=True)
rgba = np.ones((ATLAS, ATLAS, 4), dtype=np.float32); rgba[..., :3] = atlas
img.pixels.foreach_set(rgba.ravel())
import os
os.makedirs(os.path.dirname(OUT_TEX), exist_ok=True)
img.filepath_raw = OUT_TEX; img.file_format = 'PNG'; img.save()

# aperçu dans Blender : objet texturé, posable sur n'importe quelle image d'un clip
col_ = bpy.data.collections.get('Bulb')
if col_ is None:
    col_ = bpy.data.collections.new('Bulb'); bpy.context.scene.collection.children.link(col_)
for o in list(col_.objects):
    bpy.data.objects.remove(o)
me = bpy.data.meshes.new('SM_Bulb')
me.from_pydata([tuple(p) for p in rest], [], [tuple(int(i) for i in f) for f in F])
layer = me.uv_layers.new(name='UVMap')
for poly in me.polygons:
    for li in poly.loop_indices:
        layer.data[li].uv = m.UV[me.loops[li].vertex_index]
    poly.use_smooth = True
mat = bpy.data.materials.new('M_Bulb'); mat.use_nodes = True
nt = mat.node_tree
bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.8
me.materials.append(mat)
ob = bpy.data.objects.new('Bulb', me); col_.objects.link(ob)


def show(clip, t):
    P = pose(clip, t)
    me.vertices.foreach_set('co', np.array([tuple(deform(p, k, a, P)) for p, k, a in zip(m.P, m.part, m.attr)], dtype=np.float32).ravel())
    me.update()


bpy.app.driver_namespace['bulb_show'] = show
export()
print('verts', N, 'tris', len(F), 'frames', [(c[0], len(c[2])) for c in clips], 'bounds', rest.min(0).round(2), rest.max(0).round(2))
