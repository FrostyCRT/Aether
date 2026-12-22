# Objets de soin à ramasser (2026-12-21) : potion (fiole ronde) et viande rôtie. Formes de révolution (profil lissé), texture
# peinte par calcul : la couleur de chaque texel dépend de sa position 3D, donc ni couture ni étirement.
# Vus de face par la caméra (le code les oriente) : avant = -Y. Hauteur ~1 m (échelle donnée par le code du jeu).
import bpy, math, os
import numpy as np

ROOT = r"C:\Users\jules\My project\Aether Storm Survivor\Assets\Game\3D Models\HealPickups"
TEX = 1024

def col(h): return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])
def sm(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(c, h, k):
    h = col(h) if isinstance(h, str) else h
    return c + (h - c) * np.clip(k, 0, 1)[..., None]
_r = np.random.RandomState(4)
_W = [(_r.normal(size=3), _r.uniform(0, 6.28)) for _ in range(24)]
def noise(P, f):
    s = 0
    for d, p in _W: s = s + np.sin((P @ d) * f + p)
    return np.clip(0.5 + s / 14, 0, 1)

def spline(pts, n):
    pts = np.array(pts, float)
    P = np.vstack([2 * pts[0] - pts[1], pts, 2 * pts[-1] - pts[-2]])
    out = []
    m = len(pts) - 1
    for t in np.linspace(0, m, n):
        i = min(int(t), m - 1); u = t - i
        a, b, c, d = P[i], P[i + 1], P[i + 2], P[i + 3]
        out.append(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
    out = np.array(out); out[:, 0] = np.maximum(out[:, 0], 0); return out

class Part:
    # profil (rayon, z) ; frame : fonction position locale -> objet ; paint : (P local, u, v) -> rgb
    def __init__(s, prof, tile, paint, seg=40, rows=26, frame=None, bump=None):
        s.p = spline(prof, 200); s.tile, s.paint, s.seg, s.rows = tile, paint, seg, rows
        s.frame = frame or (lambda P: P); s.bump = bump
        L = np.r_[0, np.cumsum(np.hypot(*np.diff(s.p, axis=0).T))]; s.L = L / L[-1]
    def pos(s, u, v):
        r = np.interp(v, s.L, s.p[:, 0]); z = np.interp(v, s.L, s.p[:, 1]); a = u * 2 * math.pi
        P = np.stack([np.cos(a) * r, np.sin(a) * r, z], -1)
        return s.bump(P) if s.bump else P

def build(name, parts):
    verts, faces, uvs = [], [], []
    atlas = np.zeros((TEX, TEX, 3)) + 0.3
    for pt in parts:
        base = len(verts); S, R = pt.seg, pt.rows
        x, y, w, h = pt.tile
        u, v = np.meshgrid(np.arange(S + 1) / S, np.arange(R + 1) / R)
        P = pt.frame(pt.pos(u, v))
        verts += [tuple(q) for q in P.reshape(-1, 3)]
        uv = np.stack([(x + 3 + u * (w - 6)) / TEX, (y + 3 + v * (h - 6)) / TEX], -1).reshape(-1, 2)
        for j in range(R):
            for i in range(S):
                q = [base + j * (S + 1) + i, base + j * (S + 1) + i + 1, base + (j + 1) * (S + 1) + i + 1, base + (j + 1) * (S + 1) + i]
                faces.append(q); uvs += [tuple(uv[k - base]) for k in q]
        tu, tv = np.meshgrid(np.clip((np.arange(w) + .5 - 3) / (w - 6), 0, 1), np.clip((np.arange(h) + .5 - 3) / (h - 6), 0, 1))
        L = pt.pos(tu, tv)
        atlas[y:y + h, x:x + w] = np.clip(pt.paint(L, pt.frame(L)), 0, 1)
    me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces)
    lay = me.uv_layers.new(name='UVMap'); lay.data.foreach_set('uv', np.array(uvs, dtype=np.float32).ravel())
    import bmesh
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    img = bpy.data.images.get(name + '_Albedo')
    if img: bpy.data.images.remove(img)
    img = bpy.data.images.new(name + '_Albedo', TEX, TEX)
    rgba = np.ones((TEX, TEX, 4), np.float32); rgba[..., :3] = atlas
    img.pixels.foreach_set(rgba.ravel()); img.filepath_raw = os.path.join(ROOT, name + '_Albedo.png'); img.file_format = 'PNG'; img.save()
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    t = m.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
    m.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Roughness'].default_value = 0.35
    me.materials.append(m)
    ob = bpy.data.objects.new(name, me); return ob

# ---------------------------------------------------------------- POTION
def torus_prof(R, r, z, k=1.0): return [(R + r * math.cos(a), z + r * k * math.sin(a)) for a in np.linspace(-math.pi, math.pi, 13)]
ZB = -0.12   # centre de la panse
_b = np.random.RandomState(9); BUB = [(_b.uniform(-.25, .25), _b.uniform(-.40, -.10), _b.uniform(.012, .032)) for _ in range(12)]
def glass(P, W):
    x, y, z = P[..., 0], P[..., 1], P[..., 2]
    rr = np.hypot(x, z - ZB)
    lvl = 0.03 + 0.022 * np.sin(x * 9 + 0.6)
    c = np.ones(P.shape) * col('1fb45c')
    c = mix(c, '0a5a38', sm(-0.18, -0.50, z)); c = mix(c, '9dffa8', sm(0.30, 0.0, np.hypot(x - .04, z + .19)) * .95)
    c = mix(c, '18a052', (noise(P, 9) - .5) * 1.2); c = mix(c, '06402b', sm(.27, .40, rr) * .75)
    for bx, bz, br in BUB:
        d = np.hypot(x - bx, z - bz); c = mix(c, 'e4ffe0', sm(br * .75, br * .4, d) * .85)
    g = np.ones(P.shape) * col('a9dccf'); g = mix(g, '3f7f7c', sm(.24, .40, rr) * .8)
    g = mix(g, 'e8fff6', sm(.05, .28, z) * .5); g = mix(g, '3f7f7c', sm(.045, .10, np.abs(x)) * sm(.26, .30, z) * .6)
    c = np.where((z > lvl)[..., None], g, c)
    c = mix(c, 'e9ffd9', sm(.028, .010, np.abs(z - lvl)))
    # reflets peints : croissant en haut à gauche, touche en bas à droite
    a = np.arctan2(z - ZB, x)
    c = mix(c, 'ffffff', sm(.035, .018, np.abs(rr - .285)) * sm(.52, .34, np.abs(a - 2.35)) * .92)
    c = mix(c, 'ffffff', sm(.030, .016, np.hypot(x + .285, (z - ZB) + .02)) * .85)
    c = mix(c, 'b8ffc4', sm(.022, .010, np.abs(rr - .315)) * sm(.5, .25, np.abs(a + .75)) * .6)
    return c
def gold(P, W):
    z = P[..., 2]; r = np.hypot(P[..., 0], P[..., 1]); n = noise(P, 22)
    c = np.ones(P.shape) * col('d99a2b'); m = z.mean(); h = np.ptp(z) / 2
    t = (z - m) / h
    c = mix(c, 'ffe28a', sm(.0, .8, t)); c = mix(c, '7a4a12', sm(-.1, -.95, t)); return mix(c, 'fff6cf', sm(.78, .95, n) * .5)
def cork(P, W):
    z = P[..., 2]; n = noise(P, 30); n2 = noise(P, 60)
    c = np.ones(P.shape) * col('b27a45'); c = mix(c, '7a4c26', (n - .5) * 2.4); c = mix(c, 'e0b178', (n2 - .62) * 2.6)
    c = mix(c, '5a3418', sm(.50, .42, z)); return mix(c, 'e8bf88', sm(.545, .60, z) * .5)
def leather(P, W):
    a = np.arctan2(P[..., 1], P[..., 0]); z = P[..., 2]
    c = np.ones(P.shape) * col('7b4726'); c = mix(c, '4a2612', .5 + .5 * np.sin(a * 26 + z * 90)); return mix(c, 'b9793f', sm(.262, .285, z) * .7)

potion = [
    Part([(0, -.50), (.13, -.497), (.20, -.475), (.295, -.39), (.37, -.26), (.39, -.12), (.365, .02), (.29, .14), (.19, .215), (.125, .27), (.115, .34), (.118, .40)],
         (0, 0, 1024, 640), glass, 48, 34),
    Part(torus_prof(.125, .030, .262), (0, 640, 1024, 90), leather, 36, 10),
    Part(torus_prof(.125, .040, .405, .85), (0, 730, 1024, 100), gold, 36, 10),
    Part([(.085, .38), (.092, .44), (.108, .50), (.118, .555), (.108, .588), (.06, .600), (0, .602)], (0, 830, 1024, 194), cork, 28, 12),
]

# ---------------------------------------------------------------- VIANDE (axe z local, inclinée ensuite)
A = math.radians(-42)
def lean(P):
    x, y, z = P[..., 0], P[..., 1], P[..., 2] + .06
    return np.stack([x * math.cos(A) - z * math.sin(A) * -1 * -1, y, x * math.sin(A) + z * math.cos(A)], -1)
def meat_bump(P):
    k = 1 + .05 * (noise(P, 5.0) - .5) * 2 + .02 * np.sin(np.arctan2(P[..., 1], P[..., 0]) * 3 + 1)
    Q = P.copy(); Q[..., 0] *= k; Q[..., 1] *= k * .9; Q[..., 0] += .03 * np.sin(P[..., 2] * 4); return Q
def roast(P, W):
    x, z = P[..., 0], P[..., 2]; n = noise(P, 8); n2 = noise(P, 26); wz = W[..., 2]
    c = np.ones(P.shape) * col('b8601f')
    c = mix(c, 'e79a3c', sm(-.05, .30, wz + .3 * (n - .5)) * .85); c = mix(c, '6e2c10', sm(.02, -.36, wz) * .85)
    c = mix(c, '8c3f14', (n - .55) * 2.2); c = mix(c, 'f0ae55', (n2 - .74) * 1.3)
    for k in range(4):                                   # marques de gril, diagonales et fondues
        d = np.abs(z * .92 + x * .38 - (-.36 + k * .155)); c = mix(c, '54200c', sm(.026, .008, d) * .62 * sm(.25, .55, n + .15))
    c = mix(c, '4a1c0c', sm(.27, .335, z) * .8); c = mix(c, 'f0b765', sm(.02, .008, np.abs(z - .268)) * .7)
    rr = np.hypot((x + .13) * 1.7, (z + .16) * .75); c = mix(c, 'ffe6b0', sm(.10, .05, rr) * .7)      # reflet gras
    return c
def bone(P, W):
    z = P[..., 2]; n = noise(P, 14)
    c = np.ones(P.shape) * col('f1e4c6'); c = mix(c, 'c7a97c', (n - .52) * 2.2); c = mix(c, '8a5a34', sm(.40, .31, z) * .85)
    c = mix(c, 'fffaf0', sm(.0, .06, -P[..., 0]) * .5); return mix(c, 'b08f62', sm(.02, .10, P[..., 0]) * .4)
def knob(dx):
    f = lambda P: lean(P + np.array([dx, 0, .60])); return f
def knobc(P, W):
    c = np.ones(P.shape) * col('f4e9cf'); c = mix(c, 'b99a6c', sm(.0, -.085, P[..., 2]) * .8); return mix(c, 'fffdf6', sm(.02, .07, P[..., 2] - P[..., 0] * .5) * .8)
ball = [(math.sin(a) * .088, -math.cos(a) * .088) for a in np.linspace(0, math.pi, 9)]
meat = [
    Part([(0, -.47), (.12, -.462), (.23, -.41), (.305, -.29), (.32, -.14), (.285, .02), (.215, .15), (.145, .24), (.118, .285), (.112, .315), (.07, .335), (0, .338)],
         (0, 0, 1024, 640), roast, 48, 34, lean, meat_bump),
    Part([(.05, .28), (.056, .36), (.050, .45), (.056, .53), (.066, .60)], (0, 640, 1024, 190), bone, 24, 10, lean),
    Part(ball, (0, 830, 512, 194), knobc, 24, 14, knob(-.046)),
    Part(ball, (512, 830, 512, 194), knobc, 24, 14, knob(.046)),
]

scn = bpy.data.scenes.get('HealPickups')
if scn is None: scn = bpy.data.scenes.new('HealPickups')
for o in list(scn.collection.objects): bpy.data.objects.remove(o, do_unlink=True)
objs = [build('SM_HealPotion', potion), build('SM_HealMeat', meat)]
for k, o in enumerate(objs): scn.collection.objects.link(o); o.location = (k * 1.3, 0, 0)
bpy.context.window.scene = scn
for o in objs:
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    loc = o.location.copy(); o.location = (0, 0, 0)
    bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT, o.name + '.fbx'), use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE',
                             add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
    o.location = loc
    print(o.name, sum(len(p.vertices) - 2 for p in o.data.polygons), 'tris', [round(d, 2) for d in o.dimensions])
if scn.world is None:
    w = bpy.data.worlds.new('HealWorld'); w.use_nodes = True; scn.world = w
    bg = next((n for n in w.node_tree.nodes if n.type == 'BACKGROUND'), None)
    if bg: bg.inputs[0].default_value = (.42, .47, .30, 1); bg.inputs[1].default_value = .8
L = bpy.data.lights.new('Sun', 'SUN'); L.energy = 3; lo = bpy.data.objects.new('Sun', L); lo.rotation_euler = (.75, -.5, 0); scn.collection.objects.link(lo)
