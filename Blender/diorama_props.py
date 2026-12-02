# Accessoires et réglages de lumière du diorama (2026-12-02). Complète diorama_kit.py.
import bpy, bmesh, math, random
from mathutils import Vector, Matrix
import diorama_kit as K
from diorama_kit import make_mat, rounded_box, new_obj, smooth, vcol_mat, _principled, set_world, add_sun, add_light


def emissive_mat(name, color, strength):
    m = make_mat(name, color, rough=0.3, spec=0.5)
    b = _principled(m.node_tree)
    b.inputs['Emission Color'].default_value = (*color, 1)
    b.inputs['Emission Strength'].default_value = strength
    return m


def set_emission(mat_name, strength, color=None):
    m = bpy.data.materials.get(mat_name)
    if not m:
        return
    b = _principled(m.node_tree)
    b.inputs['Emission Strength'].default_value = strength
    if color:
        b.inputs['Emission Color'].default_value = (*color, 1)


def build_lantern(coll, loc, height=1.05, name='Lantern'):
    """Lanterne sur poteau de bois : verre émissif (allumé la nuit), coiffe et socle en pierre."""
    wood = make_mat('M_LanternWood', (0.20, 0.11, 0.05), rough=0.8, spec=0.2, bevel=0.015)
    cap = make_mat('M_LanternCap', (0.10, 0.11, 0.17), rough=0.5, spec=0.5, bevel=0.015)
    glow = emissive_mat('M_LanternGlow', (1.0, 0.62, 0.22), 0.0)
    root = bpy.data.objects.new(name, None)
    coll.objects.link(root)
    root.location = (0, 0, 0)
    z = loc[2]
    parts = [
        rounded_box('LanternFoot', (0.34, 0.34, 0.14), (loc[0], loc[1], z + 0.07), coll, cap, bevel=0.04, seg=3),
        rounded_box('LanternPost', (0.13, 0.13, height), (loc[0], loc[1], z + 0.14 + height / 2), coll, wood, bevel=0.03, seg=3),
        rounded_box('LanternBox', (0.30, 0.30, 0.34), (loc[0], loc[1], z + 0.14 + height + 0.12), coll, glow, bevel=0.06, seg=3),
        rounded_box('LanternCap', (0.40, 0.40, 0.09), (loc[0], loc[1], z + 0.14 + height + 0.33), coll, cap, bevel=0.035, seg=3),
        rounded_box('LanternTop', (0.18, 0.18, 0.1), (loc[0], loc[1], z + 0.14 + height + 0.42), coll, cap, bevel=0.035, seg=3),
    ]
    for p in parts:
        p.parent = root
    return root, (loc[0], loc[1], z + 0.14 + height + 0.12)


def build_mushroom(coll, loc, rng, r=0.16, cap_mat=None, stem_mat=None, name='Mushroom'):
    cap_mat = cap_mat or make_mat('M_MushCap', (0.75, 0.12, 0.10), rough=0.5, spec=0.4, sss=0.1)
    stem_mat = stem_mat or make_mat('M_MushStem', (0.9, 0.82, 0.68), rough=0.7, spec=0.2)
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=r)
    for v in bm.verts:
        if v.co.z < 0:
            v.co.z *= 0.12
        else:
            v.co.z *= 0.62
    me = bpy.data.meshes.new(name + 'Cap')
    bm.to_mesh(me)
    bm.free()
    cap = new_obj(name + 'Cap', me, coll, (loc[0], loc[1], loc[2] + r * 1.1))
    cap.data.materials.append(cap_mat)
    smooth(cap, 70)
    st = rounded_box(name + 'Stem', (r * 0.55, r * 0.55, r * 1.2), (loc[0], loc[1], loc[2] + r * 0.6), coll, stem_mat, bevel=r * 0.18, seg=3)
    return cap, st


def build_flowers(coll, rng, count, area, avoid, z, colors, name='Flowers'):
    bm = bmesh.new()
    layer = bm.loops.layers.float_color.new('Col')
    placed = tries = 0
    while placed < count and tries < count * 40:
        tries += 1
        x = rng.uniform(-area[0] / 2, area[0] / 2)
        y = rng.uniform(-area[1] / 2, area[1] / 2)
        if any(math.hypot(x - ax, y - ay) < ar for ax, ay, ar in avoid):
            continue
        placed += 1
        c = rng.choice(colors)
        h = rng.uniform(0.14, 0.26)
        s0 = bm.verts.new((x - 0.012, y, z)); s1 = bm.verts.new((x + 0.012, y, z)); s2 = bm.verts.new((x, y, z + h))
        f = bm.faces.new((s0, s1, s2))
        for l in f.loops:
            l[layer] = (0.12, 0.42, 0.05, 1)
        petals = 5
        rr = rng.uniform(0.055, 0.085)
        centre = bm.verts.new((x, y, z + h + 0.02))
        for k in range(petals):
            a = 2 * math.pi * k / petals + rng.uniform(0, 1)
            a2 = a + 2 * math.pi / petals
            p1 = bm.verts.new((x + math.cos(a) * rr, y + math.sin(a) * rr, z + h))
            pm = bm.verts.new((x + math.cos((a + a2) / 2) * rr * 1.35, y + math.sin((a + a2) / 2) * rr * 1.35, z + h - 0.006))
            p2 = bm.verts.new((x + math.cos(a2) * rr, y + math.sin(a2) * rr, z + h))
            for tri in ((centre, p1, pm), (centre, pm, p2)):
                f = bm.faces.new(tri)
                for l in f.loops:
                    l[layer] = (*c, 1)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll)
    o.data.materials.append(vcol_mat('M_Flower', rough=0.5, spec=0.3, sss=0.3))
    return o


def build_pebbles(coll, rng, count, area, avoid, z, mat):
    objs = []
    placed = tries = 0
    while placed < count and tries < count * 40:
        tries += 1
        x = rng.uniform(-area[0] / 2, area[0] / 2)
        y = rng.uniform(-area[1] / 2, area[1] / 2)
        if any(math.hypot(x - ax, y - ay) < ar for ax, ay, ar in avoid):
            continue
        placed += 1
        s = rng.uniform(0.08, 0.2)
        o = K.build_rock(coll, (x, y, z - 0.01), rng, size=(s, s * rng.uniform(0.7, 1.0), s * 0.55), cuts=3, rot=rng.uniform(0, 6.28), mat=mat, seed_off=rng.uniform(0, 50))
        objs.append(o)
    return objs


def clear_lights():
    for o in list(bpy.data.objects):
        if o.type == 'LIGHT':
            bpy.data.objects.remove(o, do_unlink=True)


def light_day(lantern_pts=()):
    clear_lights()
    set_world(top=(0.40, 0.64, 1.0), bottom=(0.86, 0.78, 0.58), strength=0.38)
    add_sun('Sun', 46, -44, (1.0, 0.87, 0.66), 4.3, angle=5)
    add_sun('Fill', 22, 150, (0.55, 0.70, 1.0), 0.55, angle=40)
    set_emission('M_LanternGlow', 0.15)
    bpy.context.scene.view_settings.exposure = 0.0


def light_dusk(lantern_pts=()):
    clear_lights()
    set_world(top=(0.30, 0.24, 0.62), bottom=(1.0, 0.50, 0.24), strength=0.55)
    add_sun('Sun', 11, -62, (1.0, 0.48, 0.20), 6.5, angle=5)
    add_sun('Fill', 35, 140, (0.55, 0.45, 1.0), 0.55, angle=40)
    set_emission('M_LanternGlow', 6.0)
    for i, p in enumerate(lantern_pts):
        add_light('LanternLight%d' % i, 'POINT', p, (1.0, 0.62, 0.25), 90, size=0.25)
    bpy.context.scene.view_settings.exposure = 0.0


def light_night(lantern_pts=()):
    clear_lights()
    set_world(top=(0.02, 0.04, 0.17), bottom=(0.06, 0.10, 0.30), strength=0.5)
    add_sun('Moon', 36, 40, (0.42, 0.56, 1.0), 0.8, angle=4)
    add_sun('Fill', 20, 150, (0.30, 0.40, 0.95), 0.25, angle=40)
    set_emission('M_LanternGlow', 12.0)
    for i, p in enumerate(lantern_pts):
        add_light('LanternLight%d' % i, 'POINT', p, (1.0, 0.58, 0.22), 95, size=0.25)
    bpy.context.scene.view_settings.exposure = 0.2
