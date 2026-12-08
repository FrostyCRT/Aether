# Boss 3 (Lotus de la Source) - cristal en orbite SM_SourceCrystal (2026-12-08) : cristal biterminé + 8 satellites en étoile
# + 6 éclats libres ; coque (mat 0) + cœurs (mat 1). Couleur des sommets = barycentriques de PaintedCrystal.
import bpy, bmesh, math, random
from mathutils import Vector
rnd = random.Random(808)
Z = Vector((0, 0, 1))

def build(parts):
    bm = bmesh.new(); quads = set()
    def prism(base, d, length, radius, sides, mat, tip=0.28, heel=0.06, heel_pointed=False, bulge=1.06):
        d = d.normalized(); side = d.orthogonal().normalized(); up = d.cross(side).normalized()
        tw = rnd.random() * 6.28
        radii = [radius * (0.80 + 0.40 * rnd.random()) for _ in range(sides)]
        def ring(t, sc, jit=0.0):
            vs = []
            for k in range(sides):
                a = 2 * math.pi * k / sides + tw
                r = radii[k] * sc * (1 + jit * (rnd.random() - 0.5))
                vs.append(bm.verts.new(base + d * (length * t) + (side * math.cos(a) + up * math.sin(a)) * r))
            return vs
        r0 = ring(0.0, 0.86 if not heel_pointed else 1.0)
        rm = ring((1 - tip) * 0.55, bulge, 0.08)
        r1 = ring(1 - tip, 1.0, 0.06)
        # pointe légèrement décentrée (taille naturelle)
        off = (side * (rnd.random() - 0.5) + up * (rnd.random() - 0.5)) * radius * 0.35
        tipv = bm.verts.new(base + d * length + off)
        heelv = bm.verts.new(base - d * (length * heel))
        for k in range(sides):
            k2 = (k + 1) % sides
            for a, b in ((r0, rm), (rm, r1)):
                f = bm.faces.new((a[k], a[k2], b[k2], b[k])); f.material_index = mat; quads.add(f)
            f = bm.faces.new((r1[k], r1[k2], tipv)); f.material_index = mat
            f = bm.faces.new((r0[k2], r0[k], heelv)); f.material_index = mat
    for p in parts: prism(**p)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces: f.tag = f in quads
    return bm, [f.tag for f in bm.faces]

def V(x, y, z): return Vector((x, y, z))
parts = []
# cristal principal biterminé
parts.append(dict(base=V(0, 0, -0.62), d=Z, length=1.62, radius=0.20, sides=6, mat=0, tip=0.24, heel=0.34, heel_pointed=True, bulge=1.08))
# satellites : en étoile autour du centre (silhouette lisible du dessus), certains vers le haut, d'autres vers le bas
dirs = [(1, 0.1, 1.15, 0.92, 0.12), (-0.55, 0.85, 1.05, 0.80, 0.11), (-0.6, -0.8, 1.2, 0.74, 0.105), (0.55, -0.85, 0.95, 0.66, 0.095),
        (-1, 0.05, 0.8, 0.56, 0.085), (0.6, 0.8, 0.75, 0.52, 0.08), (0.2, -1, -0.7, 0.42, 0.07), (-0.5, 0.7, -0.8, 0.38, 0.065), (0.9, -0.1, -0.85, 0.34, 0.06)]
for (x, y, z, L, r) in dirs:
    d = V(x, y, z).normalized()
    base = V(0, 0, -0.05 if z > 0 else 0.0) + d * 0.07
    parts.append(dict(base=base, d=d, length=L, radius=r, sides=6 if r > 0.07 else 5, mat=0, tip=0.30, heel=0.05))
# éclats libres qui flottent autour (biterminés)
for k in range(6):
    a = k / 6 * 6.28 + 0.4; h = (rnd.random() - 0.4) * 0.9
    c = V(math.cos(a) * 0.78, math.sin(a) * 0.78, h)
    d = V(rnd.random() - 0.5, rnd.random() - 0.5, 1).normalized()
    parts.append(dict(base=c - d * 0.09, d=d, length=0.18 + 0.08 * rnd.random(), radius=0.035, sides=4, mat=0, tip=0.4, heel=0.4, heel_pointed=True, bulge=1.0))
# cœurs lumineux (matériau 1) dans le principal et les deux plus grands satellites
parts.append(dict(base=V(0, 0, -0.42), d=Z, length=1.22, radius=0.085, sides=6, mat=1, tip=0.3, heel=0.3, heel_pointed=True, bulge=1.0))
for (x, y, z, L, r) in dirs[:2]:
    d = V(x, y, z).normalized()
    parts.append(dict(base=V(0, 0, -0.05) + d * 0.1, d=d, length=L * 0.7, radius=r * 0.45, sides=5, mat=1, tip=0.3, heel=0.05))

bm, flags = build(parts)
name = 'SM_SourceCrystal'
me = bpy.data.meshes.new(name + '_tmp'); bm.to_mesh(me); bm.free()
for p in me.polygons: p.use_smooth = False
col = me.color_attributes.new('Bary', 'FLOAT_COLOR', 'CORNER')
for p in me.polygons:
    fid = rnd.random(); li = list(p.loop_indices)
    if flags[p.index] and len(li) == 4:
        for k, l in enumerate(li): col.data[l].color = ((0, 1, 1), (1, 0, 1), (1, 0, 1), (0, 1, 1))[k] + (fid,)
    else:
        for k, l in enumerate(li): col.data[l].color = ((1, 0, 0), (0, 1, 0), (0, 0, 1))[k % 3] + (fid,)
for mn, c in (('MSource_Shell', (0.5, 0.75, 0.95, 1)), ('MSource_Core', (0.85, 0.95, 1, 1))):
    m = bpy.data.materials.get(mn) or bpy.data.materials.new(mn)
    m.diffuse_color = c
    me.materials.append(m)
ob = bpy.data.objects.get(name)
if ob is None:
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
else:
    old = ob.data; ob.data = me; bpy.data.meshes.remove(old)
me.name = name; ob.location = (0, -60, 0)
print(len(me.polygons), 'faces', tuple(round(v, 2) for v in ob.dimensions))

OUT = r"C:\Users\jules\My project\Aether Storm Survivor\Assets\Game\3D Models\Boss3\SM_SourceCrystal.fbx"
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.sort_elements(type='MATERIAL', elements={'FACE'}); bpy.ops.object.mode_set(mode='OBJECT')
loc = ob.location.copy(); ob.location = (0, 0, 0)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, colors_type='LINEAR', mesh_smooth_type='FACE',
                         add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
ob.location = loc
