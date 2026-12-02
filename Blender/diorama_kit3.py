# Pièces supplémentaires pour les trois arènes du diorama (2026-12-02) : arbres morts, cristaux, fissures lumineuses,
# cercle de runes, brasero, escalier, colonnes brisées.
import bpy, bmesh, math, random
from mathutils import Vector, Matrix
import diorama_kit as K
from diorama_kit import make_mat, ramp_mat, rounded_box, rounded_slab, new_obj, smooth, _principled
import diorama_props as P


def sweep(coll, name, pts, radii, mat, res=8, loc=(0, 0, 0)):
    """Tube le long d'une polyligne (pts) avec un rayon par point."""
    bm = bmesh.new()
    rings = []
    n = len(pts)
    for i, p in enumerate(pts):
        p = Vector(p)
        t = (Vector(pts[min(i + 1, n - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        a = Vector((0, 0, 1)) if abs(t.z) < 0.95 else Vector((1, 0, 0))
        u = t.cross(a).normalized()
        v = t.cross(u).normalized()
        ring = []
        for j in range(res):
            th = 2 * math.pi * j / res
            ring.append(bm.verts.new(p + (u * math.cos(th) + v * math.sin(th)) * radii[i]))
        rings.append(ring)
    for i in range(n - 1):
        for j in range(res):
            bm.faces.new((rings[i][j], rings[i][(j + 1) % res], rings[i + 1][(j + 1) % res], rings[i + 1][j]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll, loc)
    o.data.materials.append(mat)
    smooth(o, 60)
    return o


def _branch(coll, rng, start, dirv, length, r0, depth, mat, out, name):
    pts = [Vector(start)]
    radii = [r0]
    d = Vector(dirv).normalized()
    steps = 5
    for i in range(1, steps + 1):
        d = (d + Vector((rng.uniform(-0.28, 0.28), rng.uniform(-0.28, 0.28), rng.uniform(-0.1, 0.12)))).normalized()
        pts.append(pts[-1] + d * (length / steps))
        radii.append(max(r0 * (1 - i / (steps + 0.6)), 0.012))
    out.append(sweep(coll, name, pts, radii, mat, res=7))
    if depth > 0:
        for k in range(rng.randint(2, 3)):
            i = rng.randint(2, steps - 1)
            side = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(0.2, 0.9)))
            _branch(coll, rng, pts[i], side, length * rng.uniform(0.45, 0.65), radii[i] * 0.75, depth - 1, mat, out, name)


def dead_tree(coll, loc, rng, scale=1.0, mat=None, name='DeadTree', height=3.2):
    mat = mat or ramp_mat('M_DeadBark', [(0.3, (0.07, 0.06, 0.09)), (0.7, (0.19, 0.16, 0.2))], scale=14, rough=0.85, bevel=0.02)
    out = []
    # tronc tordu
    pts = []
    radii = []
    steps = 9
    for i in range(steps + 1):
        h = i / steps
        pts.append((math.sin(h * 3.0) * 0.3 * scale, math.cos(h * 2.4) * 0.2 * scale, h * height * scale))
        radii.append(0.42 * scale * (1 - 0.75 * h) * (1 + 0.7 * math.exp(-h * 9)))
    t = sweep(coll, name + 'Trunk', pts, radii, mat, res=12, loc=loc)
    out.append(t)
    br = []
    for k in range(5):
        h = rng.uniform(0.5, 0.95)
        i = int(h * steps)
        a = rng.uniform(0, 6.28)
        d = Vector((math.cos(a), math.sin(a), rng.uniform(0.35, 0.9)))
        _branch(coll, rng, Vector(pts[i]) + Vector(loc), d, height * scale * rng.uniform(0.4, 0.65), radii[i] * 0.7, 1, mat, br, name + 'Branch')
    # branche sommitale
    _branch(coll, rng, Vector(pts[-1]) + Vector(loc), Vector((0.2, 0.1, 1)), height * scale * 0.35, radii[-1] * 1.2, 1, mat, br, name + 'Top')
    return out + br


def crystal_mat(name, color, strength):
    m = P.emissive_mat(name, color, strength)
    b = _principled(m.node_tree)
    b.inputs['Roughness'].default_value = 0.15
    try:
        b.inputs['Transmission Weight'].default_value = 0.0
    except KeyError:
        pass
    return m


def crystal(coll, loc, rng, h, r, mat, tilt=0.0, name='Crystal'):
    bm = bmesh.new()
    seg = 6
    base = [bm.verts.new((math.cos(2 * math.pi * i / seg) * r, math.sin(2 * math.pi * i / seg) * r, 0)) for i in range(seg)]
    mid = [bm.verts.new((math.cos(2 * math.pi * i / seg + 0.3) * r * 1.05, math.sin(2 * math.pi * i / seg + 0.3) * r * 1.05, h * 0.55)) for i in range(seg)]
    tip = bm.verts.new((0, 0, h))
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((base[i], base[j], mid[j], mid[i]))
        bm.faces.new((mid[i], mid[j], tip))
    bm.faces.new(base[::-1])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = new_obj(name, me, coll, loc)
    o.data.materials.append(mat)
    o.rotation_euler = (math.radians(tilt * math.cos(rng.uniform(0, 6.28))), math.radians(tilt * math.sin(rng.uniform(0, 6.28))), rng.uniform(0, 6.28))
    smooth(o, 30)
    return o


def crystal_cluster(coll, loc, rng, mat, n=5, size=1.0, name='CrystalCluster'):
    out = []
    for i in range(n):
        a = rng.uniform(0, 6.28)
        d = rng.uniform(0, 0.32) * size
        h = size * (rng.uniform(0.55, 1.0) if i else 1.25)
        r = size * rng.uniform(0.09, 0.15) * (1.3 if i == 0 else 1)
        out.append(crystal(coll, (loc[0] + math.cos(a) * d, loc[1] + math.sin(a) * d, loc[2] - 0.03), rng, h, r, mat, tilt=0 if i == 0 else 24, name=name))
    return out


def ground_cracks(coll, rng, area, count, mat, z, avoid=(), name='Crack'):
    """Fissures lumineuses posées au sol (rubans irréguliers)."""
    out = []
    tries = 0
    while len(out) < count and tries < count * 20:
        tries += 1
        x = rng.uniform(-area[0] / 2, area[0] / 2)
        y = rng.uniform(-area[1] / 2, area[1] / 2)
        if any((x - ax) ** 2 + (y - ay) ** 2 < r * r for ax, ay, r in avoid):
            continue
        a = rng.uniform(0, 6.28)
        pts = [(x, y)]
        for i in range(rng.randint(4, 7)):
            a += rng.uniform(-0.8, 0.8)
            L = rng.uniform(0.18, 0.4)
            pts.append((pts[-1][0] + math.cos(a) * L, pts[-1][1] + math.sin(a) * L))
        bm = bmesh.new()
        prev = None
        for i, (px, py) in enumerate(pts):
            w = 0.045 * (1 - i / len(pts)) + 0.012
            nx, ny = (-math.sin(a), math.cos(a))
            v1 = bm.verts.new((px + nx * w, py + ny * w, z + 0.012))
            v2 = bm.verts.new((px - nx * w, py - ny * w, z + 0.012))
            if prev:
                bm.faces.new((prev[0], prev[1], v2, v1))
            prev = (v1, v2)
        me = bpy.data.meshes.new(name)
        bm.to_mesh(me)
        bm.free()
        o = new_obj(name, me, coll, (0, 0, 0))
        o.data.materials.append(mat)
        out.append(o)
    return out


def rune_circle(coll, loc, r, stone_mat, glow_mat, rng, n=10, name='RuneCircle'):
    out = []
    ring = rounded_slab(name + 'Disc', (r * 2, r * 2, 0.1), (loc[0], loc[1], loc[2] + 0.05), coll, stone_mat, corner=r, bevel=0.04)
    out.append(ring)
    # anneau lumineux
    bm = bmesh.new()
    seg = 48
    for ri, ro in ((r * 0.78, r * 0.84), (r * 0.42, r * 0.46)):
        for i in range(seg):
            a0 = 2 * math.pi * i / seg
            a1 = 2 * math.pi * (i + 1) / seg
            vs = [bm.verts.new((math.cos(a0) * ri, math.sin(a0) * ri, 0)), bm.verts.new((math.cos(a0) * ro, math.sin(a0) * ro, 0)),
                  bm.verts.new((math.cos(a1) * ro, math.sin(a1) * ro, 0)), bm.verts.new((math.cos(a1) * ri, math.sin(a1) * ri, 0))]
            bm.faces.new(vs)
    me = bpy.data.meshes.new(name + 'Glow')
    bm.to_mesh(me)
    bm.free()
    g = new_obj(name + 'Glow', me, coll, (loc[0], loc[1], loc[2] + 0.115))
    g.data.materials.append(glow_mat)
    out.append(g)
    for i in range(n):
        a = 2 * math.pi * i / n
        o = rounded_box(name + 'Glyph', (0.16, 0.34, 0.03), (loc[0] + math.cos(a) * r * 0.62, loc[1] + math.sin(a) * r * 0.62, loc[2] + 0.125), coll, glow_mat, bevel=0.01, seg=2)
        o.rotation_euler[2] = a + math.pi / 2 + rng.uniform(-0.15, 0.15)
        out.append(o)
    return out


def brazier(coll, loc, height, metal_mat, flame_mat, name='Brazier'):
    root = bpy.data.objects.new(name, None)
    coll.objects.link(root)
    x, y, z = loc
    parts = [rounded_box(name + 'Foot', (0.36, 0.36, 0.12), (x, y, z + 0.06), coll, metal_mat, bevel=0.03, seg=3),
             rounded_box(name + 'Stem', (0.14, 0.14, height), (x, y, z + 0.12 + height / 2), coll, metal_mat, bevel=0.03, seg=3),
             rounded_box(name + 'Bowl', (0.5, 0.5, 0.16), (x, y, z + 0.12 + height + 0.08), coll, metal_mat, bevel=0.05, seg=3)]
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=0.2, radius2=0.0, depth=0.5)
    for v in bm.verts:
        v.co.z += 0.25
        v.co.x += math.sin(v.co.z * 7) * 0.03
    me = bpy.data.meshes.new(name + 'Flame')
    bm.to_mesh(me)
    bm.free()
    f = new_obj(name + 'Flame', me, coll, (x, y, z + 0.12 + height + 0.14))
    f.data.materials.append(flame_mat)
    smooth(f, 40)
    parts.append(f)
    for p in parts:
        p.parent = root
    return root, (x, y, z + 0.12 + height + 0.4)


def stairs(coll, loc, width, steps, mat, rot=0.0, rise=0.12, run=0.34, name='Stairs'):
    out = []
    for i in range(steps):
        o = rounded_box(name, (width, run, rise * (i + 1)), (loc[0], loc[1] + i * run, loc[2] + rise * (i + 1) / 2), coll, mat, bevel=0.03, seg=2)
        out.append(o)
    return out


def broken_pillar(coll, loc, h, r, mat, rng, name='BPillar'):
    """Colonne cassée : fût + chapiteau fendu + tambour couché."""
    x, y, z = loc
    out = []
    drums = max(2, int(h / 0.38))
    for i in range(drums):
        dr = r * (1 - 0.03 * i)
        o = rounded_box(name, (dr * 2, dr * 2, 0.4), (x + rng.uniform(-0.015, 0.015), y + rng.uniform(-0.015, 0.015), z + 0.2 + i * 0.38), coll, mat, bevel=0.05, seg=3)
        o.rotation_euler[2] = rng.uniform(0, 1.5)
        out.append(o)
    cap = rounded_box(name + 'Cap', (r * 2.5, r * 2.5, 0.2), (x, y, z + drums * 0.38 + 0.1), coll, mat, bevel=0.05, seg=3)
    out.append(cap)
    return out
