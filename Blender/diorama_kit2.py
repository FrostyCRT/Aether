# Diorama - pièces de décor (canal, pont, arche en ruine, lierre, buisson, muret, souche, lucioles). 2026-12-02.
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, noise
import diorama_kit as K
import diorama_props as P
from diorama_kit import make_mat, ramp_mat, vcol_mat, rounded_box, rounded_slab, new_obj, smooth, apply_modifiers, _principled, moss_rock_mat


# ------------------------------------------------------------------------------------------------------------ matériaux
def sand_stone_mat(name='M_Ruin'):
    """Pierre de ruine : grès chaud, mousse sur le dessus."""
    return moss_rock_mat(name, (0.50, 0.44, 0.36), (0.80, 0.72, 0.58), (0.10, 0.38, 0.035), (0.28, 0.58, 0.07), moss_start=0.86, scale=3.2)


def water_mat(name='M_Water'):
    m = make_mat(name, (0.1, 0.5, 0.5), rough=0.12, spec=0.7, coat=0.5)
    nt = m.node_tree
    b = _principled(nt)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = (1.0, 4.0, 1.0)      # rides allongées sur le sens du canal
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    nz = nt.nodes.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = 3.5
    nz.inputs['Detail'].default_value = 3
    nt.links.new(mp.outputs['Vector'], nz.inputs['Vector'])
    cr = nt.nodes.new('ShaderNodeValToRGB')
    cr.color_ramp.elements[0].position = 0.35
    cr.color_ramp.elements[0].color = (0.03, 0.30, 0.36, 1)
    cr.color_ramp.elements[1].position = 0.72
    cr.color_ramp.elements[1].color = (0.20, 0.72, 0.70, 1)
    nt.links.new(nz.outputs['Fac'], cr.inputs['Fac'])
    nt.links.new(cr.outputs['Color'], b.inputs['Base Color'])
    nt.links.new(cr.outputs['Color'], b.inputs['Emission Color'])
    b.inputs['Emission Strength'].default_value = 0.0
    bp = nt.nodes.new('ShaderNodeBump')
    bp.inputs['Strength'].default_value = 0.25
    bp.inputs['Distance'].default_value = 0.05
    nt.links.new(nz.outputs['Fac'], bp.inputs['Height'])
    nt.links.new(bp.outputs['Normal'], b.inputs['Normal'])
    return m


def wood_mat(name='M_Plank'):
    m = make_mat(name, (0.45, 0.28, 0.13), rough=0.75, spec=0.25, bevel=0.012)
    nt = m.node_tree
    b = _principled(nt)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    mp = nt.nodes.new('ShaderNodeMapping')
    mp.inputs['Scale'].default_value = (1.0, 7.0, 7.0)
    nt.links.new(tc.outputs['Object'], mp.inputs['Vector'])
    nz = nt.nodes.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = 5.0
    nz.inputs['Detail'].default_value = 6
    nt.links.new(mp.outputs['Vector'], nz.inputs['Vector'])
    cr = nt.nodes.new('ShaderNodeValToRGB')
    cr.color_ramp.elements[0].position = 0.3
    cr.color_ramp.elements[0].color = (0.30, 0.17, 0.07, 1)
    cr.color_ramp.elements[1].position = 0.7
    cr.color_ramp.elements[1].color = (0.62, 0.40, 0.19, 1)
    nt.links.new(nz.outputs['Fac'], cr.inputs['Fac'])
    nt.links.new(cr.outputs['Color'], b.inputs['Base Color'])
    return m


# ------------------------------------------------------------------------------------------------------------ murets
def stone_row(coll, p0, p1, thick, height, z, mat, rng, seg=(0.6, 1.05), bevel=0.06, jitter=0.03):
    objs = []
    L = math.hypot(p1[0] - p0[0], p1[1] - p0[1])
    a = math.atan2(p1[1] - p0[1], p1[0] - p0[0])
    t = 0.0
    while t < L - 0.08:
        s = min(rng.uniform(*seg), L - t)
        cx = p0[0] + (p1[0] - p0[0]) * (t + s / 2) / L
        cy = p0[1] + (p1[1] - p0[1]) * (t + s / 2) / L
        h = height + rng.uniform(-jitter, jitter * 1.6)
        o = rounded_box('Stone', (s - 0.035, thick + rng.uniform(-0.03, 0.03), h), (cx, cy, z + h / 2), coll, mat, bevel=bevel, seg=3)
        o.rotation_euler[2] = a + rng.uniform(-0.03, 0.03)
        objs.append(o)
        t += s
    return objs


def build_wall(coll, x0, x1, y, z, rng, mat, courses=3, h=0.34, thick=0.55, gaps=0.25):
    """Muret en ruine : assises de pierres décalées, dessus ébréché."""
    objs = []
    for c in range(courses):
        x = x0 + (0.3 if c % 2 else 0.0)
        while x < x1:
            w = rng.uniform(0.55, 0.95)
            if x + w > x1:
                w = x1 - x
            if w < 0.2:
                break
            # le haut est ébréché : certaines pierres manquent
            if c == courses - 1 and rng.random() < gaps:
                x += w
                continue
            if c == courses - 2 and rng.random() < gaps * 0.3:
                x += w
                continue
            hh = h * rng.uniform(0.92, 1.08)
            o = rounded_box('WallStone', (w - 0.04, thick, hh), (x + w / 2, y + rng.uniform(-0.02, 0.02), z + c * h + hh / 2), coll, mat, bevel=0.06, seg=3)
            o.rotation_euler[2] = rng.uniform(-0.025, 0.025)
            objs.append(o)
            x += w
    return objs


# ------------------------------------------------------------------------------------------------------------ canal et pont
def build_channel(coll, inner, top, yc, width, rng, stone_mat, wmat, soil_names=('Terrain_Grass', 'Plaque_Soil')):
    """Creuse un canal dans l'herbe, pose l'eau et les berges en pierre."""
    W = inner[0]
    cut = rounded_box('ChannelCut', (W + 1.0, width, 1.4), (0, yc, top - 0.2), coll, stone_mat, bevel=0.01, seg=1)
    for name in soil_names:
        obj = bpy.data.objects[name]
        bo = obj.modifiers.new('Cut', 'BOOLEAN')
        bo.operation = 'DIFFERENCE'
        bo.object = cut
        bo.solver = 'EXACT'
        apply_modifiers(obj)
        smooth(obj, 50)
    bpy.data.objects.remove(cut, do_unlink=True)
    bed = rounded_box('ChannelBed', (W - 0.25, width + 0.02, 0.1), (0, yc, 1.0), coll, make_mat('M_Bed', (0.05, 0.12, 0.2), rough=0.9), bevel=0.02, seg=2)
    water = rounded_box('Water', (W - 0.3, width - 0.04, 0.1), (0, yc, top - 0.16), coll, wmat, bevel=0.025, seg=2)
    # berges en pierre
    hx = W / 2 - 0.34
    objs = []
    for sy in (-1, 1):
        objs += stone_row(coll, (-hx, yc + sy * (width / 2 + 0.2)), (hx, yc + sy * (width / 2 + 0.2)), 0.42, 0.28, top - 0.06, stone_mat, rng, seg=(0.55, 0.95))
    return water, objs


def build_bridge(coll, x, yc, width, z_top, rng, plank_mat, rope_mat=None):
    """Pont de planches avec garde-corps de cordes (comme les plaques d'arène)."""
    objs = []
    n = 7
    span = width + 0.55
    pw = span / n
    for i in range(n):
        y = yc - span / 2 + pw * (i + 0.5)
        o = rounded_box('Plank', (1.45, pw - 0.035, 0.13), (x + rng.uniform(-0.02, 0.02), y, z_top + 0.03), coll, plank_mat, bevel=0.03, seg=3)
        o.rotation_euler[2] = rng.uniform(-0.015, 0.015)
        objs.append(o)
    rope = rope_mat or make_mat('M_Rope', (0.74, 0.58, 0.34), rough=0.9, spec=0.15, bevel=0.01)
    # longerons sous les planches
    for sx in (-1, 1):
        objs.append(rounded_box('Beam', (0.14, span + 0.1, 0.14), (x + sx * 0.62, yc, z_top - 0.08), coll, plank_mat, bevel=0.03, seg=2))
    # poteaux et cordes
    for sx in (-1, 1):
        post_pts = []
        for sy in (-1, 1):
            py = yc + sy * (span / 2 - 0.02)
            objs.append(rounded_box('Post', (0.13, 0.13, 0.62), (x + sx * 0.7, py, z_top + 0.3), coll, plank_mat, bevel=0.035, seg=3))
            post_pts.append(Vector((x + sx * 0.7, py, z_top + 0.55)))
        objs.append(rope_curve(coll, post_pts[0], post_pts[1], rope, sag=0.09))
    return objs


def rope_curve(coll, a, b, mat, sag=0.1, r=0.03, segs=10):
    bm = bmesh.new()
    prev = None
    d = (b - a)
    u = d.cross(Vector((0, 0, 1)))
    u = u.normalized() if u.length > 1e-4 else Vector((1, 0, 0))
    w = d.normalized().cross(u).normalized()
    for i in range(segs + 1):
        t = i / segs
        p = a.lerp(b, t) - Vector((0, 0, math.sin(t * math.pi) * sag))
        ring = [bm.verts.new(p + u * math.cos(2 * math.pi * j / 6) * r + w * math.sin(2 * math.pi * j / 6) * r) for j in range(6)]
        if prev:
            for j in range(6):
                bm.faces.new((prev[j], prev[(j + 1) % 6], ring[(j + 1) % 6], ring[j]))
        prev = ring
    me = bpy.data.meshes.new('Rope')
    bm.to_mesh(me)
    bm.free()
    o = new_obj('Rope', me, coll)
    o.data.materials.append(mat)
    smooth(o, 60)
    return o


# ------------------------------------------------------------------------------------------------------------ arche en ruine
def build_pillar(coll, loc, h, r, mat, name='Pillar', taper=0.9):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=r, radius2=r * taper, depth=h)
    for v in bm.verts:
        v.co.z += h / 2
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll, loc)
    o.data.materials.append(mat)
    bv = o.modifiers.new('Bevel', 'BEVEL')
    bv.width = 0.06
    bv.segments = 3
    bv.limit_method = 'ANGLE'
    bv.angle_limit = math.radians(30)
    apply_modifiers(o)
    smooth(o, 45)
    return o


def build_arch(coll, loc, radius, rng, mat, rune_mat, missing=(), pillar_h=2.5, name='Arch'):
    """Porte en ruine : deux piliers à socle et chapiteau, arc de claveaux (certains manquent), clé gravée."""
    objs = []
    x0, y0, z0 = loc
    pr = 0.42
    for sx in (-1, 1):
        px = x0 + sx * radius
        objs.append(rounded_box(name + 'Plinth', (1.15, 1.1, 0.34), (px, y0, z0 + 0.17), coll, mat, bevel=0.07, seg=3))
        objs.append(build_pillar(coll, (px, y0, z0 + 0.34), pillar_h, pr, mat))
        objs.append(rounded_box(name + 'Capital', (1.0, 0.95, 0.3), (px, y0, z0 + 0.34 + pillar_h + 0.13), coll, mat, bevel=0.07, seg=3))
        # chaînes d'assises sur le pilier
        for k in range(3):
            objs.append(rounded_box(name + 'Band', (pr * 2.15, pr * 2.15, 0.07), (px, y0, z0 + 0.6 + k * 0.78), coll, mat, bevel=0.025, seg=2))
    zc = z0 + 0.34 + pillar_h + 0.28
    n = 11
    for i in range(n):
        th = math.pi * (i + 0.5) / n
        if i in missing:
            continue
        cx = x0 + radius * math.cos(th)
        cz = zc + radius * 0.92 * math.sin(th)
        arc_len = math.pi * radius / n
        key = (i == n // 2)
        blk = rounded_box(name + 'Voussoir', (arc_len * 1.08, 0.95, 0.52 + (0.12 if key else 0)), (cx, y0, cz), coll, mat, bevel=0.06, seg=3)
        blk.rotation_euler[1] = -(th + math.pi / 2)
        objs.append(blk)
        if key:
            # clé gravée : petite plaque lumineuse sur la face avant
            rune = rounded_box(name + 'Rune', (0.2, 0.05, 0.26), (cx, y0 - 0.5, cz - 0.02), coll, rune_mat, bevel=0.015, seg=2)
            objs.append(rune)
    return objs, zc


# ------------------------------------------------------------------------------------------------------------ feuillage
def add_leaf(bm, layer, P, N, up, size, color, rng, tilt=25.0):
    A = (up - N * up.dot(N))
    if A.length < 1e-4:
        A = Vector((1, 0, 0))
    A.normalize()
    B = N.cross(A).normalized()
    ang = math.radians(rng.uniform(-60, 60))
    A2 = (A * math.cos(ang) + B * math.sin(ang)).normalized()
    B2 = N.cross(A2).normalized()
    tl = math.radians(tilt + rng.uniform(-8, 10))
    N2 = (N * math.cos(tl) - A2 * math.sin(tl)).normalized()
    A3 = (A2 * math.cos(tl) + N * math.sin(tl)).normalized()
    a_, b_ = 0.55 * size, 0.44 * size
    k = 7
    vs = []
    for j in range(k):
        t = 2 * math.pi * j / k
        vs.append(bm.verts.new(P + A3 * (a_ * math.cos(t)) + B2 * (b_ * math.sin(t))))
    vs.append(bm.verts.new(P + N2 * (0.05 * size) + A3 * (0.1 * size)))
    for j in range(k):
        f = bm.faces.new((vs[j], vs[(j + 1) % k], vs[k]))
        for l in f.loops:
            l[layer] = (*color, 1.0)


def _green(rng, light=0.5):
    t = max(0.0, min(1.0, light + rng.uniform(-0.2, 0.2)))
    dark, mid, lit = (0.035, 0.20, 0.02), (0.15, 0.46, 0.035), (0.46, 0.74, 0.07)
    if t < 0.5:
        a, b, k = dark, mid, t / 0.5
    else:
        a, b, k = mid, lit, (t - 0.5) / 0.5
    return tuple(a[i] + (b[i] - a[i]) * k for i in range(3))


def build_ivy(coll, rng, base, height, radius, strands=4, leaf=0.25, mat=None, sway=0.12, name='Ivy', wrap=0.0):
    """Lierre grimpant le long d'un pilier : tiges fines + écailles de feuilles."""
    bm = bmesh.new()
    layer = bm.loops.layers.float_color.new('Col')
    stems = bmesh.new()
    for s in range(strands):
        a0 = rng.uniform(0, 2 * math.pi)
        hgt = height * rng.uniform(0.5, 1.0)
        steps = 14
        prev = None
        for i in range(steps + 1):
            t = i / steps
            ang = a0 + math.sin(t * 5 + s) * 0.35 + t * wrap
            r = radius * (1.02 + 0.05 * math.sin(t * 9 + s))
            p = Vector((base[0] + math.cos(ang) * r, base[1] + math.sin(ang) * r, base[2] + hgt * (1 - t)))
            N = Vector((math.cos(ang), math.sin(ang), 0.15)).normalized()
            for l in range(2):
                off = Vector((rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), rng.uniform(-0.1, 0.1)))
                add_leaf(bm, layer, p + off + N * 0.03, N, Vector((0, 0, -1)), leaf * rng.uniform(0.8, 1.3), _green(rng, 0.35 + 0.4 * (1 - t)), rng, tilt=35)
            if prev:
                v0 = stems.verts.new(prev)
                v1 = stems.verts.new(p)
                v2 = stems.verts.new(p + Vector((0, 0, 0.02)))
                v3 = stems.verts.new(prev + Vector((0, 0, 0.02)))
                stems.faces.new((v0, v1, v2, v3))
            prev = p
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll)
    o.data.materials.append(mat or vcol_mat('M_Leaf', rough=0.42, spec=0.4, sss=0.25))
    me2 = bpy.data.meshes.new(name + 'Stems')
    stems.to_mesh(me2)
    stems.free()
    o2 = new_obj(name + 'Stems', me2, coll)
    o2.data.materials.append(make_mat('M_IvyStem', (0.10, 0.20, 0.05), rough=0.8))
    return o


def build_bush(coll, loc, rng, R=0.75, squash=0.62, tone=0.0, leaf=0.26, name='Bush'):
    bm = bmesh.new()
    layer = bm.loops.layers.float_color.new('Col')
    K.add_leaf_clump(bm, Vector((0, 0, R * squash * 0.8)), R, rng, int(R * R * 520), leaf=leaf, squash=squash, tone=tone, tilt=30, lobes=0.18, layer=layer)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll, loc)
    o.data.materials.append(vcol_mat('M_Leaf', rough=0.42, spec=0.4, sss=0.25))
    core = bmesh.new()
    bmesh.ops.create_icosphere(core, subdivisions=2, radius=R * 0.8, matrix=Matrix.Translation((0, 0, R * squash * 0.8)) @ Matrix.Diagonal((1, 1, squash, 1)))
    me2 = bpy.data.meshes.new(name + 'Core')
    core.to_mesh(me2)
    core.free()
    o2 = new_obj(name + 'Core', me2, coll, loc)
    o2.data.materials.append(make_mat('M_LeafCore', (0.03, 0.14, 0.015), rough=0.8, spec=0.1))
    smooth(o2, 80)
    return o


# ------------------------------------------------------------------------------------------------------------ souche, lucioles
def build_stump(coll, loc, r=0.38, h=0.42, name='Stump'):
    bark = K.bark_mat('M_Bark')
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=18, radius1=r * 1.18, radius2=r, depth=h)
    for v in bm.verts:
        v.co.z += h / 2
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll, loc)
    o.data.materials.append(bark)
    bv = o.modifiers.new('Bevel', 'BEVEL')
    bv.width = 0.04
    bv.segments = 3
    bv.limit_method = 'ANGLE'
    bv.angle_limit = math.radians(30)
    apply_modifiers(o)
    smooth(o, 50)
    # dessus coupé : cernes (matériau d'anneaux)
    ring = make_mat('M_Rings', (0.7, 0.5, 0.28), rough=0.7, spec=0.2)
    nt = ring.node_tree
    b = _principled(nt)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    wv = nt.nodes.new('ShaderNodeTexWave')
    wv.wave_type = 'RINGS'
    wv.inputs['Scale'].default_value = 9.0
    wv.inputs['Distortion'].default_value = 1.5
    nt.links.new(tc.outputs['Object'], wv.inputs['Vector'])
    cr = nt.nodes.new('ShaderNodeValToRGB')
    cr.color_ramp.elements[0].color = (0.50, 0.30, 0.13, 1)
    cr.color_ramp.elements[1].color = (0.86, 0.66, 0.38, 1)
    nt.links.new(wv.outputs['Color'], cr.inputs['Fac'])
    nt.links.new(cr.outputs['Color'], b.inputs['Base Color'])
    cap = bmesh.new()
    bmesh.ops.create_circle(cap, cap_ends=True, segments=24, radius=r * 0.96)
    me2 = bpy.data.meshes.new(name + 'Top')
    cap.to_mesh(me2)
    cap.free()
    top = new_obj(name + 'Top', me2, coll, (loc[0], loc[1], loc[2] + h + 0.003))
    top.data.materials.append(ring)
    return o


def build_fireflies(coll, rng, count, area, z0, z1, mat):
    objs = []
    for i in range(count):
        x = rng.uniform(-area[0] / 2, area[0] / 2)
        y = rng.uniform(-area[1] / 2, area[1] / 2)
        z = rng.uniform(z0, z1)
        r = rng.uniform(0.035, 0.06)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r)
        me = bpy.data.meshes.new('Firefly')
        bm.to_mesh(me)
        bm.free()
        o = new_obj('Firefly', me, coll, (x, y, z))
        o.data.materials.append(mat)
        objs.append(o)
    return objs


def build_hedge(coll, rng, x0, x1, y, Z, R=0.95, step=1.15, tone=-0.1, name='Hedge'):
    """Haie dense au fond (referme la scène derrière la porte)."""
    x = x0
    out = []
    while x <= x1:
        out.append(build_bush(coll, (x, y + rng.uniform(-0.12, 0.12), Z), rng, R=R * rng.uniform(0.85, 1.15), squash=rng.uniform(0.85, 1.1), tone=tone + rng.uniform(-0.05, 0.05), leaf=0.3, name=name))
        x += step * rng.uniform(0.85, 1.1)
    return out
