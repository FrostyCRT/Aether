"""Rochers naturels des 3 cartes (2026-12-21) - remplacent pierre runique, borne et puits (« un pilier avec une rune posé au hasard,
ça n'a pas de sens »). Forme : boule taillée par des plans au hasard puis adoucie, enfoncée dans le sol ; peinture : tons doux,
arêtes claires, base sombre, mousse sur le dessus. Cuit sur la forme en volume, PUIS aplati (HEIGHT) : on marche dessus.
  blender -b --python Blender/hq/build_rocks.py            -> FBX + textures dans 3D Models/Maps/HQ/Nature, aperçu out/rocks_*.png
Ensuite dans Unity : menu « Aether/Maps/Construire les détails au sol HQ ».
"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, noise
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hq_kit as K

ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(ROOT, "Assets", "Game", "3D Models", "Maps", "HQ", "Nature")
os.makedirs(OUT, exist_ok=True)

# nom : (demi-longueur, demi-largeur, hauteur finale, graine, nb de plans de taille, mousse)
ROCKS = {
    "Rk_A": (0.95, 0.70, 0.20, 11, 15, 0.50),
    "Rk_B": (0.80, 0.50, 0.17, 27, 13, 0.30),
    "Rk_C": (0.66, 0.60, 0.19, 42, 16, 0.62),
    "Rk_D": (0.36, 0.28, 0.12, 61, 11, 0.20),
    "Rk_E": (0.27, 0.23, 0.10, 85, 10, 0.45),
}


def boulder(name, a, b, seed, planes):
    r = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=6, radius=1.0)
    cuts = []
    for i in range(planes):
        z = r.uniform(-0.1, 1.0); t = i * 2.39996 + r.uniform(-0.5, 0.5); q = math.sqrt(max(0, 1 - z * z))
        cuts.append((Vector((math.cos(t) * q, math.sin(t) * q, z)).normalized(), r.uniform(0.76, 0.92)))
    cuts.append((Vector((r.uniform(-.25, .25), r.uniform(-.25, .25), 1)).normalized(), 0.84))   # dessus à peine aplati
    off = Vector((r.uniform(-50, 50), r.uniform(-50, 50), r.uniform(-50, 50)))
    for v in bm.verts:
        p = v.co.copy()
        p *= 1 + 0.16 * noise.noise(p * 1.1 + off)
        for n, d in cuts:
            e = p.dot(n) - d
            if e > 0:
                p -= n * e * 0.94
        v.co = p
    for _ in range(16):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    for v in bm.verts:
        p = v.co + off
        v.co += v.normal * (0.030 * noise.noise(p * 3.2) + 0.012 * noise.noise(p * 9))
    h = min(a, b) * 0.85
    for v in bm.verts:
        v.co = Vector((v.co.x * a, v.co.y * b, v.co.z * h - h * 0.10))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    bpy.context.view_layer.objects.active = o
    K.cut_below_ground(o, 0.0)
    return o


def paint(name, size, seed, moss_amount):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N, L = nt.nodes, nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial'); em = N.new('ShaderNodeEmission'); L.new(em.outputs[0], out.inputs['Surface'])
    tc = N.new('ShaderNodeTexCoord'); geo = N.new('ShaderNodeNewGeometry')
    mp = N.new('ShaderNodeMapping'); mp.inputs['Location'].default_value = (seed * 3.1, seed * 1.7, seed); L.new(tc.outputs['Object'], mp.inputs[0])

    def nse(scale, detail=3):
        n = N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
        L.new(mp.outputs[0], n.inputs['Vector']); return n.outputs['Fac']

    def rng(src, a, b, c=0.0, d=1.0, smooth=True):
        n = N.new('ShaderNodeMapRange'); n.interpolation_type = 'SMOOTHSTEP' if smooth else 'LINEAR'
        for i, v in enumerate((a, b, c, d)): n.inputs[i + 1].default_value = v
        L.new(src, n.inputs[0]); return n.outputs[0]

    def mix(fac, c1, c2, mode='MIX'):
        n = N.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = mode
        if hasattr(fac, 'links'): L.new(fac, n.inputs[0])
        else: n.inputs[0].default_value = fac
        for i, c in ((6, c1), (7, c2)):
            if hasattr(c, 'links'): L.new(c, n.inputs[i])
            else: n.inputs[i].default_value = (*c, 1)
        return n.outputs[2]

    def math_(op, a, b):
        n = N.new('ShaderNodeMath'); n.operation = op
        for i, v in enumerate((a, b)):
            if hasattr(v, 'links'): L.new(v, n.inputs[i])
            else: n.inputs[i].default_value = v
        return n.outputs[0]

    # pierre : gris chaud, grandes nuances douces, faces du dessus plus claires
    col = mix(rng(nse(2.4 / size), 0.38, 0.62), (0.225, 0.210, 0.175), (0.33, 0.305, 0.25))
    col = mix(rng(nse(7 / size, 2), 0.55, 0.62, 0, 0.35), col, (0.40, 0.375, 0.32))
    sep = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], sep.inputs[0])
    col = mix(rng(sep.outputs['Z'], 0.25, 0.92, 0, 0.60), col, (0.52, 0.48, 0.39))
    col = mix(rng(sep.outputs['Z'], 0.60, 0.05, 0, 0.55), col, (0.085, 0.085, 0.085))          # flancs sombres (volume)
    col = mix(rng(geo.outputs['Pointiness'], 0.515, 0.56, 0, 0.55), col, (0.70, 0.67, 0.58))   # arêtes usées
    ao = N.new('ShaderNodeAmbientOcclusion'); ao.samples = 16; ao.only_local = True;   # sinon il voit la version jeu superposée : grandes plaques noires
    ao.inputs['Distance'].default_value = 0.30 * size
    # mousse : plaques sur le dessus et dans les creux
    top = math_('MULTIPLY', rng(sep.outputs['Z'], 0.35, 0.95), 0.16)
    f = math_('ADD', nse(2.0 / size, 4), top)
    lo = 0.80 - 0.26 * moss_amount
    mcol = mix(rng(nse(5 / size, 2), 0.3, 0.7), (0.120, 0.155, 0.045), (0.180, 0.215, 0.062))
    col = mix(rng(f, lo - 0.03, lo + 0.09, 0, 0.85), col, mcol)
    psep = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Position'], psep.inputs[0])
    col = mix(rng(psep.outputs['Z'], 0.16 * size, 0.0, 0, 0.60), col, (0.050, 0.060, 0.030))   # pied humide, fondu vers l'herbe
    col = mix(1.0, col, mix(rng(ao.outputs['AO'], 0.15, 0.9), (0.30, 0.31, 0.36), (1, 1, 1)), 'MULTIPLY')
    L.new(col, em.inputs['Color'])
    return m


BLADE_V = 0.90   # le haut de la texture (v > 0,90) est réservé aux brins d'herbe (3 dégradés racine -> pointe)


def blade_strip(img):
    import numpy as np
    n = img.size[0]; px = np.array(img.pixels[:], dtype=np.float32).reshape(n, n, 4)
    y0 = int(n * BLADE_V) + 2
    rows = [((0.30, 0.36, 0.19), (0.52, 0.58, 0.32)), ((0.35, 0.40, 0.20), (0.64, 0.66, 0.36)), ((0.27, 0.35, 0.21), (0.46, 0.55, 0.33))]   # sRGB
    t = np.linspace(0, 1, n)[None, :, None]
    h = (n - y0) // 3
    for k, (a, b) in enumerate(rows):
        y1 = n if k == 2 else y0 + (k + 1) * h
        px[y0 + k * h:y1, :, :3] = np.array(a) * (1 - t) + np.array(b) * t
    px[..., 3] = 1
    img.pixels[:] = px.ravel(); img.update(); img.save()


def add_blades(low, a, b, seed, tufts):
    """Touffes au pied de la pierre : brins effilés courbés vers l'extérieur (l'herbe repousse contre le rocher)."""
    r = random.Random(seed * 7 + 1)
    rim = [v.co.copy() for v in low.data.vertices if v.co.z < 0.02]
    bm = bmesh.new(); bm.from_mesh(low.data); uvl = bm.loops.layers.uv.active
    base = r.uniform(0, math.tau)
    for k in range(tufts):
        ang = base + k * math.tau / tufts + r.uniform(-0.45, 0.45)
        d = Vector((math.cos(ang), math.sin(ang), 0))
        c = max(rim, key=lambda q: q.x * d.x + q.y * d.y - 0.6 * abs(q.x * d.y - q.y * d.x))
        big = r.uniform(0.75, 1.2) * (1.0 if a > 0.5 else 0.7)
        for j in range(r.randint(5, 8)):
            aa = ang + r.uniform(-1.05, 1.05); dd = Vector((math.cos(aa), math.sin(aa), 0)); sd = Vector((-dd.y, dd.x, 0))
            ln = r.uniform(0.16, 0.34) * big; w = r.uniform(0.018, 0.030) * big; row = r.randrange(3)
            root = Vector((c.x, c.y, 0)) - d * 0.03 + sd * r.uniform(-0.07, 0.07); bend = r.uniform(-0.25, 0.25)
            pts = []
            for i, (t, ww, z) in enumerate(((0, 0.8, 0.0), (0.4, 1.0, 0.07), (0.75, 0.6, 0.10), (1.0, 0.0, 0.085))):
                q = root + dd * ln * t + sd * bend * ln * t * t + Vector((0, 0, z * big + 0.006))
                pts.append((q - sd * w * ww, q + sd * w * ww, t))
            v_ = BLADE_V + (1 - BLADE_V) * (row + 0.5) / 3
            for (l0, r0, t0), (l1, r1, t1) in zip(pts, pts[1:]):
                q = [(l0, t0), (l1, t1), (r1, t1), (r0, t0)] if t1 < 1 else [(l0, t0), (l1, t1), (r0, t0)]
                f = bm.faces.new([bm.verts.new(c_) for c_, _ in q]); f.smooth = True
                f.normal_update()
                if f.normal.z < 0: f.normal_flip()
                tm = {tuple(round(x, 6) for x in c_): t for c_, t in q}
                for lp in f.loops:
                    lp[uvl].uv = (0.03 + 0.94 * tm[tuple(round(x, 6) for x in lp.vert.co)], v_)
    bm.to_mesh(low.data); bm.free()


def build():
    K.clear_scene(); K.setup_cycles(24)
    bpy.context.scene.view_settings.view_transform = 'Standard'
    lows = []
    for name, (a, b, height, seed, planes, moss) in ROCKS.items():
        hi = boulder(name + "_high", a, b, seed, planes)
        hi.data.materials.append(paint(name + "_paint", max(a, b), seed, moss))
        res = 512
        low = K.bake_piece(hi, name, OUT, ratio=min(1.0, (1500 if a > 0.5 else 800) / K.tris(hi)), res=res, uv_top=BLADE_V - 0.02)
        zmax = max(v.co.z for v in low.data.vertices)
        for v in low.data.vertices: v.co.z *= height / zmax
        low.data.update()
        add_blades(low, a, b, seed, 5 if a > 0.5 else 3)
        blade_strip(bpy.data.images[name + '_albedo'])
        K.export_piece(low, OUT)
        print("ROCK", name, K.tris(low), "tris", [round(d, 2) for d in low.dimensions])
        lows.append(low)
    return lows


def preview(lows):
    sc = bpy.context.scene
    for o in list(sc.objects):
        if o not in lows: bpy.data.objects.remove(o, do_unlink=True)
    for i, o in enumerate(lows):
        o.location = [(-1.9, 0.5, 0), (0.6, 0.8, 0), (2.7, 0.3, 0), (-0.55, -0.35, 0), (1.55, -0.45, 0)][i]
    bpy.ops.mesh.primitive_plane_add(size=30); g = bpy.context.active_object
    for l in g.data.uv_layers.active.data: l.uv = l.uv * 2
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 8.5; t = math.radians(65)
    cam.location = (0.3, -20 * math.cos(t), 20 * math.sin(t)); cam.rotation_euler = (math.radians(90 - 65), 0, 0)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(38), math.radians(22), 0); sun.data.angle = 0.02
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    sc.render.resolution_x, sc.render.resolution_y = 960, 460
    for tier, col, e, amb in (("Day", (1, .93, .78), 2.6, .55),):
        m = bpy.data.materials.new("g" + tier); m.use_nodes = True; nt = m.node_tree
        tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = bpy.data.images.load(GROUND % tier)
        bs = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); nt.links.new(tx.outputs[0], bs.inputs['Base Color']); bs.inputs['Roughness'].default_value = 1
        g.data.materials.clear(); g.data.materials.append(m)
        sun.data.color = col; sun.data.energy = e
        next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[1].default_value = amb
        next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND').inputs[0].default_value = (1, 1, 1, 1)
        sc.render.filepath = os.path.join(HERE, "out", "rocks_%s.png" % tier); bpy.ops.render.render(write_still=True)


import glob
GROUND = [p for p in glob.glob(os.path.join(ROOT, "Assets", "**", "Tex_Ground_Day.png"), recursive=True)][0].replace("Day.png", "%s.png")
lows = build()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "out", "rocks.blend"))
preview(lows)
