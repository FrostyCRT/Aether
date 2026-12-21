"""Essai du pipeline HQ sur une pièce : groupe de dalles usées (jour). Lancé en arrière-plan :
blender -b --factory-startup --python hq_test_slabs.py
Sortie : Blender/hq/out/ (textures cuites + rendu d'aperçu vu par la caméra du jeu)."""
import bpy, sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hq_kit as K

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "out")
os.makedirs(OUT, exist_ok=True)
K.clear_scene()
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
try:
    pr = bpy.context.preferences.addons['cycles'].preferences
    pr.compute_device_type = 'OPTIX'; pr.get_devices()
    for d in pr.devices: d.use = True
    sc.cycles.device = 'GPU'
except Exception as e:
    print("GPU off:", e)
sc.cycles.samples = 16

# ---------- HAUTE définition : 6 dalles + 5 galets, épaisseur ~6 cm, enfoncées ----------
r = random.Random(7)
parts = []
slabs = [((-0.55, 0.30), (0.42, 0.30)), ((0.32, 0.44), (0.34, 0.36)), ((0.05, -0.32), (0.46, 0.27)),
         ((-0.82, -0.42), (0.27, 0.27)), ((0.90, -0.22), (0.24, 0.31)), ((-0.18, 1.00), (0.29, 0.22))]
for i, ((x, y), (sx, sy)) in enumerate(slabs):
    h = r.uniform(0.07, 0.09)
    parts.append(K.slab_high("s%d" % i, sx, sy, h, (x, y, 0), r.uniform(-0.5, 0.5), seed=i * 13 + 1, nverts=r.randint(6, 9),
                             bevel=0.025, chip=0.025, wobble=0.016, sink=h - r.uniform(0.04, 0.06)))
for i in range(6):
    a = r.uniform(0, 6.28); d = r.uniform(1.05, 1.4); s = r.uniform(0.06, 0.10)
    parts.append(K.slab_high("p%d" % i, s, s * 0.8, 0.07, (math.cos(a) * d, math.sin(a) * d, 0), a, seed=90 + i, nverts=6,
                             irr=0.3, bevel=0.02, chip=0.006, wobble=0.008, sink=0.04))
for p in parts:
    K.apply_all(p)
high = K.join(parts, "Slabs_high")
# ne garder que ce qui dépasse du sol (z > 0)
import bmesh
bm = bmesh.new(); bm.from_mesh(high.data)
bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, 0.002), plane_no=(0, 0, 1), clear_inner=True)
bm.to_mesh(high.data); bm.free()
print("high tris", K.tris(high), "zmax", max(v.co.z for v in high.data.vertices))

# ---------- matériau peint (procédural) sur la haute déf. ----------
def painted_stone_mat():
    m = bpy.data.materials.new("HQ_PaintStone"); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial'); em = N.new('ShaderNodeEmission')
    L.new(em.outputs[0], out.inputs['Surface'])
    tc = N.new('ShaderNodeTexCoord')
    nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 2.2; nz.inputs['Detail'].default_value = 3
    L.new(tc.outputs['Object'], nz.inputs['Vector'])
    ramp = N.new('ShaderNodeValToRGB')  # pierre : 3 tons chauds
    cr = ramp.color_ramp; cr.interpolation = 'CONSTANT'
    cr.elements[0].color = (0.16, 0.13, 0.10, 1); cr.elements[1].position = 0.42; cr.elements[1].color = (0.26, 0.21, 0.15, 1)
    e = cr.elements.new(0.60); e.color = (0.36, 0.30, 0.21, 1)
    L.new(nz.outputs['Fac'], ramp.inputs[0])
    # arêtes éclairées (pointiness)
    geo = N.new('ShaderNodeNewGeometry')
    pm = N.new('ShaderNodeMapRange'); pm.inputs[1].default_value = 0.505; pm.inputs[2].default_value = 0.545
    L.new(geo.outputs['Pointiness'], pm.inputs[0])
    edge = N.new('ShaderNodeMix'); edge.data_type = 'RGBA'; edge.blend_type = 'SCREEN'
    L.new(pm.outputs[0], edge.inputs['Factor']); L.new(ramp.outputs[0], edge.inputs[6])
    edge.inputs[7].default_value = (0.62, 0.55, 0.40, 1)
    # creux sombres (AO)
    ao = N.new('ShaderNodeAmbientOcclusion'); ao.samples = 16; ao.inputs['Distance'].default_value = 0.12
    am = N.new('ShaderNodeMapRange'); am.inputs[1].default_value = 0.2; am.inputs[2].default_value = 1.0
    am.inputs[3].default_value = 0.25; am.inputs[4].default_value = 1.0
    L.new(ao.outputs['AO'], am.inputs[0])
    dark = N.new('ShaderNodeMix'); dark.data_type = 'RGBA'; dark.blend_type = 'MULTIPLY'; dark.inputs['Factor'].default_value = 1
    L.new(edge.outputs[2], dark.inputs[6])
    comb = N.new('ShaderNodeCombineColor'); [L.new(am.outputs[0], comb.inputs[i]) for i in range(3)]
    L.new(comb.outputs[0], dark.inputs[7])
    # mousse : dans les creux (AO bas) et sur les bords, tachetée
    mn = N.new('ShaderNodeTexNoise'); mn.inputs['Scale'].default_value = 3.5; mn.inputs['Detail'].default_value = 4
    L.new(tc.outputs['Object'], mn.inputs['Vector'])
    inv = N.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
    L.new(ao.outputs['AO'], inv.inputs[1])
    mk = N.new('ShaderNodeMath'); mk.operation = 'ADD'
    L.new(inv.outputs[0], mk.inputs[0]); L.new(mn.outputs['Fac'], mk.inputs[1])
    mr = N.new('ShaderNodeMapRange'); mr.inputs[1].default_value = 0.92; mr.inputs[2].default_value = 0.97
    L.new(mk.outputs[0], mr.inputs[0])
    moss = N.new('ShaderNodeMix'); moss.data_type = 'RGBA'
    L.new(mr.outputs[0], moss.inputs['Factor']); L.new(dark.outputs[2], moss.inputs[6])
    mcol = N.new('ShaderNodeMix'); mcol.data_type = 'RGBA'
    L.new(mn.outputs['Fac'], mcol.inputs['Factor'])
    mcol.inputs[6].default_value = (0.10, 0.17, 0.04, 1); mcol.inputs[7].default_value = (0.30, 0.42, 0.08, 1)
    L.new(mcol.outputs[2], moss.inputs[7])
    L.new(moss.outputs[2], em.inputs['Color'])
    return m

high.data.materials.clear(); high.data.materials.append(painted_stone_mat())

# ---------- version JEU + cuisson ----------
bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0)); bake_ground = bpy.context.active_object
low = K.make_low(high, "Slabs", ratio=0.012)
print("low tris", K.tris(low))
img_c = bpy.data.images.new("Slabs_albedo", K.TEX_RES, K.TEX_RES)
img_n = bpy.data.images.new("Slabs_normal", K.TEX_RES, K.TEX_RES); img_n.colorspace_settings.name = 'Non-Color'
lm = bpy.data.materials.new("Slabs_bake"); lm.use_nodes = True
low.data.materials.clear(); low.data.materials.append(lm)
tn = lm.node_tree.nodes.new('ShaderNodeTexImage')

def bake(kind, img):
    tn.image = img; lm.node_tree.nodes.active = tn
    bpy.ops.object.select_all(action='DESELECT')
    high.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
    sc.render.bake.use_selected_to_active = True
    sc.render.bake.cage_extrusion = 0.03; sc.render.bake.max_ray_distance = 0.08; sc.render.bake.margin = 8
    bpy.ops.object.bake(type=kind)
    img.filepath_raw = os.path.join(OUT, img.name + ".png"); img.file_format = 'PNG'; img.save()

bake('EMIT', img_c)
bake('NORMAL', img_n)

# ---------- matériau final (comme dans Unity : albedo + normal map) ----------
nt = lm.node_tree; N = nt.nodes; Lk = nt.links
bsdf = next(n for n in N if n.type == 'BSDF_PRINCIPLED')
Lk.new(tn.outputs['Color'], bsdf.inputs['Base Color']); tn.image = img_c
tn2 = N.new('ShaderNodeTexImage'); tn2.image = img_n
nm = N.new('ShaderNodeNormalMap'); Lk.new(tn2.outputs['Color'], nm.inputs['Color']); Lk.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
bsdf.inputs['Roughness'].default_value = 0.9
high.hide_render = True
bpy.data.objects.remove(bake_ground, do_unlink=True)

# ---------- aperçu vu comme en jeu : ortho, inclinée à 65°, sol de la carte ----------
bpy.ops.mesh.primitive_plane_add(size=8); g = bpy.context.active_object
gm = bpy.data.materials.new("ground"); gm.use_nodes = True
gb = next(n for n in gm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); gt = gm.node_tree.nodes.new('ShaderNodeTexImage')
gt.image = bpy.data.images.load(r"C:/Users/jules/My project/Aether Storm Survivor/Assets/Game/Assets 2D/Textures/Tex_Ground_Day.png")
gmap = gm.node_tree.nodes.new('ShaderNodeMapping'); gmap.inputs['Scale'].default_value = (2, 2, 1)
gtc = gm.node_tree.nodes.new('ShaderNodeTexCoord'); gm.node_tree.links.new(gtc.outputs['UV'], gmap.inputs[0]); gm.node_tree.links.new(gmap.outputs[0], gt.inputs[0])
gm.node_tree.links.new(gt.outputs['Color'], gb.inputs['Base Color'])
g.data.materials.append(gm)
cam = bpy.data.cameras.new("cam"); cam.type = 'ORTHO'; cam.ortho_scale = 3.6
co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
co.rotation_euler = (math.radians(25), 0, 0); co.location = (0, -10 * math.sin(math.radians(25)), 10 * math.cos(math.radians(25)))
sun = bpy.data.lights.new("sun", 'SUN'); sun.energy = 3.5; so = bpy.data.objects.new("sun", sun)
sc.collection.objects.link(so); so.rotation_euler = (math.radians(40), math.radians(15), math.radians(30))
sc.world = sc.world or bpy.data.worlds.new("w"); sc.world.use_nodes = True
bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (0.5, 0.55, 0.6, 1); bg.inputs[1].default_value = 0.6
sc.view_settings.view_transform = 'Standard'
sc.render.resolution_x = sc.render.resolution_y = 700; sc.cycles.samples = 32
sc.render.filepath = os.path.join(OUT, "preview_slabs.png")
bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "hq_test_slabs.blend"))
print("DONE")
