"""Kit HQ des décors de cartes (2026-12-19) - remplace les pièces low-poly à couleurs plates de map_kit.py.

Retour utilisateur : « les modèles 3D sont bien trop simples ». Méthode (compétences blender-skills : texture-baking, pbr-materials) :
  1. HAUTE définition : formes biseautées, subdivisées, déformées par du bruit (usure, éclats, ondulations) ;
  2. version JEU : décimation (budget triangles), UV dépliés ;
  3. cuisson haute -> basse : normal map + AO + courbure ;
  4. couleur PEINTE stylisée construite sur ces cartes (arêtes claires, creux sombres, mousse sur le dessus) puis cuite en albedo.
Convention : pièce posée sur z = 0, origine au centre, Z vers le haut (Blender). Unités : mètres.
"""
import bpy, bmesh, math, random
from mathutils import Vector, noise

TEX_RES = 1024


def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.textures):
        for d in list(coll):
            if d.users == 0:
                coll.remove(d)


def _tex(name, kind, **kw):
    t = bpy.data.textures.get(name) or bpy.data.textures.new(name, kind)
    for k, v in kw.items():
        setattr(t, k, v)
    return t


def stone_high(name, size, loc=(0, 0, 0), rot_z=0.0, seed=0, bevel=0.035, chip=0.018, wobble=0.012, sink=0.0, subdiv=4):
    """Bloc de pierre usée en HAUTE définition (box biseautée + subdivision + 2 déplacements : ondulation douce et éclats)."""
    bpy.ops.mesh.primitive_cube_add(size=1.0)
    o = bpy.context.active_object
    o.name = name
    o.scale = (size[0], size[1], size[2])
    bpy.ops.object.transform_apply(scale=True)
    o.location = (loc[0], loc[1], loc[2] + size[2] * 0.5 - sink)
    o.rotation_euler = (0, 0, rot_z)
    m = o.modifiers.new("bevel", 'BEVEL'); m.width = bevel; m.segments = 3; m.limit_method = 'NONE'
    m = o.modifiers.new("sub", 'SUBSURF'); m.levels = subdiv; m.render_levels = subdiv; m.subdivision_type = 'SIMPLE'
    # ondulation douce (surface pas plane, coins irréguliers)
    t1 = _tex("hq_wobble_%d" % seed, 'CLOUDS', noise_scale=0.35, noise_depth=2)
    m = o.modifiers.new("wobble", 'DISPLACE'); m.texture = t1; m.strength = wobble; m.mid_level = 0.5
    m.texture_coords = 'OBJECT'
    # éclats / fissures (voronoi « crackle » : arêtes vives creusées)
    t2 = _tex("hq_chip_%d" % seed, 'VORONOI', distance_metric='DISTANCE', noise_scale=0.09, color_mode='INTENSITY')
    t2.weight_1, t2.weight_2 = -1.0, 1.0
    m = o.modifiers.new("chip", 'DISPLACE'); m.texture = t2; m.strength = chip; m.mid_level = 1.0
    m.texture_coords = 'OBJECT'
    # empty de décalage du bruit par pierre (sinon toutes les pierres ont les mêmes éclats)
    off = bpy.data.objects.new(name + "_noise", None)
    bpy.context.scene.collection.objects.link(off)
    r = random.Random(seed)
    off.location = (r.uniform(-50, 50), r.uniform(-50, 50), r.uniform(-50, 50))
    for mm in o.modifiers:
        if mm.type == 'DISPLACE':
            mm.texture_coords_object = off
    return o


def apply_all(o):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    for m in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)


def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    o = bpy.context.active_object
    o.name = name
    # origine au centre du monde (0, 0, 0) : sinon l'objet joint garde l'origine de la 1re pièce et Unity le décale
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return o


def make_low(high, name, ratio):
    """Version jeu : copie décimée de la haute définition (même silhouette), UV dépliés."""
    low = high.copy()
    low.data = high.data.copy()
    low.name = name
    low.data.name = name
    bpy.context.scene.collection.objects.link(low)
    m = low.modifiers.new("dec", 'DECIMATE'); m.ratio = ratio; m.use_collapse_triangulate = True
    apply_all(low)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(55), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')
    for p in low.data.polygons:
        p.use_smooth = True
    return low


def tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def slab_high(name, rx, ry, h, loc=(0, 0, 0), rot_z=0.0, seed=0, nverts=8, irr=0.22, bevel=0.03,
              chip=0.02, wobble=0.014, sink=0.0, subdiv=4, depth=7):
    """Dalle de contour IRRÉGULIER (polygone à nverts sommets autour d'une ellipse rx x ry), extrudée sur h,
    puis même traitement que stone_high (biseau, subdivision, ondulation, éclats)."""
    r = random.Random(seed)
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    vs = []
    for i in range(nverts):
        aj = 0.3 if nverts > 4 else 0.03   # 4 sommets = dalle taillée : angles quasi droits
        a = (i + r.uniform(-aj, aj)) / nverts * math.tau
        k = 1.0 + r.uniform(-irr, irr)
        vs.append(bm.verts.new((math.cos(a) * rx * k, math.sin(a) * ry * k, -h * 0.5)))
    f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [e for e in ext['geom'] if isinstance(e, bmesh.types.BMVert)]:
        v.co.z += h
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    bpy.context.view_layer.objects.active = o
    o.location = (loc[0], loc[1], loc[2] + h * 0.5 - sink)
    o.rotation_euler = (0, 0, rot_z)
    # triangule les n-gones pour une subdivision propre
    m = o.modifiers.new("tri", 'TRIANGULATE'); m.min_vertices = 5
    m = o.modifiers.new("bevel", 'BEVEL'); m.width = bevel; m.segments = 3; m.limit_method = 'ANGLE'
    m = o.modifiers.new("remesh", 'REMESH'); m.mode = 'SMOOTH'; m.octree_depth = depth; m.use_smooth_shade = True
    m.scale = 0.99
    t1 = _tex("hq_wobble_%d" % seed, 'CLOUDS', noise_scale=0.35, noise_depth=2)
    m = o.modifiers.new("wobble", 'DISPLACE'); m.texture = t1; m.strength = wobble; m.mid_level = 0.5; m.texture_coords = 'OBJECT'
    t2 = _tex("hq_chip_%d" % seed, 'VORONOI', distance_metric='DISTANCE', noise_scale=0.09, color_mode='INTENSITY')
    t2.weight_1, t2.weight_2 = -1.0, 1.0
    m = o.modifiers.new("chip", 'DISPLACE'); m.texture = t2; m.strength = chip; m.mid_level = 1.0; m.texture_coords = 'OBJECT'
    off = bpy.data.objects.new(name + "_noise", None)
    bpy.context.scene.collection.objects.link(off)
    off.location = (r.uniform(-50, 50), r.uniform(-50, 50), r.uniform(-50, 50))
    for mm in o.modifiers:
        if mm.type == 'DISPLACE':
            mm.texture_coords_object = off
    return o


# ---------------------------------------------------------------------------------------------
# Peinture stylisée + cuisson (validé sur l'essai des dalles, 2026-12-19)
# palette : dict  stone=[3 tons sombre->clair], edge=(couleur des arêtes), moss=[2 tons] ou None,
#                 moss_amount (0 = aucune, 1 = beaucoup), emit=(couleur, force) optionnel pour veines lumineuses
# ---------------------------------------------------------------------------------------------
def painted_mat(name, pal):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial'); em = N.new('ShaderNodeEmission')
    L.new(em.outputs[0], out.inputs['Surface'])
    tc = N.new('ShaderNodeTexCoord')
    nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = pal.get('noise', 2.2); nz.inputs['Detail'].default_value = 3
    L.new(tc.outputs['Object'], nz.inputs['Vector'])
    ramp = N.new('ShaderNodeValToRGB'); cr = ramp.color_ramp; cr.interpolation = 'CONSTANT'
    s = pal['stone']
    cr.elements[0].color = (*s[0], 1); cr.elements[1].position = 0.42; cr.elements[1].color = (*s[1], 1)
    cr.elements.new(0.60).color = (*s[2], 1)
    L.new(nz.outputs['Fac'], ramp.inputs[0])
    geo = N.new('ShaderNodeNewGeometry')
    pm = N.new('ShaderNodeMapRange'); pm.inputs[1].default_value = 0.505; pm.inputs[2].default_value = 0.545
    L.new(geo.outputs['Pointiness'], pm.inputs[0])
    edge = N.new('ShaderNodeMix'); edge.data_type = 'RGBA'; edge.blend_type = 'SCREEN'
    L.new(pm.outputs[0], edge.inputs['Factor']); L.new(ramp.outputs[0], edge.inputs[6])
    edge.inputs[7].default_value = (*pal['edge'], 1)
    ao = N.new('ShaderNodeAmbientOcclusion'); ao.samples = 16; ao.inputs['Distance'].default_value = 0.12
    am = N.new('ShaderNodeMapRange'); am.inputs[1].default_value = 0.2; am.inputs[2].default_value = 1.0
    am.inputs[3].default_value = 0.25; am.inputs[4].default_value = 1.0
    L.new(ao.outputs['AO'], am.inputs[0])
    dark = N.new('ShaderNodeMix'); dark.data_type = 'RGBA'; dark.blend_type = 'MULTIPLY'; dark.inputs['Factor'].default_value = 1
    L.new(edge.outputs[2], dark.inputs[6])
    comb = N.new('ShaderNodeCombineColor'); [L.new(am.outputs[0], comb.inputs[i]) for i in range(3)]
    L.new(comb.outputs[0], dark.inputs[7])
    col = dark.outputs[2]
    if pal.get('moss'):
        # mousse en taches : bruit large, plus fréquente dans les creux et sur le dessus
        mn = N.new('ShaderNodeTexNoise'); mn.inputs['Scale'].default_value = 3.0; mn.inputs['Detail'].default_value = 5
        mn.inputs['Roughness'].default_value = 0.65
        L.new(tc.outputs['Object'], mn.inputs['Vector'])
        inv = N.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1.0
        L.new(ao.outputs['AO'], inv.inputs[1])
        up = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], up.inputs[0])
        upm = N.new('ShaderNodeMath'); upm.operation = 'MULTIPLY'; upm.inputs[1].default_value = 0.15
        L.new(up.outputs['Z'], upm.inputs[0])
        a1 = N.new('ShaderNodeMath'); a1.operation = 'ADD'; L.new(inv.outputs[0], a1.inputs[0]); L.new(mn.outputs['Fac'], a1.inputs[1])
        a2 = N.new('ShaderNodeMath'); a2.operation = 'ADD'; L.new(a1.outputs[0], a2.inputs[0]); L.new(upm.outputs[0], a2.inputs[1])
        lo = 0.98 - 0.22 * pal.get('moss_amount', 0.5)
        mr = N.new('ShaderNodeMapRange'); mr.inputs[1].default_value = lo; mr.inputs[2].default_value = lo + 0.04
        L.new(a2.outputs[0], mr.inputs[0])
        moss = N.new('ShaderNodeMix'); moss.data_type = 'RGBA'
        L.new(mr.outputs[0], moss.inputs['Factor']); L.new(col, moss.inputs[6])
        mcol = N.new('ShaderNodeMix'); mcol.data_type = 'RGBA'
        mv = N.new('ShaderNodeTexNoise'); mv.inputs['Scale'].default_value = 14
        L.new(tc.outputs['Object'], mv.inputs['Vector']); L.new(mv.outputs['Fac'], mcol.inputs['Factor'])
        mcol.inputs[6].default_value = (*pal['moss'][0], 1); mcol.inputs[7].default_value = (*pal['moss'][1], 1)
        L.new(mcol.outputs[2], moss.inputs[7])
        col = moss.outputs[2]
    L.new(col, em.inputs['Color'])
    return m


def setup_cycles(samples=16):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    try:
        pr = bpy.context.preferences.addons['cycles'].preferences
        pr.compute_device_type = 'OPTIX'; pr.get_devices()
        for d in pr.devices:
            d.use = True
        sc.cycles.device = 'GPU'
    except Exception as e:
        print("GPU off:", e)
    sc.cycles.samples = samples


def cut_below_ground(o, z=0.002):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, z), plane_no=(0, 0, 1), clear_inner=True)
    bm.to_mesh(o.data); bm.free()


def bake_piece(high, name, out_dir, ratio=0.012, res=TEX_RES, uv_top=1.0):
    """high (matériau peint déjà posé) -> objet jeu `name` avec albedo + normal cuites dans out_dir/<name>_albedo|normal.png.
    Un sol temporaire est présent pendant la cuisson : l'AO assombrit la base (ombre de contact peinte)."""
    import os
    sc = bpy.context.scene
    bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0)); ground = bpy.context.active_object
    low = make_low(high, name, ratio)
    if uv_top < 1.0:   # réserve une bande en haut de la texture (brins d'herbe des rochers)
        for l in low.data.uv_layers.active.data:
            l.uv.y *= uv_top
    img_c = bpy.data.images.new(name + "_albedo", res, res)
    img_n = bpy.data.images.new(name + "_normal", res, res); img_n.colorspace_settings.name = 'Non-Color'
    lm = bpy.data.materials.new(name); lm.use_nodes = True
    low.data.materials.clear(); low.data.materials.append(lm)
    nt = lm.node_tree; tn = nt.nodes.new('ShaderNodeTexImage')
    for kind, img in (('EMIT', img_c), ('NORMAL', img_n)):
        tn.image = img; nt.nodes.active = tn
        bpy.ops.object.select_all(action='DESELECT')
        high.select_set(True); low.select_set(True); bpy.context.view_layer.objects.active = low
        b = sc.render.bake
        b.use_selected_to_active = True; b.cage_extrusion = 0.03; b.max_ray_distance = 0.08; b.margin = 8
        bpy.ops.object.bake(type=kind)
        img.filepath_raw = os.path.join(out_dir, img.name + ".png"); img.file_format = 'PNG'; img.save()
    bpy.data.objects.remove(ground, do_unlink=True)
    # matériau d'aperçu = ce que fera Unity (albedo + normal map)
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    tn.image = img_c; nt.links.new(tn.outputs['Color'], bsdf.inputs['Base Color'])
    t2 = nt.nodes.new('ShaderNodeTexImage'); t2.image = img_n
    nm = nt.nodes.new('ShaderNodeNormalMap'); nt.links.new(t2.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], bsdf.inputs['Normal'])
    bsdf.inputs['Roughness'].default_value = 0.9
    high.hide_render = True; high.hide_set(True)
    return low


def flat_mat(name, color, color2=None, spots=None, edge=0.25):
    """Matériau peint « à plat » pour les petites pièces (pétales, feuilles, champignons) : couleur (+ variation),
    taches optionnelles (spots=(couleur, échelle)), arêtes éclaircies, creux assombris par l'AO."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N = nt.nodes; L = nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial'); em = N.new('ShaderNodeEmission'); L.new(em.outputs[0], out.inputs['Surface'])
    tc = N.new('ShaderNodeTexCoord')
    base = N.new('ShaderNodeMix'); base.data_type = 'RGBA'
    nz = N.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 6; L.new(tc.outputs['Object'], nz.inputs['Vector'])
    L.new(nz.outputs['Fac'], base.inputs['Factor'])
    base.inputs[6].default_value = (*color, 1); base.inputs[7].default_value = (*(color2 or color), 1)
    col = base.outputs[2]
    if spots:
        vo = N.new('ShaderNodeTexVoronoi'); vo.inputs['Scale'].default_value = spots[1]; L.new(tc.outputs['Object'], vo.inputs['Vector'])
        sr = N.new('ShaderNodeMapRange'); sr.inputs[1].default_value = 0.16; sr.inputs[2].default_value = 0.12
        L.new(vo.outputs['Distance'], sr.inputs[0])
        sm = N.new('ShaderNodeMix'); sm.data_type = 'RGBA'; L.new(sr.outputs[0], sm.inputs['Factor'])
        L.new(col, sm.inputs[6]); sm.inputs[7].default_value = (*spots[0], 1); col = sm.outputs[2]
    geo = N.new('ShaderNodeNewGeometry')
    pm = N.new('ShaderNodeMapRange'); pm.inputs[1].default_value = 0.5; pm.inputs[2].default_value = 0.56
    pm.inputs[4].default_value = edge; L.new(geo.outputs['Pointiness'], pm.inputs[0])
    lt = N.new('ShaderNodeMix'); lt.data_type = 'RGBA'; lt.blend_type = 'SCREEN'
    L.new(pm.outputs[0], lt.inputs['Factor']); L.new(col, lt.inputs[6]); lt.inputs[7].default_value = (1, 1, 0.9, 1)
    ao = N.new('ShaderNodeAmbientOcclusion'); ao.samples = 16; ao.inputs['Distance'].default_value = 0.05
    am = N.new('ShaderNodeMapRange'); am.inputs[1].default_value = 0.2; am.inputs[3].default_value = 0.3
    L.new(ao.outputs['AO'], am.inputs[0])
    comb = N.new('ShaderNodeCombineColor'); [L.new(am.outputs[0], comb.inputs[i]) for i in range(3)]
    dk = N.new('ShaderNodeMix'); dk.data_type = 'RGBA'; dk.blend_type = 'MULTIPLY'; dk.inputs['Factor'].default_value = 1
    L.new(lt.outputs[2], dk.inputs[6]); L.new(comb.outputs[0], dk.inputs[7])
    L.new(dk.outputs[2], em.inputs['Color'])
    return m


def blob(name, size, loc, rot=(0, 0, 0), mat=None, segs=(16, 8)):
    """Ellipsoïde (pétale, feuille, galet, chapeau) : size = demi-axes x, y, z."""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs[0], ring_count=segs[1], radius=1.0)
    o = bpy.context.active_object; o.name = name
    o.scale = size; o.location = loc; o.rotation_euler = rot
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if mat:
        o.data.materials.append(mat)
    return o


def cyl(name, r, h, loc, mat=None, verts=12):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=h, location=(loc[0], loc[1], loc[2] + h * 0.5))
    o = bpy.context.active_object; o.name = name
    if mat:
        o.data.materials.append(mat)
    return o


def export_piece(low, out_dir):
    """FBX du seul objet jeu (origine au centre, posé sur z=0), mêmes réglages que map_kit.export_all."""
    import os
    bpy.ops.object.select_all(action='DESELECT')
    low.hide_set(False); low.select_set(True); bpy.context.view_layer.objects.active = low
    bpy.ops.export_scene.fbx(filepath=os.path.join(out_dir, low.name + ".fbx"), use_selection=True, object_types={'MESH'},
                             mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
