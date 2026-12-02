# Pierres de la Constellation Orageuse (fusion Orbitaux + Foudre), d'après l'illustration de la carte : blocs allongés taillés
# à facettes, face avant plate et gravée, fissures, mousse. Textures cuites : couleur + masque de lueur des runes.
# Nécessite les gravures (python Blender/build_thunder_masks.py). Sortie : Assets/Resources/ThunderStones/
import bpy, bmesh, math, random, os
from mathutils import Vector, noise

ROOT = r"C:\Users\jules\My project\Aether"
OUT = ROOT + r"\Assets\Resources\ThunderStones"
os.makedirs(OUT, exist_ok=True)
for o in list(bpy.data.objects):
    bpy.data.objects.remove(o, do_unlink=True)
for m in list(bpy.data.meshes):
    bpy.data.meshes.remove(m)
for im in list(bpy.data.images):          # sinon les textures recuites seraient renommées « .001 »
    bpy.data.images.remove(im)
for mt in list(bpy.data.materials):
    bpy.data.materials.remove(mt)
bpy.ops.wm.save_as_mainfile(filepath=ROOT + r"\Blender\ThunderStones.blend")

HALF = Vector((0.62, 0.44, 0.25))     # demi-dimensions
TOP = 0.17                            # hauteur de la face gravée


def lin(c):
    return tuple((v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c)


def build(index):
    rnd = random.Random(40 + index * 13)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)
    planes = []
    for k in range(20):
        z = 1 - 2 * (k + 0.5) / 20
        a = k * 2.39996 + rnd.uniform(-0.3, 0.3)
        n = Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z + rnd.uniform(-0.2, 0.2)))
        n.z = max(-0.62, min(0.62, n.z))          # aucun pan ne doit rogner la face gravée
        n.normalize()
        support = Vector((n.x * HALF.x, n.y * HALF.y, n.z * HALF.z)).length     # rayon de l'ellipsoïde dans la direction n
        planes.append((n, support * rnd.uniform(0.80, 0.94)))
    planes.append((Vector((0, 0, 1)), TOP))
    planes.append((Vector((0, 0, -1)), 0.2))
    for v in bm.verts:
        d = v.co.normalized()
        v.co = Vector((d.x * HALF.x, d.y * HALF.y, d.z * HALF.z)) * 1.04
    # chaque pan est une vraie coupe (puis la plaie est rebouchée) : bloc toujours fermé et sans faces superposées
    for n, dist in planes:
        cut = bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=n * dist,
                                     plane_no=n, clear_outer=True, dist=0.0005)
        edges = [g for g in cut["geom_cut"] if isinstance(g, bmesh.types.BMEdge) and g.is_valid and g.is_boundary]
        if edges:
            bmesh.ops.holes_fill(bm, edges=edges, sides=0)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.004)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    open_edges = sum(1 for e in bm.edges if not e.is_manifold)
    print("pierre", index, "faces", len(bm.faces), "aretes ouvertes", open_edges)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    me = bpy.data.meshes.new("Stone%d" % index)
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = False
    ob = bpy.data.objects.new("Stone%d" % index, me)
    bpy.context.collection.objects.link(ob)
    face = me.attributes.new("face", "FLOAT", "FACE")
    for i, p in enumerate(me.polygons):
        face.data[i].value = 1.0 if (p.normal.z > 0.97 and p.center.z > TOP - 0.02) else 0.0
    return ob


def bake(ob, index):
    mask = bpy.data.images.load(ROOT + r"\Blender\thunder_masks\rune%d.png" % index, check_existing=False)
    mask.colorspace_settings.name = "Non-Color"
    # une seule teinte pour les trois (retour : « certaines pierres ne sont pas de la même couleur ») : ardoise bleutée
    base_dark, base_mid, base_light = (0.12, 0.15, 0.19), (0.27, 0.31, 0.35), (0.47, 0.50, 0.50)
    mat = bpy.data.materials.new("Bake%d" % index)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    N = nt.nodes.new
    L = nt.links.new
    tc = N("ShaderNodeTexCoord")

    def noise_node(scale, detail=4.0, distortion=0.0):
        n = N("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Distortion"].default_value = distortion
        L(tc.outputs["Object"], n.inputs["Vector"])
        return n.outputs["Fac"]

    def ramp(fac, stops):
        r = N("ShaderNodeValToRGB")
        els = r.color_ramp.elements
        while len(els) < len(stops):
            els.new(0.5)
        for e, (p, c) in zip(els, stops):
            e.position = p
            e.color = (*lin(c), 1)
        L(fac, r.inputs["Fac"])
        return r.outputs["Color"]

    def to01(sock, lo, hi):
        m = N("ShaderNodeMapRange")
        m.inputs["From Min"].default_value = lo
        m.inputs["From Max"].default_value = hi
        L(sock, m.inputs["Value"])
        return m.outputs["Result"]

    def math_node(op, a, b):
        m = N("ShaderNodeMath")
        m.operation = op
        for i, val in enumerate((a, b)):
            if isinstance(val, float):
                m.inputs[i].default_value = val
            else:
                L(val, m.inputs[i])
        return m.outputs[0]

    def mix(a, b, fac):
        m = N("ShaderNodeMix")
        m.data_type = "RGBA"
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

    color = ramp(noise_node(3.2, 6.0, 0.8), [(0.35, base_dark), (0.52, base_mid), (0.70, base_light)])
    # fissures
    vor = N("ShaderNodeTexVoronoi")
    vor.feature = "DISTANCE_TO_EDGE"
    vor.inputs["Scale"].default_value = 3.6
    warp = N("ShaderNodeVectorMath")
    warp.operation = "ADD"
    L(tc.outputs["Object"], warp.inputs[0])
    wn = N("ShaderNodeTexNoise")
    wn.inputs["Scale"].default_value = 6.0
    L(tc.outputs["Object"], wn.inputs["Vector"])
    scaled = N("ShaderNodeVectorMath")
    scaled.operation = "SCALE"
    scaled.inputs["Scale"].default_value = 0.16
    L(wn.outputs["Color"], scaled.inputs[0])
    L(scaled.outputs[0], warp.inputs[1])
    L(warp.outputs[0], vor.inputs["Vector"])
    color = mix(color, (0.07, 0.06, 0.06), to01(vor.outputs["Distance"], 0.035, 0.006))
    # arêtes claires (taille à facettes lisible de loin)
    bevel = N("ShaderNodeBevel")
    bevel.inputs["Radius"].default_value = 0.035
    bevel.samples = 8
    geo = N("ShaderNodeNewGeometry")
    dot = N("ShaderNodeVectorMath")
    dot.operation = "DOT_PRODUCT"
    L(bevel.outputs["Normal"], dot.inputs[0])
    L(geo.outputs["True Normal"], dot.inputs[1])
    color = mix(color, tuple(min(1.0, c * 1.5) for c in base_light), to01(dot.outputs["Value"], 0.995, 0.93))
    # mousse
    color = mix(color, (0.36, 0.40, 0.15), math_node("MULTIPLY", to01(noise_node(4.5, 5.0), 0.60, 0.68), 0.85))
    ao = N("ShaderNodeAmbientOcclusion")
    ao.inputs["Distance"].default_value = 0.14
    ao.samples = 16
    color = mix((0.04, 0.04, 0.05), color, to01(ao.outputs["AO"], 0.1, 0.95))

    # gravure projetée sur la face plate
    mapping = N("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (1 / 0.58, 1 / 0.58, 1)      # gravure petite, avec de la pierre tout autour
    mapping.inputs["Location"].default_value = (0.55, 0.5, 0)
    L(tc.outputs["Object"], mapping.inputs["Vector"])

    def mask_at(offset_x, offset_y):
        m2 = N("ShaderNodeMapping")
        m2.inputs["Location"].default_value = (offset_x, offset_y, 0)
        L(mapping.outputs["Vector"], m2.inputs["Vector"])
        t = N("ShaderNodeTexImage")
        t.image = mask
        t.extension = "CLIP"
        L(m2.outputs["Vector"], t.inputs["Vector"])
        return t.outputs["Color"]

    face = N("ShaderNodeAttribute")
    face.attribute_name = "face"
    sep = N("ShaderNodeRGBToBW")
    L(mask_at(0, 0), sep.inputs["Color"])
    rune = math_node("MULTIPLY", sep.outputs["Val"], face.outputs["Fac"])
    halo = rune
    for dx, dy in ((0.017, 0), (-0.017, 0), (0, 0.017), (0, -0.017), (0.012, -0.012), (-0.012, 0.012)):
        bw = N("ShaderNodeRGBToBW")
        L(mask_at(dx, dy), bw.inputs["Color"])
        halo = math_node("MAXIMUM", halo, math_node("MULTIPLY", bw.outputs["Val"], face.outputs["Fac"]))
    color = mix(color, (0.05, 0.035, 0.02), halo)            # creux de la gravure
    color = mix(color, (1.0, 0.80, 0.25), rune)              # fond doré

    em = N("ShaderNodeEmission")
    L(color, em.inputs["Color"])
    out = N("ShaderNodeOutputMaterial")
    L(em.outputs["Emission"], out.inputs["Surface"])
    albedo = bpy.data.images.new("Stone%d_Albedo" % index, 1024, 1024)
    glow = bpy.data.images.new("Stone%d_Glow" % index, 1024, 1024)
    tex = N("ShaderNodeTexImage")
    nt.nodes.active = tex
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    for img, source in ((albedo, color), (glow, rune)):
        L(source, em.inputs["Color"])
        tex.image = img
        bpy.ops.object.bake(type="EMIT", margin=8)
        img.filepath_raw = OUT + "\\" + img.name + ".png"
        img.file_format = "PNG"
        img.save()


scene = bpy.context.scene
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
stones = []
for i in range(3):
    ob = build(i)
    bpy.ops.object.select_all(action="DESELECT")   # sinon le dépliage retoucherait les pierres déjà cuites
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(50), island_margin=0.006)
    bpy.ops.object.mode_set(mode="OBJECT")
    for other in stones:
        other.hide_render = True
    bake(ob, i)
    ob.hide_render = True
    stones.append(ob)

bpy.ops.object.select_all(action="DESELECT")
for ob in stones:
    ob.hide_render = False
    ob.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT + r"\Stones.fbx", use_selection=True, object_types={"MESH"},
                         axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_UNITS", mesh_smooth_type="FACE", add_leaf_bones=False)
for i, ob in enumerate(stones):
    ob.location.x = (i - 1) * 1.5
bpy.ops.wm.save_mainfile()
print([(o.name, len(o.data.polygons), round(o.dimensions.x, 2), round(o.dimensions.y, 2), round(o.dimensions.z, 2)) for o in stones])
