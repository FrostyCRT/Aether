# Orbe de cristal CRASSEUX (fusion Orbe de boue) : copie exacte du maillage de l'Orbe de cristal (exporté d'Unity), sur
# laquelle de la boue est plaquée comme sur un ballon après un match sous la pluie : grosses plaques épaisses, coulures
# d'impact, éclaboussures. Sortie : Blender/Export/CrystalOrbMud.json + Assets/Game/3D Models/Lot1/CrystalOrbMud_Albedo.png,
# puis menu Unity « Aether/Importer l'orbe boueux » (Assets/Editor/CrystalOrbMudImporter.cs).
import bpy, bmesh, json, math, random
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

ROOT = r"C:\Users\jules\My project\Aether"
OUT = ROOT + r"\Assets\Game\3D Models\Lot1"
src = json.load(open(ROOT + r"\Blender\crystalorb_source.json"))
random.seed(7)

for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=ROOT + r"\Blender\CrystalOrbMud.blend")


def lin(c):
    return tuple((v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


# ---------- copie du cristal (Unity x,y,z -> Blender x,z,y : triangles retournés) ----------
verts = [(v[0], v[2], v[1]) for v in src["v"]]
tris = [(src["t"][i], src["t"][i + 2], src["t"][i + 1]) for i in range(0, len(src["t"]), 3)]
me = bpy.data.meshes.new("CrystalOrb_Copy")
me.from_pydata(verts, [], tris)
col = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
for i, c in enumerate(src["c"]):
    col.data[i].color = (*lin(c), 1)
crystal = bpy.data.objects.new("CrystalOrb_Copy", me)
bpy.context.collection.objects.link(crystal)
bvh = BVHTree.FromPolygons([Vector(v) for v in verts], tris)


def surface(d):
    hit = bvh.ray_cast(d * 2.0, -d)[0]
    return hit.length if hit else 0.49


# ---------- où la boue s'est collée ----------
def unit():
    while True:
        v = Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1)))
        if 0.1 < v.length < 1:
            return v.normalized()


# plaques bien réparties (spirale de Fibonacci bousculée) pour qu'on en voie sur toutes les faces quand l'orbe roule
splats = []
N = 9
for i in range(N):
    z = 1 - 2 * (i + 0.5) / N
    a = i * 2.39996
    c = Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z))
    c = (c + unit() * 0.22).normalized()
    splats.append((c, random.uniform(0.27, 0.46), random.uniform(0.012, 0.020)))
drops = []
for c, r, h in splats:
    for _ in range(11):   # éclaboussures autour de chaque plaque
        t = c.orthogonal().normalized()
        t.rotate(__import__("mathutils").Quaternion(c, random.uniform(0, math.tau)))
        ang = r * random.uniform(1.05, 1.75)
        d = (c * math.cos(ang) + t * math.sin(ang)).normalized()
        drops.append((d, random.uniform(0.025, 0.065), random.uniform(0.004, 0.009)))


def field(d):
    """(couverture > 0 = boue, épaisseur)"""
    warp = Vector((noise.noise(d * 3.1), noise.noise(d * 3.1 + Vector((7, 0, 0))), noise.noise(d * 3.1 + Vector((0, 9, 0)))))
    q = (d + warp * 0.16).normalized()
    ragged = noise.noise(d * 7.5) * 0.30 + noise.noise(d * 17.0) * 0.10
    best, thick = -1.0, 0.0
    for c, r, h in splats:
        t = c.orthogonal().normalized()
        along = (q - c).dot(t)
        p = (q - t * along * 0.38).normalized()          # plaque allongée
        f = 1.0 - p.angle(c) / (r * (1.0 + ragged))
        if f > best:
            best = f
        if f > 0:
            lump = 0.90 + 0.30 * noise.noise(d * 7.0) + 0.08 * noise.noise(d * 22.0)
            thick = max(thick, h * min(1.0, f * 4.0) ** 0.5 * lump)
    for c, r, h in drops:
        f = 1.0 - d.angle(c) / (r * (1.0 + ragged * 0.6))
        if f > best:
            best = f
        if f > 0:
            thick = max(thick, h * min(1.0, f * 1.8) ** 0.5)
    return best, thick


bm = bmesh.new()
bmesh.ops.create_icosphere(bm, subdivisions=8, radius=1.0)
bm.verts.ensure_lookup_table()
print("couverture", round(sum(field(v.co.normalized())[0] > 0 for v in bm.verts) / len(bm.verts), 2))
cover = {}
for v in bm.verts:
    d = v.co.normalized()
    f, th = field(d)
    cover[v] = f
    # le bord plonge juste sous la surface : le contour est net et la boue « colle » au cristal
    off = (0.005 + th) if f > 0 else max(-0.006, f * 0.15)
    v.co = d * (surface(d) + off)
bmesh.ops.delete(bm, geom=[face for face in bm.faces if all(cover[v] <= -0.02 for v in face.verts)], context="FACES")
mud_me = bpy.data.meshes.new("CrystalOrb_Mud")
values = [max(0.0, min(1.0, cover[v] * 3.0)) for v in bm.verts]
bm.to_mesh(mud_me)
bm.free()
attr = mud_me.attributes.new("depth", "FLOAT", "POINT")
for i, val in enumerate(values):
    attr.data[i].value = val
mud = bpy.data.objects.new("CrystalOrb_Mud", mud_me)
bpy.context.collection.objects.link(mud)

bpy.context.view_layer.objects.active = mud
mud.select_set(True)
dec = mud.modifiers.new("dec", "DECIMATE")
dec.ratio = min(1.0, 14000 / max(1, len(mud_me.polygons)))
bpy.ops.object.modifier_apply(modifier=dec.name)
for p in mud.data.polygons:
    p.use_smooth = True
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004)
bpy.ops.object.mode_set(mode="OBJECT")

# ---------- texture peinte puis cuite ----------
mat = bpy.data.materials.new("MudBake")
mat.use_nodes = True
nt = mat.node_tree
nt.nodes.clear()
N_ = nt.nodes.new
L = nt.links.new
tc = N_("ShaderNodeTexCoord")


def noise_node(scale, detail=4.0, distortion=0.0):
    n = N_("ShaderNodeTexNoise")
    n.inputs["Scale"].default_value = scale
    n.inputs["Detail"].default_value = detail
    n.inputs["Distortion"].default_value = distortion
    L(tc.outputs["Object"], n.inputs["Vector"])
    return n.outputs["Fac"]


def ramp(fac, stops):
    r = N_("ShaderNodeValToRGB")
    els = r.color_ramp.elements
    while len(els) < len(stops):
        els.new(0.5)
    for e, (p, c) in zip(els, stops):
        e.position = p
        e.color = (*lin(c), 1)
    L(fac, r.inputs["Fac"])
    return r.outputs["Color"]


def mix(a, b, fac, mode="MIX"):
    m = N_("ShaderNodeMix")
    m.data_type = "RGBA"
    m.blend_type = mode
    if isinstance(fac, float):
        m.inputs["Factor"].default_value = fac
    else:
        L(fac, m.inputs["Factor"])
    for socket, val in ((6, a), (7, b)):
        if isinstance(val, tuple):
            m.inputs[socket].default_value = (*lin(val), 1)
        else:
            L(val, m.inputs[socket])
    return m.outputs[2]


def to01(sock, lo, hi):
    m = N_("ShaderNodeMapRange")
    m.inputs["From Min"].default_value = lo
    m.inputs["From Max"].default_value = hi
    L(sock, m.inputs["Value"])
    return m.outputs["Result"]


base = ramp(noise_node(5.0, 5.0, 1.2), [(0.34, (0.22, 0.13, 0.065)), (0.50, (0.37, 0.23, 0.115)), (0.66, (0.50, 0.34, 0.18))])
base = mix(base, (0.17, 0.10, 0.05), to01(noise_node(12.0, 3.0), 0.60, 0.70))            # grumeaux sombres
base = mix(base, (0.66, 0.51, 0.31), to01(noise_node(34.0, 2.0), 0.66, 0.70))             # grains clairs
depth = N_("ShaderNodeAttribute")
depth.attribute_name = "depth"
base = mix(base, (0.62, 0.47, 0.29), to01(depth.outputs["Fac"], 0.55, 0.05))             # bords secs, plus clairs
ao = N_("ShaderNodeAmbientOcclusion")
ao.inputs["Distance"].default_value = 0.06
ao.samples = 16
base = mix((0.45, 0.40, 0.38), base, to01(ao.outputs["AO"], 0.25, 0.95))
em = N_("ShaderNodeEmission")
L(base, em.inputs["Color"])
out = N_("ShaderNodeOutputMaterial")
L(em.outputs["Emission"], out.inputs["Surface"])
img = bpy.data.images.new("CrystalOrbMud_Albedo", 1024, 1024)
tex = N_("ShaderNodeTexImage")
tex.image = img
nt.nodes.active = tex
mud.data.materials.clear()
mud.data.materials.append(mat)
scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
crystal.hide_render = True
bpy.ops.object.bake(type="EMIT", margin=6)
crystal.hide_render = False
img.filepath_raw = OUT + r"\CrystalOrbMud_Albedo.png"
img.file_format = "PNG"
img.save()

# ---------- export (retour au repère d'Unity) ----------
m = mud.data
m.calc_loop_triangles()
uv = m.uv_layers.active.data
index, V, Nn, U, T = {}, [], [], [], []
normals = [v.normal.copy() for v in m.vertices]
for lt in m.loop_triangles:
    ids = []
    for loop in lt.loops:
        vi = m.loops[loop].vertex_index
        u = (round(uv[loop].uv[0], 5), round(uv[loop].uv[1], 5))
        key = (vi, u)
        if key not in index:
            index[key] = len(V)
            co, nn = m.vertices[vi].co, normals[vi]
            V.append([round(co.x, 5), round(co.z, 5), round(co.y, 5)])
            Nn.append([round(nn.x, 4), round(nn.z, 4), round(nn.y, 4)])
            U.append(list(u))
        ids.append(index[key])
    T += [ids[0], ids[2], ids[1]]
flat = lambda rows: [x for row in rows for x in row]
json.dump({"v": flat(V), "n": flat(Nn), "uv": flat(U), "t": T}, open(ROOT + r"\Blender\Export\CrystalOrbMud.json", "w"), separators=(",", ":"))

# ---------- aperçu ----------
def preview_material(obj, image=None):
    pm = bpy.data.materials.new("Preview_" + obj.name)
    pm.use_nodes = True
    t = pm.node_tree
    bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.65
    if image:
        node = t.nodes.new("ShaderNodeTexImage")
        node.image = image
        t.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        node = t.nodes.new("ShaderNodeAttribute")
        node.attribute_name = "Col"
        t.links.new(node.outputs["Color"], bsdf.inputs["Base Color"])
        t.links.new(node.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 0.35
    obj.data.materials.clear()
    obj.data.materials.append(pm)


preview_material(mud, img)
preview_material(crystal)
for p in crystal.data.polygons:
    p.use_smooth = False
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam"))
bpy.context.collection.objects.link(cam)
cam.data.type = "ORTHO"
cam.data.ortho_scale = 1.35
cam.location = (0, -1.8, 2.2)
cam.rotation_euler = (-cam.location).to_track_quat("-Z", "Y").to_euler()
scene.camera = cam
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN"))
sun.data.energy = 2.5
sun.rotation_euler = (math.radians(35), math.radians(-30), 0)
bpy.context.collection.objects.link(sun)
scene.world = scene.world or bpy.data.worlds.new("W")
scene.world.use_nodes = True
bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs["Color"].default_value = (0.35, 0.36, 0.4, 1)
scene.render.resolution_x = scene.render.resolution_y = 600
scene.view_settings.view_transform = "Standard"
scene.render.filepath = ROOT + r"\Temp\preview\mudorb_blender.png"
bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_mainfile()
print("verts", len(V), "tris", len(T) // 3)
