import bpy, bmesh, math, random
from mathutils import Vector, Matrix

# Projectiles des boss 1 et 2, v2 (2026-11-28, retour utilisateur : « refaire un travail total [...] bien plus de détails,
# ils se ressemblent trop, enlever le cristal, s'inspirer de la texture des boss, éviter le vert »).
# Plusieurs pistes par boss ; tout le détail est dans la forme + la couleur des sommets (linéaire), chaque pièce est une
# coque lisse séparée : le contour « trait d'encre » du shader Aether/PaintedProjectile dessine chaque écaille / nervure.
# Repère : +Y = avant (sens du tir), +Z = dessus (vu par la caméra). Taille : environ 2 unités de long.
#  Dragon de Mana (argent, ardoise, membranes bleu nuit, lueur cyan) :
#   D1 Souffle écaillé | D2 Aile-lame (croissant de membrane) | D3 Crocs jumeaux | D4 Tête de wyrm
#  Cerf Ancestral (pelage blanc ivoire, bois brun chaud, or, petites fleurs) :
#   C1 Ramure | C2 Couronne de bois | C3 Graine ancienne | C4 Empreinte-esprit (volutes de pelage + bois)

OUT = r"C:\Users\jules\My project\Aether\Assets\Game\3D Models\Lot1"


def lin(c):
    return tuple(((v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c)


def hexc(h):
    return (int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255)


def mix(a, b, t):
    t = max(0.0, min(1.0, t))
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def ramp(stops, t):
    if t <= stops[0][0]:
        return stops[0][1]
    for (a, ca), (b, cb) in zip(stops, stops[1:]):
        if t <= b:
            return mix(ca, cb, (t - a) / max(1e-6, b - a))
    return stops[-1][1]


class Mesh:
    def __init__(self):
        self.v, self.c, self.f = [], [], []

    def vert(self, p, col, glow=0.0):
        self.v.append(Vector(p))
        self.c.append(lin(col) + (glow,))   # alpha = part émissive (non éclairée)
        return len(self.v) - 1

    def grid(self, rows, close_u=False, flip=False):
        for a, b in zip(rows, rows[1:]):
            n = len(a)
            for i in range(n if close_u else n - 1):
                j = (i + 1) % n
                q = [a[i], a[j], b[j], b[i]]
                q = list(dict.fromkeys(q))
                if len(q) >= 3:
                    self.f.append(q[::-1] if flip else q)

    # tube effilé le long d'une liste de points
    def tube(self, pts, radii, col, seg=10, glow=0.0, flat=1.0, up=(0, 0, 1)):
        pts = [Vector(p) for p in pts]
        rows = []
        n = len(pts)
        for k, p in enumerate(pts):
            d = (pts[min(k + 1, n - 1)] - pts[max(k - 1, 0)]).normalized()
            u = Vector(up)
            if abs(d.dot(u)) > 0.95:
                u = Vector((1, 0, 0))
            side = d.cross(u).normalized()
            top = side.cross(d).normalized()
            t = k / (n - 1)
            r = radii(t) if callable(radii) else radii[k]
            ring = []
            for i in range(seg):
                a = 2 * math.pi * i / seg
                ring.append(self.vert(p + side * math.cos(a) * r + top * math.sin(a) * r * flat,
                                      col(t, math.sin(a), a) if callable(col) else col, glow))
            rows.append(ring)
        self.grid(rows, close_u=True)
        for ring, rev in ((rows[0], True), (rows[-1], False)):
            c = sum((self.v[i] for i in ring), Vector()) / len(ring)
            ci = self.vert(c, self.srgb_of(ring[0]), glow)
            for i in range(len(ring)):
                j = (i + 1) % len(ring)
                self.f.append([ci, ring[j], ring[i]] if not rev else [ci, ring[i], ring[j]])

    def srgb_of(self, i):
        return tuple((v * 12.92) if v <= 0.0031308 else (1.055 * v ** (1 / 2.4) - 0.055) for v in self.c[i][:3])

    def ball(self, center, radii, col, seg=24, rings=16, glow=0.0, rot=None):
        c = Vector(center)
        M = rot or Matrix.Identity(3)
        rows = []
        for j in range(rings + 1):
            th = math.pi * j / rings
            row = []
            for i in range(seg):
                ph = 2 * math.pi * i / seg
                d = Vector((math.sin(th) * math.cos(ph), math.cos(th), math.sin(th) * math.sin(ph)))
                p = c + M @ Vector((d.x * radii[0], d.y * radii[1], d.z * radii[2]))
                row.append(self.vert(p, col(d) if callable(col) else col, glow))
            rows.append(row)
        self.grid(rows, close_u=True)

    # écaille / plume / bractée : bouclier bombé à épaisseur. base -> pointe le long de `fwd`, face externe vers `out`
    def scale(self, base, fwd, out, length, width, col, thick=0.035, curl=0.18, nu=9, nv=7, keel=0.05, glow=0.0):
        base, fwd, out = Vector(base), Vector(fwd).normalized(), Vector(out).normalized()
        out = (out - fwd * out.dot(fwd)).normalized()
        side = fwd.cross(out).normalized()
        layers = []
        for layer in (1, 0):
            rows = []
            for j in range(nv):
                t = j / (nv - 1)
                w = width * 0.5 * (math.sin(math.pi * min(0.97, 0.16 + t * 0.84)) ** 0.75) * (1 - t ** 3 * 0.65)
                if j == nv - 1:
                    w = 0.004
                row = []
                for i in range(nu):
                    s = -1 + 2 * i / (nu - 1)
                    bulge = (1 - s * s) * thick * (2.2 if layer else 0.2)
                    ridge = keel * max(0, 1 - abs(s) * 3) * (1 if layer else 0) * (1 - t)
                    p = base + fwd * (t * length) + side * (s * w) + out * (bulge + ridge + curl * t * t * length)
                    cc = col(t, s) if callable(col) else col
                    if not layer:
                        cc = mix(cc, (0.02, 0.02, 0.05), 0.55)
                    row.append(self.vert(p, cc, glow))
                rows.append(row)
            layers.append(rows)
            self.grid(rows, flip=(layer == 0))
        top, bot = layers[0], layers[1]
        for j in range(nv - 1):
            for i in (0, nu - 1):
                q = [top[j][i], top[j + 1][i], bot[j + 1][i], bot[j][i]]
                self.f.append(q if i == 0 else q[::-1])

    def build(self, name, x):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.validate()
        att = me.color_attributes.new("Col", 'FLOAT_COLOR', 'POINT')
        for i, c in enumerate(self.c):
            att.data[i].color = c
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        for p in me.polygons:
            p.use_smooth = True
        old = bpy.data.objects.get(name)
        if old:
            bpy.data.objects.remove(old)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = (x, 0, 0)
        return ob


def bez(p0, p1, p2, p3, n):
    out = []
    for k in range(n):
        t = k / (n - 1)
        u = 1 - t
        out.append(Vector(p0) * u ** 3 + Vector(p1) * 3 * u * u * t + Vector(p2) * 3 * u * t * t + Vector(p3) * t ** 3)
    return out


# ------------------------------------------------------------------ palettes
SLATE_D, SLATE, SILVER, SILVER_L = hexc("232A45"), hexc("4E5A78"), hexc("AEB8CC"), hexc("EEF2F8")
NIGHT, WINGPUR = hexc("2B2F5C"), hexc("6F5FB4")
CYAN, CYAN_L = hexc("35D3E8"), hexc("C8FBFF")
BONE, BONE_D = hexc("C3CEE6"), hexc("66759C")

IVORY, IVORY_L, IVORY_D = hexc("EDE3CC"), hexc("FFFAEC"), hexc("B7A183")
BARK_D, BARK, BARK_L = hexc("3C2417"), hexc("74482A"), hexc("B07B45")
GOLD_D, GOLD, GOLD_L = hexc("9A6414"), hexc("E4AA32"), hexc("FFE08A")
FUR_B = hexc("C9D6EE")


def scale_col(t, s):
    c = ramp([(0, SLATE_D), (0.4, SLATE), (0.72, SILVER), (1, SILVER_L)], t)
    c = mix(c, SILVER_L, max(0, abs(s) - 0.68) * 2.6)           # liseré clair
    return mix(c, SLATE_D, max(0, 1 - abs(s) * 7) * 0.5)         # nervure


def horn_col(t, up, a):
    c = ramp([(0, BONE_D), (0.35, BONE), (1, SILVER_L)], t)
    return mix(c, BONE_D, (0.5 + 0.5 * math.sin(t * 46)) ** 6 * 0.6 * (1 - t))   # anneaux de croissance


# ------------------------------------------------------------------ D1 Souffle écaillé
def dragon_breath():
    m = Mesh()
    m.ball((0, 0.18, 0), (0.40, 0.46, 0.40), lambda d: ramp([(0, SLATE_D), (0.55, CYAN), (1, CYAN_L)], d.y), glow=0.75)
    m.ball((0, 0.05, 0), (0.42, 0.40, 0.42), lambda d: mix(NIGHT, SLATE, d.z * 0.5 + 0.5))
    rings = [(0.50, 7, 0.25, 0.52, 0.30), (0.26, 8, 0.38, 0.66, 0.36), (-0.04, 8, 0.43, 0.74, 0.36), (-0.34, 6, 0.30, 0.62, 0.28)]
    for r, (y, n, rad, ln, wd) in enumerate(rings):
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * (r % 2)) / n + 0.2
            out = Vector((math.cos(a), 0, math.sin(a)))
            base = Vector((0, y, 0)) + out * rad
            m.scale(base, Vector((out.x * 0.12, -1, out.z * 0.12)), out, ln, wd, scale_col, curl=0.14 if r < 3 else 0.28)
    for sx in (-1, 1):
        m.tube(bez((sx * 0.24, 0.30, 0.24), (sx * 0.55, 0.05, 0.38), (sx * 0.66, -0.35, 0.40), (sx * 0.52, -0.72, 0.48), 14),
               lambda t: 0.085 * (1 - t) + 0.008, horn_col)
    for k, (dx, dz, ln) in enumerate(((0, 0, 1.15), (0.22, -0.05, 0.8), (-0.22, -0.05, 0.8))):
        m.tube(bez((dx, -0.55, dz), (dx * 1.7, -0.85, dz + 0.08), (dx * 0.4 - 0.12, -0.55 - ln * 0.7, dz), (dx * 1.4 + 0.05, -0.55 - ln, dz), 16),
               lambda t: 0.095 * (1 - t) ** 1.3 + 0.004, lambda t, u, a: ramp([(0, CYAN_L), (0.4, CYAN), (1, WINGPUR)], t), seg=8, glow=0.7)
    m.tube([(0, 0.55, 0), (0, 0.80, 0), (0, 1.0, 0)], [0.13, 0.07, 0.006], lambda t, u, a: mix(CYAN_L, SILVER_L, t), glow=0.6)
    return m


# ------------------------------------------------------------------ D2 Aile-lame : croissant de membrane tendue sur des os
def dragon_wing():
    m = Mesh()
    for sx in (-1, 1):
        root = Vector((0, 0.55, 0))
        elbow = Vector((sx * 0.62, 0.55, 0.12))
        tip = Vector((sx * 1.18, -0.34, 0.02))
        lead = bez(root, (sx * 0.22, 0.84, 0.08), (sx * 0.45, 0.72, 0.12), elbow, 9) + bez(elbow, (sx * 0.92, 0.38, 0.12), (sx * 1.14, 0.08, 0.08), tip, 10)[1:]
        fingers = [tip, Vector((sx * 0.80, -0.50, 0.0)), Vector((sx * 0.44, -0.46, 0.0)), Vector((sx * 0.08, -0.40, 0.0))]
        # membrane festonnée entre le bord d'attaque et les doigts
        nu, nv = 25, 9
        rows = []
        for j in range(nv):
            v = j / (nv - 1)
            row = []
            for i in range(nu):
                u = i / (nu - 1)
                a = lead[int(round((1 - u) * 0 + u * (len(lead) - 1)))]
                seg = min(2.999, (1 - u) * 3)
                k = int(seg); f = seg - k
                b = fingers[k].lerp(fingers[k + 1], f)
                b = b + Vector((0, math.sin(math.pi * f) * 0.17, 0))
                p = a.lerp(b, v)
                p.z -= math.sin(math.pi * v) * 0.04
                c = ramp([(0, SILVER), (0.22, WINGPUR), (0.62, WINGPUR), (0.82, hexc("4B4796")), (0.93, CYAN), (1, CYAN_L)], v)
                c = mix(c, hexc("A99BE6"), max(0, math.sin(u * math.pi * 6)) ** 4 * 0.45 * (1 - v))
                c = mix(c, SLATE_D, (0.5 + 0.5 * math.sin(u * 55 + v * 7)) ** 8 * 0.35)
                row.append(m.vert(p, c, 0.65 if j == nv - 1 else 0.0))
            rows.append(row)
        m.grid(rows)
        under = [[m.vert(m.v[i] - Vector((0, 0, 0.025)), NIGHT) for i in r] for r in rows]
        m.grid(under, flip=True)
        # bords refermés : coque close, sinon l'orientation des faces est aléatoire et on voit le dessous (bleu nuit)
        loop = lambda g: g[0] + [r[-1] for r in g[1:]] + g[-1][::-1][1:] + [r[0] for r in g[::-1][1:-1]]
        lt, lu = loop(rows), loop(under)
        for i in range(len(lt)):
            j = (i + 1) % len(lt)
            m.f.append([lt[i], lu[i], lu[j], lt[j]])
        m.tube(lead, lambda t: 0.11 * (1 - t) + 0.025, lambda t, u, a: mix(mix(SILVER, SILVER_L, max(0, u)), SLATE, (0.5 + 0.5 * math.sin(t * 40)) ** 8))
        for k, fg in enumerate(fingers[1:3], 1):
            m.tube(bez(elbow, elbow.lerp(fg, 0.35) + Vector((0, 0.08, 0.05)), elbow.lerp(fg, 0.7) + Vector((0, 0.04, 0.03)), fg + Vector((0, -0.06, 0)), 9),
                   lambda t: 0.05 * (1 - t) + 0.008, horn_col, seg=8)
        m.tube([elbow, elbow + Vector((sx * 0.10, 0.18, 0.04)), elbow + Vector((sx * 0.10, 0.36, 0.03))], [0.07, 0.045, 0.004], horn_col)
        for i, k in enumerate((3, 6, 11, 14)):
            p = lead[k]
            m.scale(p + Vector((0, 0.02, 0.05)), (sx * (0.2 + i * 0.22), -0.55, 0), (0, 0, 1), 0.28, 0.18, scale_col)
    m.ball((0, 0.46, 0.04), (0.19, 0.30, 0.17), lambda d: mix(NIGHT, SLATE, d.z * 0.5 + 0.5))
    for j in range(3):
        m.scale((0, 0.66 - j * 0.20, 0.17), (0, -1, 0), (0, 0, 1), 0.34, 0.26, scale_col)
    m.ball((0, 0.50, 0.21), (0.07, 0.10, 0.06), lambda d: mix(CYAN, CYAN_L, d.z), glow=1.0)
    m.tube([(0, 0.70, 0.03), (0, 0.92, 0.03), (0, 1.08, 0.03)], [0.09, 0.05, 0.004], horn_col)
    return m


# ------------------------------------------------------------------ D3 Crocs jumeaux autour d'un souffle
def dragon_fangs():
    m = Mesh()
    for sx in (-1, 1):
        path = bez((sx * 0.30, -0.35, 0), (sx * 0.78, 0.05, 0.05), (sx * 0.62, 0.72, 0.05), (sx * 0.08, 1.05, 0), 20)
        m.tube(path, lambda t: 0.19 * (1 - t) ** 0.8 + 0.006, horn_col, seg=14)
        for i in range(4):
            p = path[2 + i * 4]
            m.scale(p + Vector((sx * 0.10, 0, 0.06)), (sx * 0.5, -0.8, 0.05), (sx * 0.4, 0, 1), 0.46 - i * 0.07, 0.26 - i * 0.04, scale_col)
        for j in range(3):
            m.scale((sx * (0.22 + j * 0.06), -0.35 - j * 0.05, 0.05), (sx * (0.25 + j * 0.2), -1, 0), (0, 0, 1), 0.55 - j * 0.08, 0.27, scale_col)
    m.ball((0, 0.20, 0), (0.25, 0.31, 0.22), lambda d: ramp([(0, CYAN), (1, CYAN_L)], d.z * 0.5 + 0.5), glow=1.0)
    for k in range(3):
        a0 = k * 2 * math.pi / 3
        pts = [Vector((math.cos(a0 + t * 4.2) * 0.36 * (1 - t * 0.3), 0.55 - t * 1.0, math.sin(a0 + t * 4.2) * 0.26 + 0.02)) for t in [i / 18 for i in range(19)]]
        m.tube(pts, lambda t: 0.045 * math.sin(math.pi * min(0.98, t + 0.02)) + 0.004, lambda t, u, a: mix(CYAN_L, WINGPUR, t), seg=7, glow=0.7)
    m.ball((0, -0.28, 0.02), (0.30, 0.26, 0.20), lambda d: mix(NIGHT, SLATE, d.z * 0.5 + 0.5))
    m.scale((0, -0.12, 0.20), (0, -1, 0), (0, 0, 1), 0.55, 0.38, scale_col, keel=0.09)
    m.tube(bez((0, -0.5, 0), (0.18, -0.8, 0), (-0.18, -1.0, 0), (0.02, -1.25, 0), 14), lambda t: 0.11 * (1 - t) + 0.005,
           lambda t, u, a: ramp([(0, SLATE), (0.5, WINGPUR), (1, CYAN)], t), glow=0.35)
    return m


# ------------------------------------------------------------------ D4 Tête de wyrm (souffle vivant à la forme du dragon)
def dragon_head():
    m = Mesh()
    skin = lambda d: mix(mix(SLATE_D, SILVER, d.z * 0.55 + 0.45), SILVER_L, max(0, d.z - 0.75) * 2)
    m.ball((0, 0.12, 0.02), (0.40, 0.46, 0.27), skin)
    m.ball((0, 0.62, 0.0), (0.23, 0.44, 0.17), skin)
    m.ball((0, 0.55, -0.17), (0.17, 0.40, 0.08), lambda d: mix(NIGHT, SLATE, d.z * 0.5 + 0.5))
    m.ball((0, 0.68, -0.09), (0.14, 0.30, 0.07), lambda d: mix(CYAN, CYAN_L, d.y), glow=1.0)
    for sx in (-1, 1):
        m.ball((sx * 0.22, 0.34, 0.20), (0.09, 0.15, 0.07), lambda d: CYAN_L if d.z > 0.4 else CYAN, glow=1.0, rot=Matrix.Rotation(sx * 0.45, 3, 'Z'))
        m.ball((sx * 0.235, 0.35, 0.265), (0.020, 0.10, 0.02), NIGHT)
        m.tube(bez((sx * 0.07, 0.50, 0.20), (sx * 0.32, 0.46, 0.34), (sx * 0.40, 0.18, 0.32), (sx * 0.52, -0.05, 0.28), 10),
               lambda t: 0.075 * (1 - t) + 0.012, lambda t, u, a: mix(SLATE, SILVER_L, max(0, u)))        # arcade
        m.ball((sx * 0.09, 0.98, 0.07), (0.045, 0.06, 0.035), NIGHT)                                        # naseau
        m.tube(bez((sx * 0.24, -0.08, 0.20), (sx * 0.52, -0.40, 0.34), (sx * 0.52, -0.80, 0.34), (sx * 0.30, -1.16, 0.44), 18),
               lambda t: 0.12 * (1 - t) + 0.006, horn_col, seg=12)                                           # grandes cornes
        m.tube(bez((sx * 0.38, 0.02, 0.06), (sx * 0.68, -0.16, 0.10), (sx * 0.74, -0.40, 0.10), (sx * 0.72, -0.64, 0.14), 11),
               lambda t: 0.072 * (1 - t) + 0.004, horn_col)
        for k in range(3):                                                                                   # collerette
            m.scale((sx * 0.30, -0.04 - k * 0.14, 0.02), (sx * (0.8 - k * 0.2), -1, 0), (0, 0, 1), 0.60 - k * 0.08, 0.28,
                    lambda t, s: ramp([(0, SLATE_D), (0.45, WINGPUR), (0.85, SLATE), (1, CYAN)], t))
        for k in range(4):                                                                                   # dents
            y = 0.54 + k * 0.13
            m.tube([(sx * (0.20 - k * 0.022), y, -0.07), (sx * (0.25 - k * 0.025), y - 0.03, -0.17)], [0.032, 0.003], BONE, seg=6)
    for j in range(5):
        m.scale((0, 0.62 - j * 0.20, 0.17 + min(j, 3) * 0.045), (0, -1, 0), (0, 0, 1), 0.34 + j * 0.02, 0.24 + j * 0.015, scale_col, keel=0.08)
    for sx in (-1, 1):
        for j in range(3):
            m.scale((sx * 0.23, 0.16 - j * 0.22, 0.16), (sx * 0.2, -1, 0), (sx * 0.5, 0, 1), 0.34, 0.22, scale_col)
    for k, dx in enumerate((-0.20, 0, 0.20)):
        m.tube(bez((dx, -0.32, 0), (dx * 2.0, -0.75, 0.05), (dx * -0.5, -1.0, 0), (dx * 1.5, -1.45 + abs(dx), 0), 18),
               lambda t: 0.14 * (1 - t) ** 1.4 + 0.004, lambda t, u, a: ramp([(0, SLATE), (0.3, CYAN), (0.65, WINGPUR), (1, NIGHT)], t), seg=9, glow=0.45)
    return m


# ------------------------------------------------------------------ cerf : bois
def antler_col(t, up, a):
    c = ramp([(0, BARK_D), (0.25, BARK), (0.55, BARK_L), (0.8, IVORY), (1, IVORY_L)], t)
    c = mix(c, BARK_D, (0.5 + 0.5 * math.sin(a * 5 + t * 9)) ** 5 * 0.55 * (1 - t))    # stries de l'écorce
    return mix(c, IVORY_L, max(0, up - 0.6) * 0.5)


def flower(m, p, r, up=(0, 0, 1), petal=IVORY_L, heart=GOLD):
    p, up = Vector(p), Vector(up).normalized()
    ref = Vector((1, 0, 0)) if abs(up.x) < 0.9 else Vector((0, 1, 0))
    a = up.cross(ref).normalized(); b = up.cross(a)
    for k in range(5):
        an = k * 2 * math.pi / 5
        d = a * math.cos(an) + b * math.sin(an)
        m.scale(p, d, up, r, r * 0.85, lambda t, s: mix(FUR_B, petal, t * 1.6), thick=0.012, curl=0.15, nu=7, nv=5, keel=0)
    m.ball(p + up * 0.03, (r * 0.28, r * 0.28, r * 0.28), lambda d: mix(GOLD_D, GOLD_L, d.z * 0.5 + 0.5), seg=10, rings=8, glow=0.5)


def gold_ring(m, center, axis, R, r=0.035, n=24):
    c, ax = Vector(center), Vector(axis).normalized()
    ref = Vector((1, 0, 0)) if abs(ax.x) < 0.9 else Vector((0, 0, 1))
    a = ax.cross(ref).normalized(); b = ax.cross(a)
    pts = [c + (a * math.cos(2 * math.pi * i / n) + b * math.sin(2 * math.pi * i / n)) * R for i in range(n + 1)]
    m.tube(pts, lambda t: r, lambda t, u, ang: ramp([(0, GOLD_D), (0.6, GOLD), (1, GOLD_L)], u * 0.5 + 0.5), seg=8, glow=0.15, up=tuple(ax))


# ------------------------------------------------------------------ C1 Ramure : bois ramifiés, pointe vers l'avant
def deer_antler():
    m = Mesh()
    for sx in (-1, 1):
        beam = bez((sx * 0.06, -0.70, 0), (sx * 0.66, -0.38, 0.10), (sx * 0.70, 0.45, 0.12), (sx * 0.16, 1.10, 0.02), 22)
        m.tube(beam, lambda t: 0.135 * (1 - t) ** 0.7 + 0.012, antler_col, seg=12)
        for k, (i, dx, dy, ln) in enumerate(((5, 0.55, 0.30, 0.62), (10, 0.45, 0.45, 0.55), (15, 0.30, 0.42, 0.40))):
            p = beam[i]
            m.tube(bez(p, p + Vector((sx * dx * 0.55, dy * 0.10, 0.04)), p + Vector((sx * dx * 0.75, dy * 0.60, 0.08)), p + Vector((sx * dx * 0.60, dy * 1.15, 0.05)), 12),
                   lambda t: (0.075 - k * 0.012) * (1 - t) + 0.008, lambda t, u, a: antler_col(0.25 + t * 0.75, u, a), seg=9)
        gold_ring(m, beam[3], beam[4] - beam[2], 0.135, 0.028)
        flower(m, beam[8] + Vector((sx * 0.02, 0, 0.12)), 0.17)
    m.ball((0, -0.66, 0.02), (0.24, 0.24, 0.17), lambda d: mix(IVORY_D, IVORY_L, d.z * 0.5 + 0.5))
    for k in range(9):
        a = math.radians(200 + k * 17.5)
        m.scale((math.cos(a) * 0.14, -0.66 + math.sin(a) * 0.14, 0.03), (math.cos(a) * 0.6, -1, 0), (0, 0, 1), 0.52 + 0.16 * (1 - abs(k - 4) / 4), 0.20,
                lambda t, s: ramp([(0, IVORY_D), (0.45, IVORY_L), (1, FUR_B)], t), curl=0.06)
    gold_ring(m, (0, -0.64, 0.14), (0, 0, 1), 0.15, 0.03)
    m.ball((0, -0.64, 0.17), (0.10, 0.10, 0.07), lambda d: mix(GOLD, GOLD_L, d.z), glow=0.9)
    return m


# ------------------------------------------------------------------ C2 Couronne de bois : anneau tressé, bois en pointes, cœur d'or
def deer_crown():
    m = Mesh()
    for k in range(3):
        n = 60
        pts = []
        for i in range(n + 1):
            a = 2 * math.pi * i / n
            R = 0.52 + 0.075 * math.cos(a * 6 + k * 2.09)
            pts.append(Vector((math.cos(a) * R, math.sin(a) * R, 0.075 * math.sin(a * 6 + k * 2.09))))
        base = (BARK, BARK_L, IVORY_D)[k]
        m.tube(pts, lambda t: 0.072, lambda t, u, a, base=base: mix(mix(BARK_D, base, u * 0.6 + 0.75), IVORY, (0.5 + 0.5 * math.sin(t * 150)) ** 10 * 0.45), seg=9)
    for i in range(6):
        a = 2 * math.pi * i / 6
        d = Vector((math.cos(a), math.sin(a), 0)); s = Vector((-d.y, d.x, 0))
        p0 = d * 0.52
        main = bez(p0, p0 + d * 0.28 + s * 0.02, p0 + d * 0.42 + s * 0.20, p0 + d * 0.40 + s * 0.46, 12)
        m.tube(main, lambda t: 0.085 * (1 - t) + 0.008, lambda t, u, an: antler_col(0.2 + t * 0.8, u, an), seg=9)
        q = main[4]
        m.tube(bez(q, q + d * 0.12, q + d * 0.24 + s * 0.02, q + d * 0.30 + s * 0.12, 8), lambda t: 0.045 * (1 - t) + 0.006,
               lambda t, u, an: antler_col(0.4 + t * 0.6, u, an), seg=8)
        gold_ring(m, d * 0.53, s, 0.11, 0.022, 14)
        a2 = a + math.pi / 6
        flower(m, Vector((math.cos(a2) * 0.53, math.sin(a2) * 0.53, 0.14)), 0.135)
        m.tube(bez(Vector((math.cos(a2) * 0.46, math.sin(a2) * 0.46, 0)), Vector((math.cos(a2 + 0.3) * 0.32, math.sin(a2 + 0.3) * 0.32, 0.02)),
                   Vector((math.cos(a2 + 0.6) * 0.24, math.sin(a2 + 0.6) * 0.24, 0.02)), Vector((math.cos(a2 + 0.9) * 0.14, math.sin(a2 + 0.9) * 0.14, 0)), 10),
               lambda t: 0.030 * (1 - t) + 0.01, lambda t, u, an: mix(IVORY_D, GOLD_L, t), seg=6, glow=0.3)
    m.ball((0, 0, 0), (0.20, 0.20, 0.17), lambda d: ramp([(0, GOLD_D), (0.6, GOLD), (1, GOLD_L)], d.z * 0.5 + 0.5), glow=0.85)
    gold_ring(m, (0, 0, 0.05), (0.35, 0.2, 1), 0.27, 0.018)
    return m


# ------------------------------------------------------------------ C3 Graine ancienne : cône de bractées de bois + collerette de pelage
def deer_seed():
    m = Mesh()
    m.ball((0, 0.05, 0), (0.34, 0.62, 0.30), lambda d: mix(BARK_D, BARK, d.z * 0.5 + 0.5))
    col = lambda t, s: mix(ramp([(0, BARK_D), (0.4, BARK), (0.72, BARK_L), (0.9, GOLD), (1, IVORY_L)], t), IVORY, max(0, abs(s) - 0.7) * 2)
    for r, (y, n, rad, ln, wd) in enumerate(((0.55, 6, 0.17, 0.40, 0.27), (0.34, 8, 0.27, 0.46, 0.28), (0.10, 9, 0.33, 0.50, 0.28), (-0.16, 9, 0.31, 0.50, 0.28), (-0.38, 7, 0.22, 0.44, 0.27))):
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * (r % 2)) / n
            out = Vector((math.cos(a), 0, math.sin(a)))
            m.scale(Vector((0, y, 0)) + out * rad, (out.x * 0.15, -1, out.z * 0.15), out, ln, wd, col, curl=0.30, keel=0.06)
    for i in range(10):
        a = 2 * math.pi * i / 10
        out = Vector((math.cos(a), 0, math.sin(a)))
        m.scale(Vector((0, -0.52, 0)) + out * 0.16, (out.x * 0.85, -1, out.z * 0.55), out, 0.62, 0.22,
                lambda t, s: ramp([(0, IVORY_D), (0.4, IVORY_L), (1, FUR_B)], t), curl=0.05)
    for sx in (-1, 1):
        horn = bez((sx * 0.18, 0.42, 0.20), (sx * 0.58, 0.52, 0.30), (sx * 0.76, 0.18, 0.30), (sx * 0.68, -0.30, 0.34), 14)
        m.tube(horn, lambda t: 0.075 * (1 - t) + 0.008, antler_col, seg=9)
        for i, dx in ((4, 0.26), (8, 0.24)):
            p = horn[i]
            m.tube([p, p + Vector((sx * dx * 0.6, 0.10, 0.03)), p + Vector((sx * dx, 0.28, 0.04))], [0.04, 0.026, 0.005], lambda t, u, a: antler_col(0.45 + t * 0.55, u, a), seg=7)
    m.ball((0, 0.72, 0), (0.10, 0.20, 0.10), lambda d: mix(GOLD, GOLD_L, d.y), glow=0.9)
    gold_ring(m, (0, -0.50, 0), (0, 1, 0), 0.24, 0.04)
    flower(m, (0, 0.02, 0.46), 0.19)
    return m


# ------------------------------------------------------------------ C4 Esprit : volutes de pelage blanc enroulées + deux bois
def deer_spirit():
    m = Mesh()
    m.ball((0, 0.28, 0), (0.30, 0.36, 0.26), lambda d: ramp([(0, FUR_B), (0.55, IVORY_L), (1, IVORY_L)], d.z * 0.5 + 0.5), glow=0.35)
    fur = lambda t, s: ramp([(0, IVORY_L), (0.55, IVORY), (1, FUR_B)], t)
    for r, (y, n, rad, ln, wd) in enumerate(((0.50, 7, 0.16, 0.48, 0.22), (0.30, 9, 0.25, 0.66, 0.24), (0.08, 9, 0.24, 0.80, 0.22))):
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * (r % 2)) / n
            out = Vector((math.cos(a), 0, math.sin(a)))
            m.scale(Vector((0, y, 0)) + out * rad, (out.x * 0.28, -1, out.z * 0.18), out, ln, wd, fur, curl=0.05 + 0.07 * (i % 2))
    for k in range(3):
        sx = (-1, 0, 1)[k]
        m.tube(bez((sx * 0.18, -0.35, 0), (sx * 0.5 + 0.12, -0.75, 0.04), (sx * 0.2 - 0.25, -0.95, 0), (sx * 0.34 + 0.05, -1.35 + abs(sx) * 0.15, 0), 18),
               lambda t: 0.085 * (1 - t) ** 1.2 + 0.004, lambda t, u, a: ramp([(0, IVORY_L), (0.5, GOLD_L), (1, GOLD)], t), seg=8, glow=0.55)
    for sx in (-1, 1):
        horn = bez((sx * 0.14, 0.46, 0.20), (sx * 0.52, 0.64, 0.30), (sx * 0.86, 0.30, 0.28), (sx * 0.80, -0.28, 0.30), 16)
        m.tube(horn, lambda t: 0.085 * (1 - t) + 0.008, lambda t, u, a: antler_col(t * 0.9, u, a), seg=10)
        for i, dx in ((4, 0.18), (8, 0.26), (11, 0.22)):
            p = horn[i]
            m.tube([p, p + Vector((sx * dx * 0.7, 0.12, 0.03)), p + Vector((sx * dx, 0.34, 0.03))], [0.042, 0.028, 0.005], lambda t, u, a: antler_col(0.35 + t * 0.65, u, a), seg=7)
        m.ball((sx * 0.12, 0.52, 0.19), (0.045, 0.085, 0.04), BARK_D, seg=10, rings=8, rot=Matrix.Rotation(sx * 0.4, 3, 'Z'))
    m.ball((0, 0.66, 0.03), (0.075, 0.07, 0.065), BARK, seg=10, rings=8)
    gold_ring(m, (0, 0.30, 0.20), (0, 0.15, 1), 0.10, 0.022)
    m.ball((0, 0.30, 0.25), (0.055, 0.07, 0.04), GOLD_L, glow=1.0)
    return m


VARIANTS = [("SM_Dragon_Breath", dragon_breath), ("SM_Dragon_Wing", dragon_wing), ("SM_Dragon_Fangs", dragon_fangs), ("SM_Dragon_Head", dragon_head),
            ("SM_Deer_Antler", deer_antler), ("SM_Deer_Crown", deer_crown), ("SM_Deer_Seed", deer_seed), ("SM_Deer_Spirit", deer_spirit)]

for ob in list(bpy.data.objects):
    if ob.name == "Cube":
        bpy.data.objects.remove(ob)

for i, (name, fn) in enumerate(VARIANTS):
    random.seed(7 + i)
    ob = fn().build(name, (i % 4) * 3.2)
    ob.location.y = 0 if i < 4 else -3.4
    mat = bpy.data.materials.get("M_VCol")
    if mat is None:
        mat = bpy.data.materials.new("M_VCol")
        mat.use_nodes = True
        nt = mat.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        att = nt.nodes.new("ShaderNodeAttribute")
        att.attribute_name = "Col"
        nt.links.new(att.outputs["Color"], bsdf.inputs["Base Color"])
        nt.links.new(att.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 0.35
        bsdf.inputs["Roughness"].default_value = 0.75
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    print(name, len(ob.data.polygons), tuple(round(v, 2) for v in ob.dimensions))


def export_all():
    for name, _ in VARIANTS:
        ob = bpy.data.objects[name]
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        loc = ob.location.copy()
        ob.location = (0, 0, 0)
        bpy.ops.export_scene.fbx(filepath=OUT + "\\" + name + ".fbx", use_selection=True, object_types={'MESH'}, colors_type='LINEAR',
                                 mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False,
                                 apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
        ob.location = loc
