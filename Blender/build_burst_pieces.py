# Pièces 3D des explosions : pointes et éclats de cristal (Fragmentation d'Aether, Frappe fantôme), langues et mottes de boue
# (surcharge de la Tourbière Magnétique). Couleur de sommet R = hauteur (0 base, 1 pointe), lue par Aether/BurstPiece.
# Sortie : Assets/Resources/Burst/BurstPieces.fbx
import bpy, bmesh, math, random, os
from mathutils import Vector, noise

ROOT = r"C:\Users\jules\My project\Aether"
random.seed(11)
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes):
    bpy.data.meshes.remove(m)
bpy.ops.wm.save_as_mainfile(filepath=ROOT + r"\Blender\BurstPieces.blend")


def finish(name, verts, faces, heights, smooth, x):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    for poly in me.polygons:
        poly.use_smooth = smooth
        for li in poly.loop_indices:
            h = max(0.0, min(1.0, heights[me.loops[li].vertex_index]))
            col.data[li].color_srgb = (h, h, h, 1)
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def rings(profile, sides, jitter, bend=0.0):
    """profil [(hauteur, rayon)] -> sommets/faces fermés"""
    verts, faces = [], []
    turn = [random.uniform(1 - jitter, 1 + jitter) for _ in range(sides)]
    for h, r in profile:
        off = bend * h * h
        for s in range(sides):
            a = math.tau * s / sides + random.uniform(-0.12, 0.12) * jitter * 3
            rr = r * turn[s]
            verts.append((math.cos(a) * rr, math.sin(a) * rr + off, h))
    for i in range(len(profile) - 1):
        for s in range(sides):
            a, b = i * sides + s, i * sides + (s + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    faces.append(tuple(range(sides))[::-1])
    faces.append(tuple(range((len(profile) - 1) * sides, len(profile) * sides)))
    return verts, faces


# pointes de cristal : pied étroit, épaule, pointe décalée
for i, (sides, shoulder) in enumerate([(5, 0.62), (6, 0.52), (4, 0.70)]):
    v, f = rings([(0.0, 0.13), (shoulder * 0.45, 0.19), (shoulder, 0.17), (1.0, 0.004)], sides, 0.22, 0.04)
    finish("Spike%d" % i, v, f, [p[2] for p in v], False, i)
# éclats : double pointe, centrée
for i, sides in enumerate([4, 5]):
    v, f = rings([(-0.5, 0.004), (-0.12, 0.2), (0.14, 0.17), (0.5, 0.004)], sides, 0.4)
    finish("Shard%d" % i, v, f, [p[2] + 0.5 for p in v], False, i)
# couronnes d'éclaboussure : une paroi de boue d'un seul tenant (rayon 1) qui s'évase en doigts, avec une goutte au-dessus
def crown(name, fingers, seed, x):
    rnd = random.Random(seed)
    segs, levels = 120, 9
    peaks = []
    for k in range(fingers):
        peaks.append((math.tau * (k + rnd.uniform(-0.25, 0.25)) / fingers, rnd.uniform(0.45, 0.85), rnd.uniform(0.11, 0.17)))

    def top(a):
        h = 0.20 + 0.05 * math.sin(a * 5 + seed) + 0.03 * math.sin(a * 11)
        for pa, ph, pw in peaks:
            d = math.atan2(math.sin(a - pa), math.cos(a - pa))
            h = max(h, 0.18 + ph * math.exp(-(d / pw) ** 2))
        return h

    verts, faces, heights = [], [], []
    for side in (1, -1):                      # paroi extérieure puis intérieure
        for l in range(levels):
            t = l / (levels - 1)
            for s in range(segs):
                a = math.tau * s / segs
                z = top(a) * t
                r = 0.80 + 0.34 * z ** 1.4 + side * 0.085 * (1 - t) ** 0.8
                verts.append((math.cos(a) * r, math.sin(a) * r, z))
                heights.append(min(1.0, z * 1.15))
    for k, base in enumerate((0, levels * segs)):
        for l in range(levels - 1):
            for s in range(segs):
                i, j = base + l * segs + s, base + l * segs + (s + 1) % segs
                faces.append((i, j, j + segs, i + segs) if k == 0 else (i, i + segs, j + segs, j))
    for s in range(segs):                     # lèvre
        i, j = (levels - 1) * segs + s, (levels - 1) * segs + (s + 1) % segs
        faces.append((i, j, j + levels * segs, i + levels * segs))
    for pa, ph, pw in peaks:                  # gouttes détachées au bout des doigts
        h = 0.18 + ph
        for dist, size, lift in ((0.0, 0.075, 0.10), (0.07, 0.042, 0.24)):
            r = 0.80 + 0.34 * h ** 1.4 + dist
            c = Vector((math.cos(pa) * r, math.sin(pa) * r, h + lift))
            bm = bmesh.new()
            bmesh.ops.create_icosphere(bm, subdivisions=2, radius=size)
            bm.verts.index_update()
            base = len(verts)
            for v in bm.verts:
                verts.append(tuple(c + Vector((v.co.x, v.co.y, v.co.z * 1.35))))
                heights.append(0.95)
            faces.extend([[base + v.index for v in f.verts] for f in bm.faces])
            bm.free()
    finish(name, verts, faces, heights, True, x)




def wall(name, seed):
    """pan d'éclaboussure : arc d'environ 80°, doigts de hauteurs très inégales, extrémités effilées (rayon 1)"""
    rnd = random.Random(seed)
    segs, levels = 44, 9
    span = math.radians(rnd.uniform(70, 100))
    peaks = [(rnd.uniform(0.12, 0.88), rnd.uniform(0.28, 0.95), rnd.uniform(0.035, 0.085)) for _ in range(rnd.randint(3, 5))]

    def top(u):
        h = 0.16 + 0.06 * noise.noise(Vector((u * 7, seed, 0)))
        for pu, ph, pw in peaks:
            h = max(h, 0.14 + ph * math.exp(-(abs(u - pu) / pw) ** 1.7))
        return h * min(1.0, math.sin(math.pi * min(0.999, max(0.001, u))) * 2.4)

    verts, faces, heights = [], [], []
    for side in (1, -1):
        for l in range(levels):
            t = l / (levels - 1)
            for s in range(segs):
                u = s / (segs - 1)
                a = math.pi / 2 - span / 2 + span * u
                z = top(u) * t
                wobble = 0.07 * noise.noise(Vector((u * 5, z * 3, seed)))
                r = 0.80 + 0.40 * z ** 1.3 + wobble + side * 0.08 * (1 - t) ** 0.8 * math.sin(math.pi * u) ** 0.5
                verts.append((math.cos(a) * r, math.sin(a) * r, z))
                heights.append(min(0.9, z * 1.1))
    for k, base in enumerate((0, levels * segs)):
        for l in range(levels - 1):
            for s in range(segs - 1):
                i = base + l * segs + s
                faces.append((i, i + 1, i + 1 + segs, i + segs) if k == 0 else (i, i + segs, i + 1 + segs, i + 1))
    for s in range(segs - 1):
        i = (levels - 1) * segs + s
        faces.append((i, i + 1, i + 1 + levels * segs, i + levels * segs))
    finish(name, verts, faces, heights, True, 0)


for k in range(4):
    wall("Wall%d" % k, 21 + k * 7)


def geyser(name, seed):
    rnd = random.Random(seed)
    segs, rings_ = 80, 30
    jets = [(Vector((0.05, -0.08)), 0.95, 0.19)]
    for k in range(7):
        a = math.tau * (k + rnd.uniform(-0.3, 0.3)) / 7
        d = rnd.uniform(0.38, 0.72)
        jets.append((Vector((math.cos(a) * d, math.sin(a) * d)), rnd.uniform(0.45, 0.80), rnd.uniform(0.10, 0.14)))
    verts, faces, heights = [(0.0, 0.0, 0.0)], [], [0.0]

    def height(p):
        r = min(1.0, p.length)
        h = 0.17 * (1 - r ** 2) + 0.05 * noise.noise(Vector((p.x * 5, p.y * 5, seed)))
        for c, jh, jw in jets:
            h = max(h, jh * math.exp(-((p - c).length / jw) ** 1.6))
        return max(0.0, h)

    verts, heights = [], []
    for i in range(rings_ + 1):
        for s in range(segs):
            a = math.tau * s / segs
            r = i / rings_
            lumpy = 1.0 + 0.16 * noise.noise(Vector((math.cos(a) * 2.5, math.sin(a) * 2.5, seed * 3))) * r
            p = Vector((math.cos(a) * r * lumpy, math.sin(a) * r * lumpy))
            z = height(p) if i < rings_ else 0.0
            lean = 1.0 + 0.75 * max(0.0, z - 0.17)          # les jets penchent vers l'extérieur
            verts.append((p.x * lean, p.y * lean, z))
            heights.append(min(0.8, 0.10 + z * 0.72))
    for i in range(rings_):
        for s in range(segs):
            a, b = i * segs + s, i * segs + (s + 1) % segs
            faces.append((a, b, b + segs, a + segs))
    ob = finish(name, verts, faces, heights, True, 6)
    me = ob.data
    if sum(p.normal.z * p.area for p in me.polygons) < 0:   # nappe ouverte : les faces doivent regarder le ciel
        me.flip_normals()
    print("normale moyenne", sum(p.normal.z * p.area for p in me.polygons))


geyser("Geyser", 5)
# lit de cristaux : une centaine de petites pointes serrées, couchées vers l'extérieur (rayon 1), qui remplit le centre de
# la Fragmentation sans former un disque plein (réservé aux zones à esquiver)
def druse(name, seed):
    rnd = random.Random(seed)
    verts, faces, heights = [], [], []
    count = 110
    for k in range(count):
        r = math.sqrt((k + 0.5) / count) * rnd.uniform(0.9, 1.06)
        a = k * 2.39996 + rnd.uniform(-0.25, 0.25)
        base = Vector((math.cos(a) * r, math.sin(a) * r, 0.0))
        length = rnd.uniform(0.13, 0.30) * (1.25 - 0.55 * r)
        width = length * rnd.uniform(0.22, 0.34)
        out = Vector((math.cos(a), math.sin(a), 0.0))
        lean = rnd.uniform(0.15, 0.35) + 1.1 * r                       # droit au centre, couché au bord
        axis = (Vector((0, 0, 1)) + out * lean + Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), 0))).normalized()
        side = axis.orthogonal().normalized()
        other = axis.cross(side)
        n = len(verts)
        sides = rnd.choice((3, 4, 4, 5))
        for h, w in ((0.0, 0.55), (0.55, 1.0)):
            for s in range(sides):
                ang = math.tau * s / sides
                p = base + axis * (length * h) + (side * math.cos(ang) + other * math.sin(ang)) * (width * w)
                verts.append(tuple(p))
                heights.append(h * 0.75)
        verts.append(tuple(base + axis * length))
        heights.append(1.0)
        for s in range(sides):
            t = (s + 1) % sides
            faces.append((n + s, n + t, n + sides + t, n + sides + s))
            faces.append((n + sides + s, n + sides + t, n + 2 * sides))
    me = finish(name, verts, faces, heights, False, 0)


druse("Druse0", 4)
druse("Druse1", 17)
# mottes : boules cabossées
for i in range(2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=0.5)
    for vert in bm.verts:
        d = vert.co.normalized()
        vert.co = d * (0.5 + 0.17 * noise.noise(d * 2.3 + Vector((i * 5, 1, 2))) + 0.07 * noise.noise(d * 5.5))
    bm.verts.index_update()
    v = [tuple(x.co) for x in bm.verts]
    f = [[x.index for x in face.verts] for face in bm.faces]
    bm.free()
    finish("Clod%d" % i, v, f, [p[2] + 0.5 for p in v], True, i)

os.makedirs(ROOT + r"\Assets\Resources\Burst", exist_ok=True)
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=ROOT + r"\Assets\Resources\Burst\BurstPieces.fbx", use_selection=True, object_types={"MESH"},
                         axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="FACE", colors_type="SRGB", add_leaf_bones=False)
bpy.ops.wm.save_mainfile()
print([(o.name, len(o.data.polygons)) for o in bpy.data.objects])
