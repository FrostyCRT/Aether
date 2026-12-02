# Éclairs en 3D du sort Foudre : zigzag taillé, épais au départ et en pointe au bout, avec deux fourches.
# Longueur de référence 4 le long de +Y (Unity : +Z), zigzag dans le plan XY, faible épaisseur en Z.
# Couleur de sommet R : 1 = cœur (arête du milieu), 0 = bord. Sortie : Assets/Resources/Lightning/Bolts.fbx
import bpy, bmesh, random, os
from mathutils import Vector

ROOT = r"C:\Users\jules\My project\Aether"
OUT = ROOT + r"\Assets\Resources\Lightning"
os.makedirs(OUT, exist_ok=True)
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes):
    bpy.data.meshes.remove(m)
bpy.ops.wm.save_as_mainfile(filepath=ROOT + r"\Blender\LightningBolts.blend")

# deux familles : « Bolt » (4) pour les rebonds, « Long » (10) pour le départ du héros, avec plus de cassures et de fourches


def ribbon(bm, core, points, widths):
    """Prisme en losange le long d'une ligne brisée : angles vifs, bouts en pointe."""
    rings = []
    for i, p in enumerate(points):
        before = (p - points[i - 1]).normalized() if i > 0 else None
        after = (points[i + 1] - p).normalized() if i < len(points) - 1 else None
        d = ((before or after) + (after or before)).normalized()
        side = Vector((-d.y, d.x, 0))
        miter = 1.0
        if before and after:
            miter = 1.0 / max(0.55, abs(side.dot(Vector((-before.y, before.x, 0)))))
        w = widths[i] * miter
        ring = []
        for offset, value in ((side * w, 0.0), (Vector((0, 0, widths[i] * 0.55)), 1.0),
                              (-side * w, 0.0), (Vector((0, 0, -widths[i] * 0.55)), 1.0)):
            v = bm.verts.new(p + offset)
            v[core] = value
            ring.append(v)
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for k in range(4):
            bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])


def build(index, name="Bolt", length=4.0, steps=7, forks=(3,)):
    rnd = random.Random(7 + index * 31 + steps)
    bm = bmesh.new()
    core = bm.verts.layers.float.new("core")
    points, widths = [], []
    sign = 1 if index % 2 == 0 else -1
    # cassures irrégulières (une alternance régulière faisait un ressort) : tronçons de longueurs très différentes,
    # grands et petits écarts mêlés, deux écarts parfois du même côté
    spans = [rnd.uniform(0.45, 1.6) for _ in range(steps)]
    total, run = sum(spans), 0.0
    for i in range(steps + 1):
        t = run / total
        x = 0.0
        if 0 < i < steps:
            big = rnd.random() < 0.45
            x = sign * (rnd.uniform(0.34, 0.62) if big else rnd.uniform(0.05, 0.22))
            if rnd.random() < 0.8:
                sign = -sign
        points.append(Vector((x, t * length, 0)))
        widths.append(0.14 * (1 - 0.55 * t) if 0 < i < steps else 0.015)
        if i < steps:
            run += spans[i]
    ribbon(bm, core, points, widths)
    # deux fourches qui repartent en biais, vers l'avant et vers l'extérieur
    for j, i in enumerate(forks):
        start = points[i]
        out = 1 if start.x > 0 else -1
        reach = 0.65        # fourches courtes et discrètes
        p1 = start + Vector((out * rnd.uniform(0.28, 0.4), rnd.uniform(0.18, 0.3), 0)) * reach
        p2 = p1 + Vector((-out * rnd.uniform(0.02, 0.1), rnd.uniform(0.22, 0.32), 0)) * reach
        p3 = p2 + Vector((out * rnd.uniform(0.26, 0.42), rnd.uniform(0.2, 0.34), 0)) * reach
        w = widths[i] * (0.5 - 0.1 * (j % 2))
        ribbon(bm, core, [start, p1, p2, p3], [w, w * 0.75, w * 0.5, 0.01])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("%s%d" % (name, index))
    bm.to_mesh(me)
    bm.free()
    values = [d.value for d in me.attributes["core"].data]
    colors = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    for loop in me.loops:
        v = values[loop.vertex_index]
        colors.data[loop.index].color = (v, v, v, 1)
    for p in me.polygons:
        p.use_smooth = True      # normales moyennées : le liseré (coque retournée) reste fermé
    ob = bpy.data.objects.new("%s%d" % (name, index), me)
    bpy.context.collection.objects.link(ob)
    return ob


bolts = [build(i) for i in range(4)] + [build(i, "Long", 10.0, 13, (4, 9)) for i in range(4)]
bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.fbx(filepath=OUT + r"\Bolts.fbx", use_selection=True, object_types={"MESH"},
                         axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="FACE", add_leaf_bones=False)
for i, ob in enumerate(bolts):
    ob.location.x = (i - 3.5) * 1.8
bpy.ops.wm.save_mainfile()
print([(o.name, len(o.data.polygons), [round(v, 2) for v in o.dimensions]) for o in bolts])
