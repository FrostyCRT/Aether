# Diorama de la page Accueil (carrousel de difficulté) - boîte à outils Blender (2026-12-02).
# Style visé : plaques d'arène de jeu mobile (socle sombre, formes épaisses et arrondies, feuillages en masses d'écailles,
# lumières chaudes). Tout est construit par code ; les scènes (jour / crépuscule / nuit) importent ce module.
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, noise

OUT_DIR = r'C:\Users\jules\My project\Aether\Blender\diorama'

# ---------------------------------------------------------------------------------------------------------------- utilitaires
def reset_scene():
    # on vide tout ce qui appartient au diorama (objets de TOUTES les scènes sauf ceux importés « ENEMY_ »)
    for o in list(bpy.data.objects):
        if not o.name.startswith('ENEMY_'):
            bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        if not c.name.startswith('ENEMY_'):
            bpy.data.collections.remove(c)
    for blocks in (bpy.data.meshes, bpy.data.materials, bpy.data.curves, bpy.data.lights, bpy.data.cameras):
        for b in list(blocks):
            if b.users == 0:
                blocks.remove(b)
    for blocks in (bpy.data.meshes, bpy.data.materials, bpy.data.curves, bpy.data.lights, bpy.data.cameras, bpy.data.images):
        for b in list(blocks):
            if b.users == 0:
                blocks.remove(b)


def link(obj, coll):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    coll.objects.link(obj)


def new_obj(name, mesh, coll, loc=(0, 0, 0)):
    o = bpy.data.objects.new(name, mesh)
    coll.objects.link(o)
    o.location = loc
    return o


def smooth(obj, angle=40):
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.selected_objects:
        o.select_set(False)
    obj.select_set(True)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(angle))


def apply_modifiers(obj):
    bpy.context.view_layer.objects.active = obj
    for o in bpy.context.selected_objects:
        o.select_set(False)
    obj.select_set(True)
    for m in list(obj.modifiers):
        try:
            bpy.ops.object.modifier_apply(modifier=m.name)
        except Exception as e:
            print('modifier', m.name, e)


# ---------------------------------------------------------------------------------------------------------------- matériaux
def _principled(nt):
    return next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')


def make_mat(name, color, rough=0.55, spec=0.35, sss=0.0, bevel=0.0, coat=0.0):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial')
    bsdf = nt.nodes.new('ShaderNodeBsdfPrincipled')
    nt.links.new(bsdf.outputs['BSDF'], out.inputs['Surface'])
    bsdf.inputs['Base Color'].default_value = (*color, 1)
    bsdf.inputs['Roughness'].default_value = rough
    bsdf.inputs['Specular IOR Level'].default_value = spec
    if 'Subsurface Weight' in bsdf.inputs:
        bsdf.inputs['Subsurface Weight'].default_value = sss
        bsdf.inputs['Subsurface Radius'].default_value = (0.6, 0.5, 0.3)
    if coat and 'Coat Weight' in bsdf.inputs:
        bsdf.inputs['Coat Weight'].default_value = coat
        bsdf.inputs['Coat Roughness'].default_value = 0.35
    if bevel > 0:
        b = nt.nodes.new('ShaderNodeBevel')
        b.inputs['Radius'].default_value = bevel
        b.samples = 6
        nt.links.new(b.outputs['Normal'], bsdf.inputs['Normal'])
    return m


def ramp_mat(name, stops, scale=4.0, rough=0.6, detail=6.0, bevel=0.0, mapping='OBJECT', sss=0.0, spec=0.3):
    """Matériau dont la couleur vient d'un bruit passé dans un dégradé (stops = [(pos, (r,g,b)), ...])."""
    m = make_mat(name, stops[0][1], rough=rough, spec=spec, sss=sss, bevel=bevel)
    nt = m.node_tree
    bsdf = _principled(nt)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    nz = nt.nodes.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = scale
    nz.inputs['Detail'].default_value = detail
    cr = nt.nodes.new('ShaderNodeValToRGB')
    els = cr.color_ramp.elements
    while len(els) < len(stops):
        els.new(0.5)
    for e, (p, c) in zip(els, stops):
        e.position = p
        e.color = (*c, 1)
    nt.links.new(tc.outputs['Object'], nz.inputs['Vector'])
    nt.links.new(nz.outputs['Fac'], cr.inputs['Fac'])
    nt.links.new(cr.outputs['Color'], bsdf.inputs['Base Color'])
    return m


def bark_mat(name):
    m = make_mat(name, (0.3, 0.17, 0.08), rough=0.85, spec=0.2)
    nt = m.node_tree
    bsdf = _principled(nt)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = (5.0, 5.0, 1.1)     # veines verticales
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    nz = nt.nodes.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = 3.0
    nz.inputs['Detail'].default_value = 8
    nt.links.new(mp.outputs['Vector'], nz.inputs['Vector'])
    cr = nt.nodes.new('ShaderNodeValToRGB')
    cr.color_ramp.elements[0].position = 0.35
    cr.color_ramp.elements[0].color = (0.13, 0.065, 0.03, 1)
    cr.color_ramp.elements[1].position = 0.7
    cr.color_ramp.elements[1].color = (0.36, 0.20, 0.09, 1)
    nt.links.new(nz.outputs['Fac'], cr.inputs['Fac'])
    nt.links.new(cr.outputs['Color'], bsdf.inputs['Base Color'])
    bp = nt.nodes.new('ShaderNodeBump')
    bp.inputs['Strength'].default_value = 0.8
    bp.inputs['Distance'].default_value = 0.06
    nt.links.new(nz.outputs['Fac'], bp.inputs['Height'])
    nt.links.new(bp.outputs['Normal'], bsdf.inputs['Normal'])
    return m


def vcol_mat(name, rough=0.5, spec=0.3, sss=0.15, attr='Col', bevel=0.0, boost=1.0):
    m = make_mat(name, (0.5, 0.5, 0.5), rough=rough, spec=spec, sss=sss, bevel=bevel)
    nt = m.node_tree
    bsdf = _principled(nt)
    at = nt.nodes.new('ShaderNodeAttribute')
    at.attribute_name = attr
    nt.links.new(at.outputs['Color'], bsdf.inputs['Base Color'])
    return m


def moss_rock_mat(name, rock_a, rock_b, moss_a, moss_b, moss_start=0.55, scale=3.0):
    m = make_mat(name, rock_a, rough=0.78, spec=0.25, bevel=0.035)
    nt = m.node_tree
    bsdf = _principled(nt)
    geo = nt.nodes.new('ShaderNodeNewGeometry')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    nt.links.new(geo.outputs['Normal'], sep.inputs['Vector'])
    nz = nt.nodes.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = scale
    nz.inputs['Detail'].default_value = 7
    tc = nt.nodes.new('ShaderNodeTexCoord')
    nt.links.new(tc.outputs['Object'], nz.inputs['Vector'])
    # pierre : bruit -> deux gris
    cr1 = nt.nodes.new('ShaderNodeValToRGB')
    cr1.color_ramp.elements[0].color = (*rock_a, 1)
    cr1.color_ramp.elements[1].color = (*rock_b, 1)
    nt.links.new(nz.outputs['Fac'], cr1.inputs['Fac'])
    # mousse : bruit -> deux verts
    cr2 = nt.nodes.new('ShaderNodeValToRGB')
    cr2.color_ramp.elements[0].color = (*moss_a, 1)
    cr2.color_ramp.elements[1].color = (*moss_b, 1)
    nt.links.new(nz.outputs['Fac'], cr2.inputs['Fac'])
    # masque de mousse : normale vers le haut + bruit
    add = nt.nodes.new('ShaderNodeMath')
    add.operation = 'ADD'
    nt.links.new(sep.outputs['Z'], add.inputs[0])
    mul = nt.nodes.new('ShaderNodeMath')
    mul.operation = 'MULTIPLY'
    mul.inputs[1].default_value = 0.35
    nt.links.new(nz.outputs['Fac'], mul.inputs[0])
    nt.links.new(mul.outputs['Value'], add.inputs[1])
    mask = nt.nodes.new('ShaderNodeMapRange')
    mask.inputs['From Min'].default_value = moss_start
    mask.inputs['From Max'].default_value = moss_start + 0.22
    nt.links.new(add.outputs['Value'], mask.inputs['Value'])
    mix = nt.nodes.new('ShaderNodeMix')
    mix.data_type = 'RGBA'
    nt.links.new(mask.outputs['Result'], mix.inputs['Factor'])
    nt.links.new(cr1.outputs['Color'], mix.inputs['A'])
    nt.links.new(cr2.outputs['Color'], mix.inputs['B'])
    nt.links.new(mix.outputs['Result'], bsdf.inputs['Base Color'])
    return m


# ---------------------------------------------------------------------------------------------------------------- formes de base
def rounded_box(name, size, loc, coll, mat, bevel=0.15, seg=4, angle=35):
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= size[0]
        v.co.y *= size[1]
        v.co.z *= size[2]
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll, loc)
    o.data.materials.append(mat)
    bv = o.modifiers.new('Bevel', 'BEVEL')
    bv.width = bevel
    bv.segments = seg
    bv.limit_method = 'ANGLE'
    bv.angle_limit = math.radians(angle)
    apply_modifiers(o)
    smooth(o, 50)
    return o


def rounded_slab(name, size, loc, coll, mat, corner=0.5, bevel=0.12, seg=4):
    """Dalle à coins arrondis en plan (vue de dessus) et arêtes biseautées."""
    w, d, h = size
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    pts = []
    n = 10
    for cx, cy, a0 in ((w / 2 - corner, d / 2 - corner, 0), (-w / 2 + corner, d / 2 - corner, 90),
                       (-w / 2 + corner, -d / 2 + corner, 180), (w / 2 - corner, -d / 2 + corner, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + corner * math.cos(a), cy + corner * math.sin(a)))
    bot = [bm.verts.new((x, y, 0)) for x, y in pts]
    top = [bm.verts.new((x, y, h)) for x, y in pts]
    k = len(pts)
    for i in range(k):
        bm.faces.new((bot[i], bot[(i + 1) % k], top[(i + 1) % k], top[i]))
    bm.faces.new(top)
    bm.faces.new(bot[::-1])
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll, loc)
    o.data.materials.append(mat)
    bv = o.modifiers.new('Bevel', 'BEVEL')
    bv.width = bevel
    bv.segments = seg
    bv.limit_method = 'ANGLE'
    bv.angle_limit = math.radians(40)
    apply_modifiers(o)
    smooth(o, 50)
    return o


# ---------------------------------------------------------------------------------------------------------------- socle
def build_plaque(coll, W=8.6, D=6.6):
    mats = {
        'base': make_mat('M_PlaqueBase', (0.035, 0.045, 0.105), rough=0.42, spec=0.55, bevel=0.03, coat=0.3),
        'lip': make_mat('M_PlaqueLip', (0.085, 0.105, 0.21), rough=0.38, spec=0.6, bevel=0.03, coat=0.35),
        'soil': ramp_mat('M_Soil', [(0.35, (0.23, 0.13, 0.06)), (0.65, (0.34, 0.2, 0.09))], scale=7, rough=0.9),
    }
    objs = []
    # embase sombre (deux étages, comme les plaques d'arène)
    objs.append(rounded_slab('Plaque_Base', (W + 0.5, D + 0.5, 0.7), (0, 0, 0), coll, mats['base'], corner=0.62, bevel=0.17))
    objs.append(rounded_slab('Plaque_Lip', (W, D, 0.42), (0, 0, 0.62), coll, mats['lip'], corner=0.5, bevel=0.1))
    # cuvette : on creuse le dessus de la lèvre avec une dalle de terre plus petite posée dedans
    inner = (W - 0.62, D - 0.62)
    objs.append(rounded_slab('Plaque_Soil', (inner[0], inner[1], 0.34), (0, 0, 0.74), coll, mats['soil'], corner=0.4, bevel=0.06))
    return mats, inner


# ---------------------------------------------------------------------------------------------------------------- sol herbeux
def build_grass_top(coll, inner, z, stops=None, name='M_Grass'):
    mat = ramp_mat(name, stops or [(0.30, (0.10, 0.38, 0.035)), (0.55, (0.20, 0.56, 0.06)), (0.8, (0.38, 0.72, 0.09))],
                   scale=3.2, rough=0.8, detail=5, sss=0.2)
    o = rounded_slab('Terrain_Grass', (inner[0] - 0.1, inner[1] - 0.1, 0.16), (0, 0, z), coll, mat, corner=0.38, bevel=0.07)
    return o, mat


def build_curb(coll, inner, z, rng, mat):
    """Bordure de pierres taillées tout autour de la prairie (comme les murets des plaques d'arène)."""
    objs = []
    W, D = inner
    def row(x0, y0, x1, y1, thick=0.5, height=0.26):
        L = math.hypot(x1 - x0, y1 - y0)
        a = math.atan2(y1 - y0, x1 - x0)
        t = 0.0
        while t < L - 0.1:
            seg = min(rng.uniform(0.7, 1.15), L - t)
            cx = x0 + (x1 - x0) * (t + seg / 2) / L
            cy = y0 + (y1 - y0) * (t + seg / 2) / L
            h = height + rng.uniform(-0.03, 0.05)
            o = rounded_box('Curb', (seg - 0.04, thick, h), (cx, cy, z + h / 2), coll, mat, bevel=0.07, seg=3)
            o.rotation_euler[2] = a
            objs.append(o)
            t += seg
    hx, hy = W / 2 - 0.34, D / 2 - 0.34
    row(-hx, -hy, hx, -hy)            # devant
    row(-hx, hy * 0.2, -hx, -hy, 0.5)  # gauche
    row(hx, hy * 0.2, hx, -hy, 0.5)    # droite
    return objs


# ---------------------------------------------------------------------------------------------------------------- allée de dalles
def build_path(coll, rng, mat, y0=-2.2, y1=1.6, x=0.0, z=0.0):
    objs = []
    y = y0
    while y < y1:
        w = rng.uniform(0.95, 1.25)
        d = rng.uniform(0.62, 0.82)
        o = rounded_box('PathStone', (w, d, 0.12), (x + rng.uniform(-0.12, 0.12), y, z + 0.06), coll, mat, bevel=0.045, seg=3)
        o.rotation_euler[2] = math.radians(rng.uniform(-7, 7))
        objs.append(o)
        y += d + 0.07
    return objs


# ---------------------------------------------------------------------------------------------------------------- arbre
LEAF_PALETTE = {'dark': (0.035, 0.20, 0.02), 'mid': (0.15, 0.46, 0.035), 'light': (0.46, 0.74, 0.07)}


def _leaf_color(rng, up, tone):
    """up = 0 (dessous) .. 1 (dessus). Vert-jaune lumineux en haut, vert profond en bas."""
    t = max(0.0, min(1.0, 0.25 + 0.6 * up + rng.uniform(-0.18, 0.18) + tone))
    dark, mid, light = LEAF_PALETTE['dark'], LEAF_PALETTE['mid'], LEAF_PALETTE['light']
    if t < 0.5:
        k = t / 0.5
        a, b = dark, mid
    else:
        k = (t - 0.5) / 0.5
        a, b = mid, light
    return tuple(a[i] + (b[i] - a[i]) * k for i in range(3))


def add_leaf_clump(bm, center, R, rng, count, leaf=0.36, squash=0.85, tone=0.0, tilt=28.0, lobes=0.12, layer=None):
    col = layer
    pts = []
    ga = math.pi * (3 - math.sqrt(5))
    for i in range(count):
        z = 1 - 2 * (i + 0.5) / count
        r = math.sqrt(max(0.0, 1 - z * z))
        th = ga * i
        n = Vector((r * math.cos(th), r * math.sin(th), z))
        pts.append(n)
    for n in pts:
        # forme du feuillage : boursouflures + base légèrement aplatie
        bump = noise.noise(n * 1.9 + center * 0.3) * lobes
        rad = R * (1 + bump + rng.uniform(-0.05, 0.05))
        if n.z < -0.2:
            rad *= 1.0 + n.z * 0.18
        P = center + Vector((n.x * rad, n.y * rad, n.z * rad * squash))
        N = Vector((n.x, n.y, n.z / max(squash, 0.2))).normalized()
        A = (Vector((0, 0, 1)) - N * N.z)
        if A.length < 1e-4:
            A = Vector((1, 0, 0))
        A.normalize()
        B = N.cross(A).normalized()
        ang = math.radians(rng.uniform(-50, 50))
        A2 = (A * math.cos(ang) + B * math.sin(ang)).normalized()
        B2 = N.cross(A2).normalized()
        tl = math.radians(tilt + rng.uniform(-10, 12))
        # le bord bas se soulève : on bascule le plan autour de B2
        N2 = (N * math.cos(tl) - A2 * math.sin(tl)).normalized()
        A3 = (A2 * math.cos(tl) + N * math.sin(tl)).normalized()
        s = leaf * rng.uniform(0.8, 1.25)
        a_, b_ = 0.55 * s, 0.46 * s
        ring = []
        k = 7
        for j in range(k):
            t = 2 * math.pi * j / k
            ring.append(P + A3 * (a_ * math.cos(t)) + B2 * (b_ * math.sin(t)) - N2 * (0.0))
        tip = P + N2 * (0.05 * s) + A3 * (0.1 * s)
        vs = [bm.verts.new(v) for v in ring] + [bm.verts.new(tip)]
        c = _leaf_color(rng, 0.5 + 0.5 * n.z, tone)
        for j in range(k):
            f = bm.faces.new((vs[j], vs[(j + 1) % k], vs[k]))
            for l in f.loops:
                l[col] = (*c, 1.0)


def build_tree(coll, loc, rng, scale=1.0, clumps=None, lean=0.0, palette=None, core=(0.03, 0.14, 0.015)):
    me_t = bpy.data.meshes.new('Tree_Trunk')
    bm = bmesh.new()
    bark = bark_mat('M_Bark')
    # tronc : anneaux le long d'une courbe légèrement sinueuse, base évasée en racines
    H = 3.0
    rings = 22
    ringv = []
    for i in range(rings + 1):
        h = (i / rings) ** 1.55
        cx = math.sin(h * 2.2) * 0.22 * lean + h * 0.15 * lean
        cy = math.cos(h * 1.7) * 0.10
        base_r = 0.46 * (1 - 0.42 * h)
        flare = 1 + 0.75 * math.exp(-h * 8)
        ring = []
        m = 20
        for j in range(m):
            th = 2 * math.pi * j / m
            lobe = 1 + 0.2 * math.cos(5 * th + 0.5) * math.exp(-h * 4.5)
            r = base_r * flare * lobe
            ring.append(bm.verts.new((cx + math.cos(th) * r, cy + math.sin(th) * r, h * H)))
        ringv.append(ring)
    for i in range(rings):
        for j in range(20):
            bm.faces.new((ringv[i][j], ringv[i][(j + 1) % 20], ringv[i + 1][(j + 1) % 20], ringv[i + 1][j]))
    bm.faces.new(ringv[0][::-1])
    top_c = Vector((math.sin(2.2) * 0.22 * lean + 0.15 * lean, math.cos(1.7) * 0.10, H))
    bm.to_mesh(me_t)
    bm.free()
    trunk = new_obj('Tree_Trunk', me_t, coll, loc)
    trunk.data.materials.append(bark)
    smooth(trunk, 60)
    # branches
    clumps = clumps or [((0.0, 0.0, 4.35), 1.75), ((-1.45, 0.25, 3.7), 1.2), ((1.35, -0.1, 3.85), 1.28), ((0.1, 0.9, 3.4), 1.0)]
    bmb = bmesh.new()
    for (cx, cy, cz), R in clumps:
        start = top_c + Vector((0, 0, -0.35))
        end = Vector((cx * 0.55, cy * 0.55, cz - R * 0.55))
        steps = 6
        prev = None
        for i in range(steps + 1):
            t = i / steps
            p = start.lerp(end, t) + Vector((0, 0, math.sin(t * math.pi) * 0.12))
            r = 0.2 * (1 - 0.6 * t) * (R / 1.4)
            d = (end - start).normalized()
            u = d.cross(Vector((0, 0, 1)))
            if u.length < 1e-3:
                u = Vector((1, 0, 0))
            u.normalize()
            w = d.cross(u).normalized()
            m = 7
            cur = [bmb.verts.new(p + u * math.cos(2 * math.pi * j / m) * r + w * math.sin(2 * math.pi * j / m) * r) for j in range(m)]
            if prev:
                for j in range(m):
                    bmb.faces.new((prev[j], prev[(j + 1) % m], cur[(j + 1) % m], cur[j]))
            prev = cur
    me_b = bpy.data.meshes.new('Tree_Branches')
    bmb.to_mesh(me_b)
    bmb.free()
    br = new_obj('Tree_Branches', me_b, coll, loc)
    br.data.materials.append(bark)
    smooth(br, 60)
    # feuillage : écailles posées sur des masses arrondies
    global LEAF_PALETTE
    old_pal = dict(LEAF_PALETTE)
    if palette:
        LEAF_PALETTE.update(palette)
    leafmat = vcol_mat('M_Leaf' if not palette else 'M_LeafAlt', rough=0.42, spec=0.4, sss=0.25)
    bml = bmesh.new()
    layer = bml.loops.layers.float_color.new('Col')
    core_mat = make_mat('M_LeafCore' if not palette else 'M_LeafCoreAlt', core, rough=0.8, spec=0.1)
    cores = []
    for idx, ((cx, cy, cz), R) in enumerate(clumps):
        cnt = int(R * R * 520)
        add_leaf_clump(bml, Vector((cx, cy, cz)), R, rng, cnt, leaf=0.40 * (R / 1.5) ** 0.3, squash=0.82, tone=rng.uniform(-0.05, 0.1), layer=layer)
        cores.append(((cx, cy, cz), R))
    LEAF_PALETTE.clear()
    LEAF_PALETTE.update(old_pal)
    me_l = bpy.data.meshes.new('Tree_Leaves')
    bml.to_mesh(me_l)
    bml.free()
    leaves = new_obj('Tree_Leaves', me_l, coll, loc)
    leaves.data.materials.append(leafmat)
    # noyau sombre sous le feuillage (évite les trous et donne de la profondeur)
    bmc = bmesh.new()
    for (c, R) in cores:
        bmesh.ops.create_icosphere(bmc, subdivisions=3, radius=R * 0.82, matrix=Matrix.Translation(c) @ Matrix.Diagonal((1, 1, 0.8, 1)))
    me_c = bpy.data.meshes.new('Tree_Core')
    bmc.to_mesh(me_c)
    bmc.free()
    core = new_obj('Tree_Core', me_c, coll, loc)
    core.data.materials.append(core_mat)
    smooth(core, 80)
    root = bpy.data.objects.new('Tree', None)
    coll.objects.link(root)
    root.location = loc
    for o in (trunk, br, leaves, core):
        o.parent = root
        o.location = (0, 0, 0)
    root.scale = (scale, scale, scale)
    return root


# ---------------------------------------------------------------------------------------------------------------- rocher
def build_rock(coll, loc, rng, size=(1.0, 0.9, 0.75), cuts=6, rot=0.0, mat=None, seed_off=0):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    for v in bm.verts:
        n = v.co.normalized()
        d = 1 + noise.noise(n * 1.6 + Vector((seed_off, 0, 0))) * 0.28
        v.co = Vector((n.x * size[0] * d, n.y * size[1] * d, n.z * size[2] * d))
    # coupes planes : des facettes franches, comme les rochers de jeu
    for i in range(cuts):
        th = rng.uniform(0, 2 * math.pi)
        ph = rng.uniform(-0.2, 1.0)
        nrm = Vector((math.cos(th) * math.cos(ph), math.sin(th) * math.cos(ph), math.sin(ph) + 0.1)).normalized()
        dist = rng.uniform(0.5, 0.78) * max(size)
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=nrm * dist, plane_no=nrm, clear_outer=True)
        # referme le trou
        edges = [e for e in bm.edges if e.is_boundary]
        if edges:
            bmesh.ops.holes_fill(bm, edges=edges, sides=0)
    # pose à plat sur la base
    zmin = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z -= zmin
        if v.co.z < 0.02:
            v.co.z = 0.0
    me = bpy.data.meshes.new('Rock')
    bm.to_mesh(me)
    bm.free()
    o = new_obj('Rock', me, coll, loc)
    o.rotation_euler[2] = rot
    mat = mat or moss_rock_mat('M_Rock', (0.25, 0.28, 0.34), (0.42, 0.45, 0.52), (0.10, 0.38, 0.035), (0.26, 0.58, 0.07), moss_start=0.62)
    o.data.materials.append(mat)
    bv = o.modifiers.new('Bevel', 'BEVEL')
    bv.width = 0.11 * min(size[0], size[1], size[2] * 1.4) / 0.7
    bv.segments = 4
    bv.limit_method = 'ANGLE'
    bv.angle_limit = math.radians(25)
    apply_modifiers(o)
    smooth(o, 38)
    return o


# ---------------------------------------------------------------------------------------------------------------- brins d'herbe
def build_grass_tufts(coll, rng, area, count, avoid, z, mat_name='M_Tuft'):
    bm = bmesh.new()
    layer = bm.loops.layers.float_color.new('Col')
    placed = 0
    tries = 0
    while placed < count and tries < count * 30:
        tries += 1
        x = rng.uniform(-area[0] / 2, area[0] / 2)
        y = rng.uniform(-area[1] / 2, area[1] / 2)
        if any(math.hypot(x - ax, y - ay) < ar for ax, ay, ar in avoid):
            continue
        placed += 1
        blades = rng.randint(4, 7)
        base_c = (rng.uniform(0.12, 0.26), rng.uniform(0.45, 0.62), rng.uniform(0.03, 0.08))
        for b in range(blades):
            a = rng.uniform(0, 2 * math.pi)
            h = rng.uniform(0.16, 0.34)
            w = 0.045
            lean = rng.uniform(0.04, 0.14)
            dx, dy = math.cos(a), math.sin(a)
            px = -dy
            py = dx
            ox = x + rng.uniform(-0.06, 0.06)
            oy = y + rng.uniform(-0.06, 0.06)
            v0 = bm.verts.new((ox - px * w, oy - py * w, z))
            v1 = bm.verts.new((ox + px * w, oy + py * w, z))
            v2 = bm.verts.new((ox - px * w * 0.6 + dx * lean * 0.5, oy - py * w * 0.6 + dy * lean * 0.5, z + h * 0.6))
            v3 = bm.verts.new((ox + px * w * 0.6 + dx * lean * 0.5, oy + py * w * 0.6 + dy * lean * 0.5, z + h * 0.6))
            v4 = bm.verts.new((ox + dx * lean, oy + dy * lean, z + h))
            for f in (bm.faces.new((v0, v1, v3, v2)), bm.faces.new((v2, v3, v4))):
                for i, l in enumerate(f.loops):
                    k = 0.0 if l.vert in (v0, v1) else (0.55 if l.vert in (v2, v3) else 1.0)
                    l[layer] = (base_c[0] * (0.55 + 0.45 * k) + 0.15 * k, base_c[1] * (0.65 + 0.35 * k), base_c[2], 1.0)
    me = bpy.data.meshes.new('Tufts')
    bm.to_mesh(me)
    bm.free()
    o = new_obj('Tufts', me, coll)
    o.data.materials.append(vcol_mat(mat_name, rough=0.6, spec=0.2, sss=0.3))
    return o


# ---------------------------------------------------------------------------------------------------------------- éclairage / rendu
def set_world(top, bottom, strength=1.0):
    w = bpy.data.worlds.get('DioramaWorld') or bpy.data.worlds.new('DioramaWorld')
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputWorld')
    bg = nt.nodes.new('ShaderNodeBackground')
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sep = nt.nodes.new('ShaderNodeSeparateXYZ')
    cr = nt.nodes.new('ShaderNodeValToRGB')
    cr.color_ramp.elements[0].position = 0.35
    cr.color_ramp.elements[0].color = (*bottom, 1)
    cr.color_ramp.elements[1].position = 0.7
    cr.color_ramp.elements[1].color = (*top, 1)
    mr = nt.nodes.new('ShaderNodeMapRange')
    mr.inputs['From Min'].default_value = -1
    mr.inputs['From Max'].default_value = 1
    nt.links.new(tc.outputs['Generated'], sep.inputs['Vector'])
    nt.links.new(sep.outputs['Z'], mr.inputs['Value'])
    nt.links.new(mr.outputs['Result'], cr.inputs['Fac'])
    nt.links.new(cr.outputs['Color'], bg.inputs['Color'])
    bg.inputs['Strength'].default_value = strength
    nt.links.new(bg.outputs['Background'], out.inputs['Surface'])
    bpy.context.scene.world = w
    return w


def add_sun(name, elev, azim, color, strength, angle=6.0):
    d = bpy.data.lights.new(name, 'SUN')
    d.energy = strength
    d.color = color
    d.angle = math.radians(angle)
    o = bpy.data.objects.new(name, d)
    bpy.context.scene.collection.objects.link(o)
    # le soleil éclaire selon -Z local : on l'incline de (90-elev) puis on le tourne de azim
    o.rotation_euler = (math.radians(90 - elev), 0, math.radians(azim))
    return o


def add_light(name, kind, loc, color, power, size=1.0):
    d = bpy.data.lights.new(name, kind)
    d.energy = power
    d.color = color
    if kind == 'POINT':
        d.shadow_soft_size = size
    o = bpy.data.objects.new(name, d)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    return o


def setup_camera(target=(0, 0, 1.6), dist=19.0, pitch=50.0, yaw=0.0, lens=75.0, res=(1500, 1300)):
    sc = bpy.context.scene
    cam = bpy.data.cameras.get('DioCam') or bpy.data.cameras.new('DioCam')
    cam.lens = lens
    cam.clip_start = 0.1
    cam.clip_end = 200
    o = bpy.data.objects.get('DioCam') or bpy.data.objects.new('DioCam', cam)
    if o.name not in sc.collection.objects:
        sc.collection.objects.link(o)
    p = math.radians(pitch)
    y = math.radians(yaw)
    t = Vector(target)
    o.location = t + Vector((dist * math.cos(p) * math.sin(y), -dist * math.cos(p) * math.cos(y), dist * math.sin(p)))
    d = (t - o.location).normalized()
    o.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    sc.camera = o
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    return o


def setup_render(samples=128, transparent=True, view='Standard', look='None', exposure=0.0, gamma=1.0):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    cy = sc.cycles
    try:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        prefs.compute_device_type = 'OPTIX'
        prefs.refresh_devices()
        for d in prefs.devices:
            d.use = d.type == 'OPTIX'
        cy.device = 'GPU'
    except Exception as e:
        print('GPU', e)
    cy.samples = samples
    cy.use_denoising = True
    try:
        cy.denoiser = 'OPENIMAGEDENOISE'
    except Exception:
        pass
    cy.max_bounces = 6
    cy.diffuse_bounces = 4
    cy.glossy_bounces = 3
    sc.render.film_transparent = transparent
    sc.view_settings.exposure = exposure
    sc.view_settings.gamma = gamma
    sc.view_settings.view_transform = view
    try:
        sc.view_settings.look = look
    except Exception as e:
        print('look', e)
    sc.render.image_settings.file_format = 'PNG'
    sc.render.image_settings.color_mode = 'RGBA'
    sc.render.image_settings.color_depth = '8'


def render_to(name):
    import os
    os.makedirs(OUT_DIR, exist_ok=True)
    path = os.path.join(OUT_DIR, name)
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path
