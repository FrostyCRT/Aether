# Bouclier de Mana de Kael (2026-12-09) : coque en cellules hexagonales (dual d'une icosphère) étirée en ovoïde autour du
# héros, bande runique à la taille et 4 losanges (repris de l'icône du nœud « Bouclier de Mana »).
# Couleur de sommet : R = distance au bord de la cellule (1 = arête), G = pièce (0 coque, 0,5 bande, 1 losange),
# B = libre, A = valeur aléatoire par cellule. UV : bande et losanges seulement. Shader Unity : Aether/ManaShield.
import bpy, bmesh, math, random
from mathutils import Vector

RX, RZ = 0.95, 1.55          # rayon horizontal, demi-hauteur (m)
rnd = random.Random(7)

verts, faces, cols, uvs = [], [], [], []

def tri(a, b, c, ca, cb, cc, ua=(0, 0), ub=(0, 0), uc=(0, 0)):
    i = len(verts); verts.extend([a, b, c]); faces.append((i, i + 1, i + 2)); cols.extend([ca, cb, cc]); uvs.extend([ua, ub, uc])

def ovoid(d):
    d = d.normalized()
    return Vector((d.x * RX, d.y * RX, d.z * RZ))

# --- coque : dual d'une icosphère (cellules hexagonales + 12 pentagones) ---
bm = bmesh.new()
bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
for v in bm.verts:
    ring = sorted(v.link_faces, key=lambda f: 0)
    n = v.co.normalized()
    t1 = n.orthogonal().normalized(); t2 = n.cross(t1)
    cs = [f.calc_center_median().normalized() for f in v.link_faces]
    cs.sort(key=lambda c: math.atan2((c - n).dot(t2), (c - n).dot(t1)))
    fid = rnd.random()
    center = ovoid(n)
    pts = [ovoid(c) for c in cs]
    for k in range(len(pts)):
        a, b = pts[k], pts[(k + 1) % len(pts)]
        tri(center, a, b, (0, 0, 0, fid), (1, 0, 0, fid), (1, 0, 0, fid))
bm.free()

# --- collier de runes incliné autour de la bulle (vu de dessus, il entoure la bulle comme l'anneau de l'icône) ---
# une bande verticale se voyait par la tranche depuis la caméra de jeu (65°) : invisible
SEG = 72
IN_R, IN_Z, OUT_R, OUT_Z = RX * 0.97, 0.30, RX * 1.42, -0.02
for k in range(SEG):
    a0, a1 = k / SEG * 2 * math.pi, (k + 1) / SEG * 2 * math.pi
    p = lambda a, r, z: Vector((math.cos(a) * r, math.sin(a) * r, z))
    u0, u1 = k / SEG, (k + 1) / SEG
    c = (0, 0.5, 0, 0)
    i0, i1, o0, o1 = p(a0, IN_R, IN_Z), p(a1, IN_R, IN_Z), p(a0, OUT_R, OUT_Z), p(a1, OUT_R, OUT_Z)
    tri(i0, i1, o1, c, c, c, (u0, 0), (u1, 0), (u1, 1))
    tri(i0, o1, o0, c, c, c, (u0, 0), (u1, 1), (u0, 1))

# --- 4 losanges posés sur le bord du collier, pointe vers l'extérieur (haut / bas / gauche / droite à l'écran) ---
LL, LW = 0.62, 0.30
slope = Vector((OUT_R - IN_R, 0, OUT_Z - IN_Z)).normalized()   # pente du collier dans le plan (radial, z)
for q in range(4):
    a = q * math.pi / 2
    out = Vector((math.cos(a), math.sin(a), 0)); side = Vector((-math.sin(a), math.cos(a), 0))
    rad = (out * slope.x + Vector((0, 0, slope.z))).normalized()
    ctr = out * (OUT_R + 0.06) + Vector((0, 0, OUT_Z - 0.02)) + Vector((0, 0, 0.03))
    P = [ctr + rad * LL / 2, ctr + side * LW / 2, ctr - rad * LL / 2, ctr - side * LW / 2]
    U = [(0.5, 1), (1, 0.5), (0.5, 0), (0, 0.5)]
    c = (0, 1, 0, q / 4)
    nrm = side.cross(rad).normalized()
    if nrm.z < 0: nrm = -nrm
    cc = ctr + nrm * 0.05   # léger relief au centre
    for k in range(4):
        tri(cc, P[k], P[(k + 1) % 4], c, c, c, (0.5, 0.5), U[k], U[(k + 1) % 4])

name = 'SM_ManaShield'
me = bpy.data.meshes.new(name + '_tmp')
me.from_pydata([tuple(v) for v in verts], [], faces)
me.update()
for p in me.polygons: p.use_smooth = True
col = me.color_attributes.new('Col', 'FLOAT_COLOR', 'CORNER')
uv = me.uv_layers.new(name='UVMap')
for p in me.polygons:
    for l in p.loop_indices:
        vi = me.loops[l].vertex_index
        col.data[l].color = cols[vi]; uv.data[l].uv = uvs[vi]
m = bpy.data.materials.get('MManaShield') or bpy.data.materials.new('MManaShield')
me.materials.append(m)
ob = bpy.data.objects.get(name)
if ob is None:
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
else:
    old = ob.data; ob.data = me; bpy.data.meshes.remove(old)
me.name = name; ob.location = (0, -70, 0)
print(len(me.polygons), 'faces', tuple(round(v, 2) for v in ob.dimensions))

OUT = r"C:\Users\jules\My project\Aether Storm Survivor\Assets\Resources\FX\SM_ManaShield.fbx"
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True); bpy.context.view_layer.objects.active = ob
loc = ob.location.copy(); ob.location = (0, 0, 0)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, colors_type='LINEAR', mesh_smooth_type='FACE',
                         add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
ob.location = loc
