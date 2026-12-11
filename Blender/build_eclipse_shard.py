# Éclat d'Aether de l'Éclipse (2026-12-09) : gemme hexagonale allongée à facettes, d'après l'icône de la monnaie
# (Assets/Game/Assets 2D/UI/Réputation/Eclat.png). Face avant et arrière identiques : table hexagonale, couronne de
# 12 facettes triangulaires, puis 12 facettes jusqu'au rondiste. Chaque facette = éventail depuis son centre :
# couleur de sommet (1,1,1) au centre, (0,1,1) au bord -> PaintedCrystal trace les arêtes des facettes seulement ;
# alpha = identité de facette (nuance). Hauteur 1 m (mise à l'échelle par le code).
import bpy, math, random
from mathutils import Vector

rnd = random.Random(11)
H, W = 0.5, 0.31                    # demi-hauteur, demi-largeur
CORNERS = [(0, H), (W, H * 0.47), (W, -H * 0.47), (0, -H), (-W, -H * 0.47), (-W, H * 0.47)]

def corner(i, s, d):
    x, z = CORNERS[i % 6]
    return Vector((x * s, d, z * s))

def mid(i, s, d):
    a, b = CORNERS[i % 6], CORNERS[(i + 1) % 6]
    return Vector(((a[0] + b[0]) * 0.5 * s, d, (a[1] + b[1]) * 0.5 * s))

verts, faces, cols = [], [], []

def facet(pts):
    fid = rnd.random()
    c = sum(pts, Vector()) / len(pts)
    for k in range(len(pts)):
        a, b = pts[k], pts[(k + 1) % len(pts)]
        i = len(verts); verts.extend([c, a, b]); faces.append((i, i + 1, i + 2))
        cols.extend([(1, 1, 1, fid), (0, 1, 1, fid), (0, 1, 1, fid)])

for side in (-1, 1):
    TD, CD = 0.16 * side, 0.10 * side          # profondeur de la table, de la couronne
    T = [corner(i, 0.52, TD) for i in range(6)]
    C = [mid(i, 0.86, CD) for i in range(6)]
    G = [corner(i, 1.0, 0.0) for i in range(6)]
    def f(pts):
        facet(pts if side < 0 else list(reversed(pts)))
    f(T[::-1] if side < 0 else T)
    for i in range(6):
        f([T[i], T[(i + 1) % 6], C[i]][::-1])
        f([C[i], C[(i + 1) % 6], T[(i + 1) % 6]])
        f([G[i], G[(i + 1) % 6], C[i]])
        f([C[i], G[(i + 1) % 6], C[(i + 1) % 6]][::-1])

name = 'SM_EclipseShard'
me = bpy.data.meshes.new(name + '_tmp')
me.from_pydata([tuple(v) for v in verts], [], faces)
me.update()
# normales vers l'extérieur
for p in me.polygons:
    if p.normal.dot(p.center) < 0: p.flip()
me.update()
for p in me.polygons: p.use_smooth = False
col = me.color_attributes.new('Bary', 'FLOAT_COLOR', 'CORNER')
for p in me.polygons:
    for l in p.loop_indices:
        col.data[l].color = cols[me.loops[l].vertex_index]
m = bpy.data.materials.get('MEclipseShard') or bpy.data.materials.new('MEclipseShard')
m.diffuse_color = (0.6, 0.55, 0.9, 1)
me.materials.append(m)
ob = bpy.data.objects.get(name)
if ob is None:
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
else:
    old = ob.data; ob.data = me; bpy.data.meshes.remove(old)
me.name = name; ob.location = (6, -70, 0)
print(len(me.polygons), 'faces', tuple(round(v, 2) for v in ob.dimensions))

OUT = r"C:\Users\jules\My project\Aether Storm Survivor\Assets\Resources\FX\SM_EclipseShard.fbx"
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
loc = ob.location.copy(); ob.location = (0, 0, 0)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, colors_type='LINEAR', mesh_smooth_type='FACE',
                         add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
ob.location = loc
