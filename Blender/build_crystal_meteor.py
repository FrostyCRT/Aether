# Météore de la Tempête de cristaux (2026-12-09). Grappe de cristaux : grande flèche hexagonale (pointe vers le haut =
# vers le ciel d'où il vient), 5 cristaux secondaires inclinés en couronne, 4 petits éclats, et un cœur facetté irrégulier
# à la base (la masse du météore). Pivot au pied (Z = 0), ~1 m de haut (mise à l'échelle par le code).
# Rendu : shader PaintedCrystal -> chaque facette = éventail depuis son centre, couleur de sommet (1,1,1) au centre,
# (0,1,1) au bord (arêtes tracées), alpha = identité de facette (nuance).
import bpy, bmesh, math, random
from mathutils import Vector, Matrix

rnd = random.Random(23)
polys = []          # (liste de sommets, centre de la pièce)

def frame(axis):
    axis = axis.normalized()
    ref = Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0))
    u = axis.cross(ref).normalized(); v = axis.cross(u).normalized()
    return u, v

def crystal(base, axis, r, h, tip, sides=6):
    axis = axis.normalized(); u, v = frame(axis)
    rot = rnd.uniform(0, math.pi)
    radii = [r * rnd.uniform(0.85, 1.12) for _ in range(sides)]
    def ring(z, s, jit=0.0):
        pts = []
        for i in range(sides):
            a = rot + 2 * math.pi * i / sides
            rr = radii[i] * s
            pts.append(base + axis * (z + rnd.uniform(-jit, jit)) + (u * math.cos(a) + v * math.sin(a)) * rr)
        return pts
    R0 = ring(0.0, 0.78)
    R1 = ring(h * 0.45, 1.0)
    R2 = ring(h, 0.93, h * 0.06)          # haut du prisme un peu irrégulier
    off = (u * rnd.uniform(-1, 1) + v * rnd.uniform(-1, 1)) * r * 0.18
    apex = base + axis * (h + tip) + off
    centre = base + axis * (h * 0.5)
    polys.append((R0[::-1], centre))
    for i in range(sides):
        j = (i + 1) % sides
        polys.append(([R0[i], R0[j], R1[j], R1[i]], centre))
        polys.append(([R1[i], R1[j], R2[j], R2[i]], centre))
        polys.append(([R2[i], R2[j], apex], centre))

def core(centre, rad):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.0)
    for vtx in bm.verts:
        d = vtx.co.normalized()
        vtx.co = centre + Vector((d.x * rad, d.y * rad, d.z * rad * 0.75)) * rnd.uniform(0.86, 1.12)
    for f in bm.faces:
        polys.append(([vtx.co.copy() for vtx in f.verts], centre))
    bm.free()

# grande flèche
crystal(Vector((0, 0, -0.05)), Vector((0.06, 0.03, 1)), 0.2, 0.6, 0.38)
# couronne de cristaux secondaires
for k, a in enumerate((15, 88, 158, 226, 296)):
    a = math.radians(a + rnd.uniform(-10, 10))
    out = Vector((math.cos(a), math.sin(a), 0))
    tilt = rnd.uniform(0.55, 0.95)
    crystal(out * 0.12 + Vector((0, 0, -0.02)), out * tilt + Vector((0, 0, 1)),
            rnd.uniform(0.085, 0.125), rnd.uniform(0.2, 0.36), rnd.uniform(0.13, 0.2))
# petits éclats entre les secondaires
for a in (52, 192, 330, 125):
    a = math.radians(a)
    out = Vector((math.cos(a), math.sin(a), 0))
    crystal(out * 0.2 + Vector((0, 0, -0.03)), out * 1.3 + Vector((0, 0, 1)),
            rnd.uniform(0.04, 0.06), rnd.uniform(0.08, 0.14), rnd.uniform(0.06, 0.1))
# cœur
core(Vector((0, 0, 0.04)), 0.27)

verts, faces, cols = [], [], []
for pts, centre in polys:
    fid = rnd.random()
    c = sum(pts, Vector()) / len(pts)
    n = (pts[1] - pts[0]).cross(pts[2] - pts[0])
    if n.dot(c - centre) < 0: pts = pts[::-1]
    for k in range(len(pts)):
        a, b = pts[k], pts[(k + 1) % len(pts)]
        i = len(verts); verts.extend([c, a, b]); faces.append((i, i + 1, i + 2))
        cols.extend([(1, 1, 1, fid), (0, 1, 1, fid), (0, 1, 1, fid)])

name = 'SM_CrystalMeteor'
me = bpy.data.meshes.new(name + '_tmp')
me.from_pydata([tuple(v) for v in verts], [], faces)
me.update()
for p in me.polygons: p.use_smooth = False
col = me.color_attributes.new('Bary', 'FLOAT_COLOR', 'CORNER')
for p in me.polygons:
    for l in p.loop_indices:
        col.data[l].color = cols[me.loops[l].vertex_index]
m = bpy.data.materials.get('MCrystalMeteor') or bpy.data.materials.new('MCrystalMeteor')
m.diffuse_color = (0.7, 0.5, 1.0, 1)
me.materials.append(m)
ob = bpy.data.objects.get(name)
if ob is None:
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
else:
    old = ob.data; ob.data = me; bpy.data.meshes.remove(old)
me.name = name; ob.location = (18, -70, 0)
print(len(me.polygons), 'faces', tuple(round(v, 2) for v in ob.dimensions))

OUT = r"C:\Users\jules\My project\Aether Storm Survivor\Assets\Resources\FX\SM_CrystalMeteor.fbx"
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
loc = ob.location.copy(); ob.location = (0, 0, 0)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, colors_type='LINEAR', mesh_smooth_type='FACE',
                         add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
ob.location = loc
print('exported', OUT)
