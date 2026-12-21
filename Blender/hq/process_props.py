"""GLB Hunyuan3D -> pièce de décor au sol plate pour Unity (2026-12-19).
Usage : blender -b --factory-startup --python process_props.py -- <glb> <nom> <kit> <taille_m> <haut_max_m> <pca|up> <flip 0|1> <ombre 0|1> <lueur 0|1>
  pca  : le plus petit axe de l'objet devient la verticale (objet couché) ; up : garde la verticale du modèle
  flip : retourne l'objet (face du dessous vers le haut)
  ombre: retire les faces de l'ombre peinte (texels gris-bleu pâles au ras du sol)
  lueur: écrit <nom>_emission.png (texels bleu-violet lumineux, atténués)
Sortie : Assets/Game/3D Models/Maps/HQ/<kit>/<nom>.fbx + _albedo.png (+ _emission.png) ; aperçu Blender/hq/out/<nom>.png"""
import bpy, bmesh, sys, os
import numpy as np
from mathutils import Matrix, Vector

a = sys.argv[sys.argv.index("--") + 1:]
glb, name, kit = a[0], a[1], a[2]
size, hmax = float(a[3]), float(a[4])
mode, flip, deshadow, glow = a[5], a[6] == "1", a[7] == "1", a[8] == "1"
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "Assets", "Game", "3D Models", "Maps", "HQ", kit)
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
for o in meshes:
    o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
    o.parent = None
bpy.ops.object.select_all(action="DESELECT")
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
if len(meshes) > 1: bpy.ops.object.join()
ob = bpy.context.view_layer.objects.active
for o in list(bpy.context.scene.objects):
    if o != ob: bpy.data.objects.remove(o)
me = ob.data

def verts():
    v = np.zeros(len(me.vertices) * 3); me.vertices.foreach_get("co", v); return v.reshape(-1, 3)

v = verts(); c = v.mean(0)
if mode == "pca":
    _, _, vt = np.linalg.svd(v - c, full_matrices=False)
    ax = vt[2]
    if ax[1] > 0: ax = -ax          # la face vue par la caméra (-Y à l'import) passe vers le haut
    R = np.eye(3)
    zt = ax / np.linalg.norm(ax)
    xt = vt[0] - zt * vt[0].dot(zt); xt /= np.linalg.norm(xt)
    yt = np.cross(zt, xt)
    R = np.stack([xt, yt, zt])       # lignes = nouveaux axes
    M = Matrix(((*R[0], 0), (*R[1], 0), (*R[2], 0), (0, 0, 0, 1))) @ Matrix.Translation(Vector(-c))
    me.transform(M)
else:
    me.transform(Matrix.Translation(Vector((-c[0], -c[1], 0))))
if flip: me.transform(Matrix.Rotation(np.pi, 4, "X"))

# taille réelle : plus grande dimension horizontale = size ; hauteur ramenée à hmax si besoin ; posé à z = 0
v = verts()
ext = v.max(0) - v.min(0)
s = size / max(ext[0], ext[1])
me.transform(Matrix.Scale(s, 4))
v = verts(); h = v[:, 2].max() - v[:, 2].min()
if h > hmax: me.transform(Matrix.Diagonal((1, 1, hmax / h, 1)))
v = verts(); me.transform(Matrix.Translation(Vector((-(v[:, 0].max() + v[:, 0].min()) / 2, -(v[:, 1].max() + v[:, 1].min()) / 2, -v[:, 2].min()))))

# texture
img = None
for m in me.materials:
    if m and m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == "TEX_IMAGE" and n.image: img = n.image; break
    if img: break
W, H = img.size
px = np.array(img.pixels[:]).reshape(H, W, 4)

if deshadow:
    uv = me.uv_layers.active.data
    bm = bmesh.new(); bm.from_mesh(me)
    uvl = bm.loops.layers.uv.active
    dead = []
    for f in bm.faces:
        if f.calc_center_median().z > 0.02: continue
        u, w = f.loops[0][uvl].uv
        p = px[min(H - 1, int(w * H)), min(W - 1, int(u * W)), :3]
        mx, mn = p.max(), p.min()
        if mx > 0.45 and (mx - mn) / max(mx, 1e-4) < 0.22 and p[2] >= p[0] - 0.02: dead.append(f)
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    bm.to_mesh(me); bm.free()
    print("ombre retirée :", len(dead), "faces")

dec = ob.modifiers.new("dec", "DECIMATE"); dec.ratio = min(1.0, 5000 / max(1, len(me.polygons)))
bpy.context.view_layer.objects.active = ob; bpy.ops.object.modifier_apply(modifier="dec")

img.filepath_raw = os.path.join(OUT, name + "_albedo.png"); img.file_format = "PNG"; img.save()
if glow:
    rgb = px[:, :, :3]
    mx = rgb.max(2); mn = rgb.min(2); sat = (mx - mn) / np.maximum(mx, 1e-4)
    blue = (rgb[:, :, 2] >= mx - 1e-4) & (rgb[:, :, 2] > rgb[:, :, 1] + 0.05)
    mask = blue * np.clip((sat - 0.30) / 0.25, 0, 1) * np.clip((mx - 0.45) / 0.3, 0, 1)
    em = np.dstack([rgb * mask[..., None] * 0.6, np.ones((H, W))])
    ei = bpy.data.images.new(name + "_emission", W, H)
    ei.pixels[:] = em.ravel(); ei.filepath_raw = os.path.join(OUT, name + "_emission.png"); ei.file_format = "PNG"; ei.save()
    print("lueur : %.1f %% des texels" % (100 * (mask > 0.1).mean()))

ob.name = name
v = verts(); print("taille", (v.max(0) - v.min(0)).round(3), "tris", sum(len(p.vertices) - 2 for p in me.polygons))
bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, path_mode="STRIP",
                         bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False, apply_unit_scale=True)

# aperçu vu du dessus incliné (comme en jeu)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.scene.collection.objects.link(cam)
cam.data.type = "ORTHO"; cam.data.ortho_scale = size * 1.4
cam.rotation_euler = (np.radians(25), 0, 0); cam.location = (0, -10 * np.sin(np.radians(25)), 10 * np.cos(np.radians(25)))
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); bpy.context.scene.collection.objects.link(sun)
sun.rotation_euler = (np.radians(40), 0, np.radians(30)); sun.data.energy = 3
sc = bpy.context.scene; sc.camera = cam
sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.35, 0.4, 0.25)
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
sc.render.resolution_x = sc.render.resolution_y = 384
sc.render.filepath = os.path.join(ROOT, "Blender", "hq", "out", name + ".png")
bpy.ops.render.render(write_still=True)
print("OK", name)
