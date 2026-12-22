"""Barrières de l'arène de boss (2026-12-22) - Modéré (4 côtés) et Violent (gauche + droite) : la terre se soulève pour fermer
l'arène quand le boss arrive, et retombe à sa mort. Roche NATURELLE (aucun cristal, aucune lueur, aucun rouge) : éperons
taillés et penchés (sortis de terre), crêtes basses (côté bas de l'écran : ne doivent jamais cacher le héros), cailloux.
Même méthode que les rochers du sol (build_rocks.py) : haute définition -> version jeu cuite (albedo peint + normal map).
  blender -b --python Blender/hq/build_arena.py            -> FBX + textures dans 3D Models/Maps/HQ/Arena, aperçu out/arena_*.png
Ensuite dans Unity : menu « Aether/Maps/Construire les détails au sol HQ ».
"""
import bpy, bmesh, math, os, random, sys
from mathutils import Vector, Matrix, noise
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import hq_kit as K

ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(ROOT, "Assets", "Game", "3D Models", "Maps", "HQ", "Arena")
os.makedirs(OUT, exist_ok=True)
PREVIEW_ONLY = "--preview" in sys.argv


def rock_mesh(seed, planes, top_tilt=0.6, smooth=2, mound=False):
    """Bloc de roche à arêtes vives dans le cube unité (-1..1) : icosphère bosselée, puis taillée par des plans (faces planes nettes,
    surtout verticales = cassures), sommet cassé en biais, très peu adouci, strates horizontales en relief.
    mound=True : bourrelet de terre (doux, pas taillé)."""
    r = random.Random(seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=6, radius=1.0)
    off = Vector((r.uniform(-50, 50), r.uniform(-50, 50), r.uniform(-50, 50)))
    cuts = []
    if not mound:
        for i in range(planes):
            z = r.uniform(-0.15, 0.30); t = i * 2.39996 + r.uniform(-0.6, 0.6); q = math.sqrt(max(0, 1 - z * z))
            cuts.append((Vector((math.cos(t) * q, math.sin(t) * q, z)).normalized(), r.uniform(0.62, 0.86)))
        # sommet cassé : 1 grand plan oblique + 1 petit éclat
        cuts.append((Vector((r.uniform(-top_tilt, top_tilt), r.uniform(-top_tilt * 0.5, top_tilt * 0.5), 1)).normalized(), r.uniform(0.55, 0.75)))
        cuts.append((Vector((r.choice((-1, 1)) * r.uniform(0.8, 1.4), r.uniform(-0.4, 0.4), 1)).normalized(), r.uniform(0.70, 0.85)))
    for v in bm.verts:
        p = v.co.copy()
        p *= 1 + (0.10 if not mound else 0.22) * noise.noise(p * 1.3 + off)
        for n, d in cuts:
            e = p.dot(n) - d
            if e > 0:
                p -= n * e
        v.co = p
    for _ in range(smooth if not mound else 12):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.normal_update()
    for v in bm.verts:
        p = v.co + off
        if mound:
            v.co += v.normal * (0.05 * noise.noise(p * 4) + 0.02 * noise.noise(p * 11))
        else:
            # strates : rainures horizontales irrégulières (roche litée) + petits éclats
            band = math.sin(p.z * 15 + noise.noise(p * 1.7) * 4)
            v.co += v.normal * (0.016 * noise.noise(p * 3.6) + 0.007 * noise.noise(p * 12) - 0.020 * max(0.0, band) ** 6)
    return bm


def place(bm, sx, sy, sz, loc, rot_z=0.0, lean=(0.0, 0.0), sink=0.15):
    """Met le bloc unité à l'échelle (demi-axes sx, sy ; hauteur sz au-dessus du sol), l'enfonce de sink, le penche puis le pose.
    lean[0] > 0 : le sommet part vers +Y (l'extérieur de l'arène) ; lean[1] : penché de côté."""
    for v in bm.verts:
        v.co = Vector((v.co.x * sx, v.co.y * sy, (v.co.z + 1) * 0.5 * (sz + sink) - sink))
    m = Matrix.Translation(Vector(loc)) @ Matrix.Rotation(rot_z, 4, 'Z') @ Matrix.Rotation(-lean[0], 4, 'X') @ Matrix.Rotation(lean[1], 4, 'Y')
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)


def to_object(bm, name):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    return o


# ---------------------------------------------------------------------------------------------------------------------------
# Pièces : une rangée de DALLES de roche litée sorties de terre en biais (penchées vers l'extérieur, comme soulevées par la poussée),
# qui se chevauchent comme des écailles, posées sur un bourrelet de terre retournée, quelques éclats tombés devant.
# Repère : X = le long de la barrière, Y = profondeur (+Y = vers l'EXTÉRIEUR de l'arène), Z = haut. Longueur ~3,6 m (pas de pose).
# ---------------------------------------------------------------------------------------------------------------------------
def shelf_piece(name, seed, h, length=3.6, rows=2, lean=(0.35, 0.65)):
    """h = longueur des plus grandes dalles (la hauteur visible est plus faible : elles sont couchées vers l'extérieur)."""
    r = random.Random(seed)
    bms = []
    # terre retournée : bourrelet bas et étroit, caché en partie sous les dalles
    for k in range(3):
        bm = rock_mesh(seed * 5 + 3 + k, 0, mound=True)
        place(bm, length * r.uniform(0.22, 0.30), r.uniform(0.45, 0.62) * (1.0 if h > 2.0 else 0.8), r.uniform(0.10, 0.16), ((k - 1) * length * 0.33, 0.15, 0), r.uniform(-0.2, 0.2), (0, 0), sink=0.3)
        bms.append(bm)
    for row in range(rows):
        x = -length * 0.5 + (0.0 if row == 0 else r.uniform(0.3, 0.8))
        y = 0.45 if row == 0 else -0.10
        hmul = 1.0 if row == 0 else 0.60
        while x < length * 0.5 - 0.2:
            big = r.random() < 0.35
            w = r.uniform(0.70, 1.05) if big else r.uniform(0.32, 0.60)
            hh = h * hmul * (r.uniform(0.85, 1.0) if big else r.uniform(0.50, 0.90))
            th = r.uniform(0.13, 0.22)
            bm = rock_mesh(seed * 31 + len(bms) * 7, r.randint(9, 13), top_tilt=r.uniform(0.5, 1.2))
            place(bm, w, th, hh, (x + w * 0.85, y + r.uniform(-0.12, 0.12), 0), r.uniform(-0.28, 0.28),
                  (r.uniform(*lean), r.uniform(-0.22, 0.22)))
            bms.append(bm)
            x += w * r.uniform(1.35, 1.75) + (r.uniform(0.2, 0.6) if r.random() < 0.2 else 0.0)
    # éclats tombés devant (côté arène)
    for k in range(r.randint(2, 4)):
        s = r.uniform(0.10, 0.22) * (1.0 if h > 1.6 else 0.8)
        bm = rock_mesh(seed * 97 + k, 9, top_tilt=0.9)
        place(bm, s * 1.3, s, s * 1.1, (r.uniform(-length * 0.45, length * 0.45), r.uniform(-0.95, -0.6), 0), r.uniform(0, 6),
              (r.uniform(-0.3, 0.3), r.uniform(-0.3, 0.3)), sink=0.05)
        bms.append(bm)
    return finish(name, bms)


def outcrop_piece(name, seed, h):
    """Pièce de coin / point fort : 3-4 grandes dalles en éventail autour d'un centre (comme un bouquet de roche soulevé)."""
    r = random.Random(seed)
    bms = []
    bm = rock_mesh(seed * 5 + 3, 0, mound=True)
    place(bm, 1.2, 0.8, 0.16, (0, 0.25, 0), 0, (0, 0), sink=0.3); bms.append(bm)
    n = r.randint(3, 4)
    for i in range(n):
        a = (i - (n - 1) / 2) * 0.42 + r.uniform(-0.1, 0.1)   # éventail
        hh = h * (1.0 - abs(i - (n - 1) / 2) * 0.22) * r.uniform(0.85, 1.0)
        w = r.uniform(0.40, 0.55); th = r.uniform(0.22, 0.30)
        bm = rock_mesh(seed * 13 + i, r.randint(10, 13), top_tilt=r.uniform(0.6, 1.1))
        place(bm, w, th, hh, (math.sin(a) * 0.9, 0.3 + (1 - math.cos(a)) * 0.6, 0), a * 0.8, (r.uniform(0.35, 0.6), a * 0.55))
        bms.append(bm)
    for k in range(3):
        s = r.uniform(0.12, 0.24)
        bm = rock_mesh(seed * 71 + k, 9)
        place(bm, s * 1.3, s, s * 1.1, (r.uniform(-1.2, 1.2), r.uniform(-0.9, -0.5), 0), r.uniform(0, 6), (r.uniform(-0.3, 0.3), 0.2), sink=0.05)
        bms.append(bm)
    return finish(name, bms)


def stone_piece(name, seed, h, w):
    """Éclat isolé (dalle cassée plantée de biais), à semer devant la barrière."""
    r = random.Random(seed)
    bms = []
    bm = rock_mesh(seed * 5 + 3, 0, mound=True)
    place(bm, w * 0.9, w * 0.6, 0.08, (0, 0, 0), 0, (0, 0), sink=0.2); bms.append(bm)
    bm = rock_mesh(seed, 11, top_tilt=1.0)
    place(bm, w, w * 0.45, h, (0, 0, 0), r.uniform(0, 6), (r.uniform(0.2, 0.4), r.uniform(-0.2, 0.2))); bms.append(bm)
    if r.random() < 0.7:
        s = w * 0.45
        bm = rock_mesh(seed + 5, 9)
        place(bm, s, s * 0.7, h * 0.4, (w * 1.0, -w * 0.35, 0), r.uniform(0, 6), (0.2, 0.1)); bms.append(bm)
    return finish(name, bms)


def finish(name, bms):
    objs = [to_object(bm, "%s_b%d" % (name, i)) for i, bm in enumerate(bms)]
    o = K.join(objs, name + "_high")
    K.cut_below_ground(o, 0.0)
    return o


# ---------------------------------------------------------------------------------------------------------------------------
# Peinture : même famille que les rochers du sol (gris chaud, arêtes claires, flancs sombres, mousse dessus, pied humide), avec
# des strates horizontales discrètes et une mousse plus présente en haut des éperons.
# ---------------------------------------------------------------------------------------------------------------------------
def paint(name, size, seed, moss_amount, height):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; N, L = nt.nodes, nt.links
    for n in list(N): N.remove(n)
    out = N.new('ShaderNodeOutputMaterial'); em = N.new('ShaderNodeEmission'); L.new(em.outputs[0], out.inputs['Surface'])
    tc = N.new('ShaderNodeTexCoord'); geo = N.new('ShaderNodeNewGeometry')
    mp = N.new('ShaderNodeMapping'); mp.inputs['Location'].default_value = (seed * 3.1, seed * 1.7, seed); L.new(tc.outputs['Object'], mp.inputs[0])

    def nse(scale, detail=3):
        n = N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
        L.new(mp.outputs[0], n.inputs['Vector']); return n.outputs['Fac']

    def rng(src, a, b, c=0.0, d=1.0):
        n = N.new('ShaderNodeMapRange'); n.interpolation_type = 'SMOOTHSTEP'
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

    sep = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Normal'], sep.inputs[0])
    psep = N.new('ShaderNodeSeparateXYZ'); L.new(geo.outputs['Position'], psep.inputs[0])
    col = mix(rng(nse(2.0 / size), 0.38, 0.62), (0.215, 0.200, 0.168), (0.315, 0.292, 0.242))
    # strates : bandes horizontales irrégulières, à peine plus claires / plus sombres
    strata = N.new('ShaderNodeTexWave'); strata.wave_type = 'BANDS'; strata.bands_direction = 'Z'
    strata.inputs['Scale'].default_value = 1.6 / max(0.6, height); strata.inputs['Distortion'].default_value = 6; strata.inputs['Detail'].default_value = 2
    L.new(mp.outputs[0], strata.inputs['Vector'])
    col = mix(rng(strata.outputs['Fac'], 0.55, 0.95, 0, 0.28), col, (0.40, 0.372, 0.315))
    col = mix(rng(strata.outputs['Fac'], 0.25, 0.02, 0, 0.22), col, (0.12, 0.112, 0.098))
    col = mix(rng(nse(7 / size, 2), 0.55, 0.62, 0, 0.30), col, (0.40, 0.375, 0.32))
    col = mix(rng(sep.outputs['Z'], 0.25, 0.92, 0, 0.60), col, (0.52, 0.48, 0.39))             # faces du dessus claires
    col = mix(rng(sep.outputs['Z'], 0.55, 0.0, 0, 0.45), col, (0.090, 0.088, 0.085))          # flancs plus sombres (volume)
    col = mix(rng(geo.outputs['Pointiness'], 0.515, 0.56, 0, 0.55), col, (0.70, 0.67, 0.58))  # arêtes usées
    ao = N.new('ShaderNodeAmbientOcclusion'); ao.samples = 16; ao.only_local = True
    ao.inputs['Distance'].default_value = 0.30 * size
    # mousse : plaques sur le dessus, dans les creux et vers le haut des éperons
    top = math_('MULTIPLY', rng(sep.outputs['Z'], 0.30, 0.95), 0.20)
    hi = math_('MULTIPLY', rng(psep.outputs['Z'], height * 0.35, height * 0.95), 0.06)
    f = math_('ADD', math_('ADD', nse(1.8 / size, 4), top), hi)
    lo = 0.80 - 0.26 * moss_amount
    mcol = mix(rng(nse(5 / size, 2), 0.3, 0.7), (0.120, 0.155, 0.045), (0.185, 0.222, 0.064))
    col = mix(rng(f, lo - 0.03, lo + 0.09, 0, 0.85), col, mcol)
    # terre retournée au pied (bourrelet + bas des dalles) : brun chaud, mottes plus sombres, fondu vers l'herbe
    earth = mix(rng(nse(6 / size, 3), 0.40, 0.65), (0.105, 0.075, 0.048), (0.170, 0.125, 0.080))
    col = mix(rng(psep.outputs['Z'], 0.24, 0.10), col, earth)
    col = mix(rng(psep.outputs['Z'], 0.10, 0.0, 0, 0.55), col, (0.060, 0.070, 0.035))
    col = mix(1.0, col, mix(rng(ao.outputs['AO'], 0.15, 0.9), (0.30, 0.31, 0.36), (1, 1, 1)), 'MULTIPLY')
    L.new(col, em.inputs['Color'])
    return m


BLADE_V = 0.92


def blade_strip(img):
    import numpy as np
    n = img.size[0]; px = np.array(img.pixels[:], dtype=np.float32).reshape(n, n, 4)
    y0 = int(n * BLADE_V) + 2
    rows = [((0.30, 0.36, 0.19), (0.52, 0.58, 0.32)), ((0.35, 0.40, 0.20), (0.64, 0.66, 0.36)), ((0.27, 0.35, 0.21), (0.46, 0.55, 0.33))]
    t = np.linspace(0, 1, n)[None, :, None]
    h = (n - y0) // 3
    for k, (a, b) in enumerate(rows):
        y1 = n if k == 2 else y0 + (k + 1) * h
        px[y0 + k * h:y1, :, :3] = np.array(a) * (1 - t) + np.array(b) * t
    px[..., 3] = 1
    img.pixels[:] = px.ravel(); img.update(); img.save()


def add_blades(low, seed, tufts, scale=1.0):
    """Touffes d'herbe au pied (l'herbe repousse contre la roche) : brins effilés courbés vers l'extérieur de la pièce."""
    r = random.Random(seed * 7 + 1)
    rim = [v.co.copy() for v in low.data.vertices if v.co.z < 0.02]
    if not rim: return
    cx = sum(v.x for v in rim) / len(rim); cy = sum(v.y for v in rim) / len(rim)
    bm = bmesh.new(); bm.from_mesh(low.data); uvl = bm.loops.layers.uv.active
    base = r.uniform(0, math.tau)
    for k in range(tufts):
        ang = base + k * math.tau / tufts + r.uniform(-0.4, 0.4)
        d = Vector((math.cos(ang), math.sin(ang), 0))
        c = max(rim, key=lambda q: (q.x - cx) * d.x + (q.y - cy) * d.y - 0.6 * abs((q.x - cx) * d.y - (q.y - cy) * d.x))
        big = r.uniform(0.85, 1.3) * scale
        for j in range(r.randint(6, 10)):
            aa = ang + r.uniform(-1.05, 1.05); dd = Vector((math.cos(aa), math.sin(aa), 0)); sd = Vector((-dd.y, dd.x, 0))
            ln = r.uniform(0.18, 0.38) * big; w = r.uniform(0.020, 0.032) * big; row = r.randrange(3)
            root = Vector((c.x, c.y, 0)) - d * 0.04 + sd * r.uniform(-0.09, 0.09); bend = r.uniform(-0.25, 0.25)
            pts = []
            for i, (t, ww, z) in enumerate(((0, 0.8, 0.0), (0.4, 1.0, 0.08), (0.75, 0.6, 0.12), (1.0, 0.0, 0.10))):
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


# nom : (fabrique, args, résolution texture, triangles visés, touffes, mousse)
PIECES = {
    # hautes (haut de l'écran et côtés) : 2 rangées de dalles
    "Ar_High_A": (shelf_piece, (101, 2.7), 1024, 3600, 6, 0.55),
    "Ar_High_B": (shelf_piece, (117, 2.4), 1024, 3600, 6, 0.45),
    "Ar_High_C": (shelf_piece, (133, 2.9), 1024, 3600, 6, 0.65),
    # basses (bas de l'écran, côté caméra : ne cachent jamais le héros) : 1 rangée, plus couchée
    "Ar_Low_A": (shelf_piece, (211, 1.55, 3.6, 2, (0.55, 0.85)), 1024, 2400, 5, 0.50),
    "Ar_Low_B": (shelf_piece, (227, 1.7, 3.6, 2, (0.55, 0.85)), 1024, 2400, 5, 0.40),
    "Ar_Low_C": (shelf_piece, (243, 1.4, 3.6, 2, (0.55, 0.85)), 1024, 2400, 6, 0.60),
    # coins et points forts
    "Ar_Crag_A": (outcrop_piece, (401, 3.0), 1024, 3200, 6, 0.55),
    "Ar_Crag_B": (outcrop_piece, (419, 2.7), 1024, 3200, 6, 0.50),
    # éclats isolés
    "Ar_Shard_A": (stone_piece, (311, 0.80, 0.45), 512, 1100, 3, 0.45),
    "Ar_Shard_B": (stone_piece, (327, 0.55, 0.34), 512, 900, 3, 0.55),
}


def build(names=None):
    K.clear_scene(); K.setup_cycles(24)
    bpy.context.scene.view_settings.view_transform = 'Standard'
    lows = {}
    for name, (fab, args, res, budget, tufts, moss) in PIECES.items():
        if names and name not in names: continue
        hi = fab(name, *args)
        dims = hi.dimensions
        size = max(dims.x, dims.y) * 0.5
        hi.data.materials.append(paint(name + "_paint", size, args[0], moss, dims.z))
        low = K.bake_piece(hi, name, OUT, ratio=min(1.0, budget / K.tris(hi)), res=res, uv_top=BLADE_V - 0.02)
        add_blades(low, args[0], tufts, 1.0 if dims.z > 0.6 else 0.75)
        blade_strip(bpy.data.images[name + '_albedo'])
        K.export_piece(low, OUT)
        print("ARENA", name, K.tris(low), "tris", [round(d, 2) for d in low.dimensions])
        lows[name] = low
    return lows


import glob
GROUND = [p for p in glob.glob(os.path.join(ROOT, "Assets", "**", "Tex_Ground_Day.png"), recursive=True)][0].replace("Day.png", "%s.png")


def preview(lows, tag=""):
    """Coin d'arène vu par la caméra du jeu (orthographique, inclinée à 65°) : côté haut en éperons, côté bas en crêtes basses,
    coin arrondi, + silhouette de héros (1,8 m) pour l'échelle."""
    sc = bpy.context.scene
    keep = set(lows.values())
    for o in list(sc.objects):
        if o not in keep: bpy.data.objects.remove(o, do_unlink=True)
    for o in keep: o.hide_set(False); o.hide_render = False; o.location = (0, 0, 100)
    r = random.Random(5)
    insts = []

    def put(name, x, y, rot, s=1.0):
        src = lows[name]
        o = src.copy(); o.data = src.data; sc.collection.objects.link(o)
        o.location = (x, y, 0); o.rotation_euler = (0, 0, rot); o.scale = (s, s, s); insts.append(o)

    # arène : demi-largeur 9 (aperçu), coin arrondi rayon 4 en haut à droite ; mur du haut à y = +5, mur de droite à x = +9
    H, W, RC = 5.0, 9.0, 4.0
    spires = ["Ar_High_A", "Ar_High_B", "Ar_High_C"]
    ridges = ["Ar_Low_A", "Ar_Low_B", "Ar_Low_C"]
    # haut : éperons (et une crête de temps en temps), orientés +Y vers l'extérieur
    x = -14
    while x < W - RC:
        n = r.choice(spires)
        put(n, x, H + 1.0 + r.uniform(-0.3, 0.4), r.uniform(-0.3, 0.3), r.uniform(0.9, 1.12)); x += r.uniform(3.0, 3.4)
    # coin arrondi
    cx, cy = W - RC, H - RC
    for k in range(4):
        a = math.radians(90 - (k + 0.5) * 90 / 4)
        n = r.choice(["Ar_Crag_A", "Ar_Crag_B"] if k in (1, 2) else spires)
        put(n, cx + math.cos(a) * (RC + 1.0), cy + math.sin(a) * (RC + 1.0), a - math.pi / 2 + r.uniform(-0.25, 0.25), r.uniform(0.9, 1.1))
    # droite : éperons, extérieur = +X
    y = cy
    while y > -9:
        n = r.choice(spires)
        put(n, W + 1.0 + r.uniform(-0.3, 0.4), y, -math.pi / 2 + r.uniform(-0.3, 0.3), r.uniform(0.9, 1.12)); y -= r.uniform(3.0, 3.4)
    # cailloux devant (côté arène), épars
    for k in range(5):
        put(r.choice(["Ar_Shard_A", "Ar_Shard_B"]), r.uniform(-13, 8), H + r.uniform(-0.6, 0.0), r.uniform(0, 6), r.uniform(0.6, 1.0))
    # bas : crêtes basses seulement (y = -7 : côté caméra)
    x = -14
    while x < W:
        put(r.choice(ridges), x, -7.0 - 1.0 + r.uniform(-0.3, 0.3), math.pi + r.uniform(-0.3, 0.3), r.uniform(0.85, 1.05)); x += r.uniform(3.0, 3.4)
    for o in keep: o.location = (0, 0, -100)
    # héros (repère d'échelle)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.35, depth=1.8, location=(0, 0, 0.9)); hero = bpy.context.active_object
    hm = bpy.data.materials.new("hero"); hm.use_nodes = True
    next(n for n in hm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (0.25, 0.4, 0.8, 1)
    hero.data.materials.append(hm)
    bpy.ops.mesh.primitive_plane_add(size=80); g = bpy.context.active_object
    for l in g.data.uv_layers.active.data: l.uv = l.uv * 5
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = 26; t = math.radians(65)
    cam.location = (-1.5, -1.0 - 30 * math.cos(t), 30 * math.sin(t)); cam.rotation_euler = (math.radians(90 - 65), 0, 0)
    cam.data.clip_end = 200
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(38), math.radians(22), 0); sun.data.angle = 0.03
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    sc.cycles.samples = 32
    for tier, col, e, amb in (("Day", (1, .93, .78), 2.6, .55), ("Dusk", (1, .78, .55), 2.2, .45)):
        m = bpy.data.materials.new("g" + tier); m.use_nodes = True; nt = m.node_tree
        tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = bpy.data.images.load(GROUND % tier)
        bs = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); nt.links.new(tx.outputs[0], bs.inputs['Base Color']); bs.inputs['Roughness'].default_value = 1
        g.data.materials.clear(); g.data.materials.append(m)
        sun.data.color = col; sun.data.energy = e
        bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[1].default_value = amb; bg.inputs[0].default_value = (1, 1, 1, 1)
        sc.render.filepath = os.path.join(HERE, "out", "arena_%s%s.png" % (tier, tag)); bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    lows = build()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "out", "arena.blend"))
    preview(lows)
