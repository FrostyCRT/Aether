# Pièce d'or du Gobelin doré (2026-12-09). Axe de la pièce = Z Blender (-> Y Unity, comme l'ancien cylindre).
# Diamètre 0,55 m, épaisseur 0,08 m (taille réelle, échelle 1 dans Unity). Tranche crénelée, bord épais en relief,
# fond creusé (matériau 1 = or sombre), étoile à 4 branches en pointe de diamant au centre (matériau 0 = or clair).
# Les deux faces sont identiques.
import bpy, bmesh, math
from mathutils import Vector

N = 48                         # segments autour
R, RN = 0.275, 0.269           # rayon de la tranche, fond des crans
T = 0.04                       # demi-épaisseur
RIM_IN, FIELD_R, FIELD_Z = 0.214, 0.196, 0.016
STAR_OUT, STAR_IN, STAR_TOP = 0.165, 0.055, 0.050

bm = bmesh.new()
def ring(r, z, notch=False):
    vs = []
    for i in range(N):
        a = 2 * math.pi * i / N
        rr = (R if i % 2 == 0 else RN) if notch else r
        vs.append(bm.verts.new((rr * math.cos(a), rr * math.sin(a), z)))
    return vs
def bridge(A, B, mat):
    for i in range(N):
        j = (i + 1) % N
        f = bm.faces.new((A[i], A[j], B[j], B[i])); f.material_index = mat

edge_lo = ring(R, -T * 0.72, True)
edge_hi = ring(R, T * 0.72, True)
bridge(edge_lo, edge_hi, 0)                       # tranche crénelée
for s in (1, -1):
    e = edge_hi if s > 0 else edge_lo
    bev = ring(R - 0.016, s * T)                  # chanfrein extérieur
    top_in = ring(RIM_IN, s * T)                  # dessus du bord
    slope = ring(FIELD_R, s * FIELD_Z)            # pente vers le fond
    rings = [e, bev, top_in]
    for k in range(2):
        (bridge(rings[k], rings[k + 1], 0) if s > 0 else bridge(rings[k + 1], rings[k], 0))
    (bridge(top_in, slope, 0) if s > 0 else bridge(slope, top_in, 0))
    # fond : anneau jusqu'au contour de l'étoile (8 sommets d'étoile, 6 segments de cercle par sommet)
    star = []
    for k in range(8):
        a = math.pi / 2 * (k // 2) + (math.pi / 4 if k % 2 else 0.0)
        r = STAR_OUT if k % 2 == 0 else STAR_IN
        star.append(bm.verts.new((r * math.cos(a), r * math.sin(a), s * FIELD_Z)))
    # chaque sommet de l'étoile relie 6 sommets du cercle du fond
    for k in range(8):
        a0 = (k - 0.5) * N / 8
        for i in range(6):
            i0 = int(round(a0 + i)) % N; i1 = (i0 + 1) % N
            tri = (slope[i0], slope[i1], star[k])
            f = bm.faces.new(tri if s > 0 else tri[::-1]); f.material_index = 1
        nk = (k + 1) % 8
        i1 = int(round(a0 + 6)) % N
        tri = (star[k], slope[i1], star[nk])
        f = bm.faces.new(tri if s > 0 else tri[::-1]); f.material_index = 1
    # étoile en pointe de diamant
    tip = bm.verts.new((0, 0, s * STAR_TOP))
    for k in range(8):
        tri = (star[k], star[(k + 1) % 8], tip)
        f = bm.faces.new(tri if s > 0 else tri[::-1]); f.material_index = 0

bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
name = 'SM_GoldCoin'
me = bpy.data.meshes.new(name + '_tmp')
bm.to_mesh(me); bm.free()
for p in me.polygons: p.use_smooth = True
for mn, col in (('MGoldCoin', (1, 0.78, 0.25, 1)), ('MGoldCoinDeep', (0.7, 0.45, 0.1, 1))):
    m = bpy.data.materials.get(mn) or bpy.data.materials.new(mn)
    m.diffuse_color = col
    me.materials.append(m)
ob = bpy.data.objects.get(name)
if ob is None:
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
else:
    old = ob.data; ob.data = me; bpy.data.meshes.remove(old)
me.name = name; ob.location = (12, -70, 0)
bpy.context.view_layer.objects.active = ob
bpy.ops.object.select_all(action='DESELECT'); ob.select_set(True)
try:
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
except Exception as ex:
    print('smooth by angle:', ex)
print(len(me.polygons), 'faces', tuple(round(v, 3) for v in ob.dimensions))

OUT = r"C:\Users\jules\My project\Aether Storm Survivor\Assets\Resources\FX\SM_GoldCoin.fbx"
loc = ob.location.copy(); ob.location = (0, 0, 0)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE',
                         add_leaf_bones=False, bake_anim=False, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
ob.location = loc
print('exported', OUT)
