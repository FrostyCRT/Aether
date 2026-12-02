import bpy, bmesh, math, random
import numpy as np
from mathutils import Vector, Matrix

# COFFRE DE BOSS (2026-11-28) : planches de bois, ferrures en laiton rivetées, serrure, couvercle bombé qui s'ouvre sur un
# tas de pièces. Texture peinte (atlas), deux objets : SM_ChestBase et SM_ChestLid (pivot sur la charnière arrière).
# Blender : -Y = façade, +Z = haut.

ROOT = r"C:\Users\jules\My project\Aether\Assets\Game\3D Models\Chest"
rnd = random.Random(4)
ATLAS = 1024
TILES = {'wood': (0, 512, 1024, 512), 'brass': (0, 256, 512, 256), 'dark': (512, 256, 256, 256), 'gold': (768, 256, 256, 256),
         'iron': (0, 0, 256, 256), 'plank2': (256, 0, 768, 256)}
W, D, H = 1.30, 0.86, 0.56      # coffre : largeur, profondeur, hauteur de la caisse
HINGE = Vector((0, D / 2, H))


class Part:
    def __init__(self):
        self.verts, self.faces, self.uvs = [], [], []

    def add(self, bm, tile, offset=Vector()):
        """UV : projection par face selon l'axe dominant, normalisée sur la boîte de la pièce (bords peints sur les bords)."""
        bm.normal_update()
        co = [v.co.copy() for v in bm.verts]
        lo = Vector([min(c[i] for c in co) for i in range(3)]); hi = Vector([max(c[i] for c in co) for i in range(3)])
        size = Vector([max(1e-4, hi[i] - lo[i]) for i in range(3)])
        tx, ty, tw, th = TILES[tile]
        order = sorted(range(3), key=lambda i: -size[i])          # grain dans le sens de la longueur
        for f in bm.faces:
            n = f.normal
            drop = max(range(3), key=lambda i: abs(n[i]))
            axes = [i for i in order if i != drop]
            base = len(self.verts)
            for lp in f.loops:
                p = lp.vert.co
                u = (p[axes[0]] - lo[axes[0]]) / size[axes[0]]
                v = (p[axes[1]] - lo[axes[1]]) / size[axes[1]]
                self.verts.append(p + offset)
                self.uvs.append(((tx + (0.01 + 0.98 * u) * tw) / ATLAS, (ty + (0.01 + 0.98 * v) * th) / ATLAS))
            self.faces.append(list(range(base, len(self.verts))))
        bm.free()

    def box(self, centre, size, tile, bevel=0.018, rot=None, offset=Vector()):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=list(bm.edges), offset=min(bevel, min(size) * 0.4), segments=2, affect='EDGES', profile=0.7)
        if rot:
            bmesh.ops.rotate(bm, matrix=rot, verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector(centre), verts=bm.verts)
        self.add(bm, tile, offset)

    def cylinder(self, centre, radius, depth, tile, axis='Z', seg=10, bevel=0.0, offset=Vector()):
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=radius, radius2=radius, depth=depth)
        if bevel > 0:
            bmesh.ops.bevel(bm, geom=[e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 1.0], offset=bevel, segments=1, affect='EDGES')
        if axis == 'Y':
            bmesh.ops.rotate(bm, matrix=Matrix.Rotation(math.pi / 2, 3, 'X'), verts=bm.verts)
        elif axis == 'X':
            bmesh.ops.rotate(bm, matrix=Matrix.Rotation(math.pi / 2, 3, 'Y'), verts=bm.verts)
        bmesh.ops.translate(bm, vec=Vector(centre), verts=bm.verts)
        self.add(bm, tile, offset)

    def build(self, name, smooth=False):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v) for v in self.verts], [], self.faces)
        layer = me.uv_layers.new(name='UVMap')
        for poly in me.polygons:
            for li in poly.loop_indices:
                layer.data[li].uv = self.uvs[me.loops[li].vertex_index]
            poly.use_smooth = False
        old = bpy.data.objects.get(name)
        if old:
            bpy.data.objects.remove(old)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


base, lid = Part(), Part()
V = lambda x, y, z: Vector((x, y, z))

# ---- caisse : planches horizontales sur les quatre côtés, fond, intérieur sombre
for k in range(3):
    z = 0.10 + k * (H - 0.10) / 3 + (H - 0.10) / 6
    h = (H - 0.10) / 3 - 0.012
    for y in (-D / 2 + 0.035, D / 2 - 0.035):
        base.box(V(0, y, z), (W - 0.05, 0.07, h), 'wood' if (k + (y > 0)) % 2 == 0 else 'plank2')
    for x in (-W / 2 + 0.035, W / 2 - 0.035):
        base.box(V(x, 0, z), (0.07, D - 0.12, h), 'plank2' if k % 2 == 0 else 'wood')
base.box(V(0, 0, 0.12), (W - 0.12, D - 0.12, 0.06), 'dark', bevel=0)
# socle et pieds
base.box(V(0, 0, 0.085), (W + 0.02, D + 0.02, 0.07), 'iron', bevel=0.015)
for sx in (-1, 1):
    for sy in (-1, 1):
        base.box(V(sx * (W / 2 - 0.07), sy * (D / 2 - 0.07), 0.035), (0.19, 0.19, 0.085), 'brass', bevel=0.035)
# rebord supérieur en laiton
for y in (-D / 2 + 0.03, D / 2 - 0.03):
    base.box(V(0, y, H - 0.02), (W + 0.015, 0.085, 0.062), 'brass')
for x in (-W / 2 + 0.03, W / 2 - 0.03):
    base.box(V(x, 0, H - 0.02), (0.085, D - 0.13, 0.062), 'brass')
# cornières et ferrures verticales, avec rivets
for x in (-W / 2 + 0.035, W / 2 - 0.035):
    for y in (-D / 2 + 0.035, D / 2 - 0.035):
        base.box(V(x, y, 0.31), (0.10, 0.10, 0.47), 'brass', bevel=0.022)
for x in (-0.37, 0.37):
    for y, s in ((-D / 2 - 0.004, -1), (D / 2 + 0.004, 1)):
        base.box(V(x, y, 0.32), (0.115, 0.03, 0.47), 'brass', bevel=0.008)
        for z in (0.17, 0.32, 0.47):
            base.cylinder(V(x, y + s * 0.018, z), 0.022, 0.02, 'iron', axis='Y', seg=8, bevel=0.006)
# poignées latérales
for s in (-1, 1):
    x = s * (W / 2 + 0.012)
    base.box(V(x, 0, 0.38), (0.035, 0.30, 0.085), 'brass', bevel=0.012)
    for y in (-0.10, 0.10):
        base.box(V(x + s * 0.028, y, 0.325), (0.035, 0.035, 0.09), 'iron', bevel=0.01)
    base.box(V(x + s * 0.028, 0, 0.275), (0.036, 0.235, 0.038), 'iron', bevel=0.012)
# serrure
base.box(V(0, -D / 2 - 0.022, 0.40), (0.24, 0.05, 0.24), 'brass', bevel=0.035)
base.cylinder(V(0, -D / 2 - 0.052, 0.425), 0.040, 0.018, 'dark', axis='Y', seg=12)
base.box(V(0, -D / 2 - 0.052, 0.37), (0.028, 0.018, 0.075), 'dark', bevel=0)
# tas de pièces et quelques gemmes
for i in range(150):
    x = rnd.uniform(-0.52, 0.52); y = rnd.uniform(-0.30, 0.30)
    heap = max(0.0, 1 - (x / 0.62) ** 2) * max(0.0, 1 - (y / 0.40) ** 2)
    z = 0.17 + heap * 0.31 * rnd.uniform(0.7, 1.05)
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.075, radius2=0.075, depth=0.022)
    bmesh.ops.rotate(bm, matrix=Matrix.Rotation(rnd.uniform(-0.7, 0.7), 3, 'X') @ Matrix.Rotation(rnd.uniform(-0.7, 0.7), 3, 'Y'), verts=bm.verts)
    bmesh.ops.translate(bm, vec=V(x, y, z), verts=bm.verts)
    base.add(bm, 'gold')

# ---- couvercle bombé : planches en arc, flasques, ferrures, moraillon
R_y, R_z = D / 2, 0.36
N = 7
off = -HINGE


def arc(t):   # t 0 (avant) -> 1 (arrière)
    a = math.pi * (1 - t)
    return Vector((0, math.cos(a) * (R_y - 0.02), H + math.sin(a) * R_z))


def plank(t0, t1, x0, x1, thick, tile, lift=0.0, steps=3):
    bm = bmesh.new()
    rows = []
    for k in range(steps + 1):
        t = t0 + (t1 - t0) * k / steps
        p = arc(t)
        n = Vector((0, p.y / (R_y ** 2), (p.z - H) / (R_z ** 2))).normalized()
        outer = p + n * lift; inner = outer - n * thick
        rows.append([bm.verts.new((x0, outer.y, outer.z)), bm.verts.new((x1, outer.y, outer.z)),
                     bm.verts.new((x1, inner.y, inner.z)), bm.verts.new((x0, inner.y, inner.z))])
    for a, b in zip(rows, rows[1:]):
        for i in range(4):
            j = (i + 1) % 4
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(rows[0][::-1]); bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=[e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > 0.9], offset=0.012, segments=1, affect='EDGES')
    lid.add(bm, tile, off)


for k in range(N):
    plank(k / N + 0.006, (k + 1) / N - 0.006, -W / 2 + 0.05, W / 2 - 0.05, 0.065, 'wood' if k % 2 == 0 else 'plank2', steps=2)
# flasques : demi-disques en bois à chaque bout, cerclés de laiton
for s in (-1, 1):
    x = s * (W / 2 - 0.055)
    bm = bmesh.new()
    pts = [arc(i / 14) for i in range(15)]
    outer = [bm.verts.new((x - 0.035, p.y, p.z)) for p in pts]; other = [bm.verts.new((x + 0.035, p.y, p.z)) for p in pts]
    bm.faces.new(outer); bm.faces.new(other[::-1])
    for i in range(15):
        j = (i + 1) % 15
        bm.faces.new((outer[i], other[i], other[j], outer[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    lid.add(bm, 'plank2', off)
    plank(0.0, 1.0, s * (W / 2) - 0.052, s * (W / 2) + 0.008, 0.06, 'brass', lift=0.022, steps=12)
# ferrures sur le dessus, alignées avec celles de la caisse
for x in (-0.37, 0.37):
    plank(0.0, 1.0, x - 0.058, x + 0.058, 0.035, 'brass', lift=0.026, steps=12)
    for t in (0.12, 0.32, 0.5, 0.68, 0.88):
        p = arc(t)
        n = Vector((0, p.y / (R_y ** 2), (p.z - H) / (R_z ** 2))).normalized()
        q = p + n * 0.032 + Vector((x, 0, 0))
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=0.026)
        bmesh.ops.translate(bm, vec=q, verts=bm.verts)
        lid.add(bm, 'iron', off)
# rebord bas du couvercle
for y in (-D / 2 + 0.03, D / 2 - 0.03):
    lid.box(V(0, y, H + 0.028), (W + 0.015, 0.085, 0.056), 'brass', offset=off)
# moraillon qui recouvre la serrure, et blason
lid.box(V(0, -D / 2 - 0.028, H - 0.03), (0.13, 0.035, 0.19), 'brass', bevel=0.022, offset=off)
lid.cylinder(V(0, -D / 2 - 0.05, H + 0.01), 0.034, 0.02, 'iron', axis='Y', seg=10, bevel=0.008, offset=off)


# ---------------------------------------------------------------- texture peinte
def noise(h, w, sx, sy, seed):
    r = np.random.default_rng(seed)
    g = r.random((int(h / sy) + 3, int(w / sx) + 3))
    y = np.arange(h) / sy; x = np.arange(w) / sx
    y0 = y.astype(int); x0 = x.astype(int)
    fy = (y - y0)[:, None]; fx = (x - x0)[None, :]
    fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
    return (g[y0][:, x0] * (1 - fx) * (1 - fy) + g[y0][:, x0 + 1] * fx * (1 - fy) + g[y0 + 1][:, x0] * (1 - fx) * fy + g[y0 + 1][:, x0 + 1] * fx * fy)


def col(h):
    return np.array([int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def mix(img, c, m):
    m = np.clip(m, 0, 1)[..., None]
    return img * (1 - m) + col(c) * m


atlas = np.zeros((ATLAS, ATLAS, 3))


def edges(h, w, px):
    yy, xx = np.mgrid[0:h, 0:w]
    return np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy)) / px


def put(name, img):
    x, y, w, h = TILES[name]
    atlas[y:y + h, x:x + w] = np.clip(img, 0, 1)


for name, dark, mid, light, seed in (('wood', '3a1f12', '7a4a28', 'a86e3c', 1), ('plank2', '33190f', '6a3d22', '935e33', 8)):
    x, y, w, h = TILES[name]
    img = np.ones((h, w, 3)) * col(mid)
    img = mix(img, light, (noise(h, w, 240, 60, seed) - 0.45) * 1.8)
    warp = noise(h, w, 130, 70, seed + 1) * 9
    grain = np.clip(1 - np.abs(np.sin(np.arange(h)[:, None] / h * 34 + warp)) * 2.6, 0, 1)
    img = mix(img, dark, grain * 0.55)
    img = mix(img, dark, np.clip((noise(h, w, 20, 12, seed + 2) - 0.72) * 3.5, 0, 1) * 0.5)
    e = edges(h, w, 26)
    img = mix(img, 'd09a5c', np.clip(1 - np.abs(e - 1.1) * 1.8, 0, 1) * 0.45)    # arête éclairée peinte
    img = mix(img, dark, np.clip(1 - e * 1.6, 0, 1) * 0.8)
    put(name, img)

x, y, w, h = TILES['brass']
img = np.ones((h, w, 3)) * col('b3843a')
img = mix(img, 'e6c06a', (noise(h, w, 90, 40, 21) - 0.42) * 2.2)
img = mix(img, '6e4a1c', (noise(h, w, 34, 34, 22) - 0.55) * 2.0)
e = edges(h, w, 16)
img = mix(img, 'f6dc96', np.clip(1 - np.abs(e - 1.1) * 1.6, 0, 1) * 0.7)
img = mix(img, '5a3a14', np.clip(1 - e * 1.5, 0, 1) * 0.75)
put('brass', img)
x, y, w, h = TILES['iron']
img = np.ones((h, w, 3)) * col('4a3a30')
img = mix(img, '7d6a58', (noise(h, w, 50, 50, 31) - 0.45) * 1.8)
img = mix(img, '2a1e18', np.clip(1 - edges(h, w, 20) * 1.4, 0, 1) * 0.6)
put('iron', img)
x, y, w, h = TILES['dark']
put('dark', mix(np.ones((h, w, 3)) * col('1c0f0a'), '3a2214', noise(h, w, 40, 40, 41) - 0.4))
x, y, w, h = TILES['gold']
yy, xx = np.mgrid[0:h, 0:w]
d = np.hypot(xx / w - 0.5, yy / h - 0.5) * 2
img = np.ones((h, w, 3)) * col('e2ac2e')
img = mix(img, 'ffe27a', np.clip(1 - np.hypot(xx / w - 0.35, yy / h - 0.65) * 2.2, 0, 1))
img = mix(img, '9a6a12', np.clip(1 - np.abs(d - 0.66) * 11, 0, 1) * 0.8)
img = mix(img, 'a8741a', np.clip((d - 0.86) * 8, 0, 1))
put('gold', img)

img = bpy.data.images.get('Chest_Albedo') or bpy.data.images.new('Chest_Albedo', ATLAS, ATLAS, alpha=True)
rgba = np.ones((ATLAS, ATLAS, 4), dtype=np.float32); rgba[..., :3] = atlas
img.pixels.foreach_set(rgba.ravel())
import os
os.makedirs(ROOT, exist_ok=True)
img.filepath_raw = ROOT + r"\Chest_Albedo.png"; img.file_format = 'PNG'; img.save()

mat = bpy.data.materials.new('M_Chest'); mat.use_nodes = True
nt = mat.node_tree
bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.6

obase, olid = base.build('SM_ChestBase'), lid.build('SM_ChestLid')
for o in (obase, olid):
    o.data.materials.clear(); o.data.materials.append(mat)
olid.location = HINGE


def export():
    for o in (obase, olid):
        bpy.ops.object.select_all(action='DESELECT')
        o.select_set(True); bpy.context.view_layer.objects.active = o
        loc = o.location.copy(); o.location = (0, 0, 0)
        bpy.ops.export_scene.fbx(filepath=ROOT + "\\" + o.name + ".fbx", use_selection=True, object_types={'MESH'},
                                 mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                                 apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
        o.location = loc


export()
print('base', len(obase.data.polygons), 'lid', len(olid.data.polygons), 'hinge', tuple(HINGE))
