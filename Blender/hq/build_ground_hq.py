"""Détails AU SOL des cartes, version HQ (2026-12-19) - remplace build_map_day.py (jugé « bien trop simple »).
Chaque pièce : haute définition (formes usées, éclats) + matériau peint -> version jeu (~1-5 k triangles) avec albedo +
normal map cuites (1024). Tout reste plat (<= ~0,12 m) : on marche dessus, ça ne gêne pas la vue.
Lancement (arrière-plan, ne touche pas au Blender ouvert) :
  blender -b --factory-startup --python build_ground_hq.py -- Day      (ou Dusk / Night)
Sortie : Assets/Game/3D Models/Maps/HQ/<Kit>/<Pièce>.fbx + _albedo.png + _normal.png, et aperçu Blender/hq/out/sheet_<Kit>.png
Unity : menu « Aether/Maps/Construire les détails au sol HQ » (MapKitSetup.BuildGroundHQ)."""
import bpy, sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hq_kit as K

KIT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "Day"
ONLY = sys.argv[sys.argv.index("--") + 2:] if "--" in sys.argv else []
PROJECT = r"C:/Users/jules/My project/Aether Storm Survivor"
OUT = os.path.join(PROJECT, "Assets/Game/3D Models/Maps/HQ", KIT)
PREV = os.path.join(os.path.dirname(os.path.abspath(__file__)), "out")
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)

PAL = {
    'day_stone': dict(stone=[(0.16, 0.13, 0.10), (0.26, 0.21, 0.15), (0.36, 0.30, 0.21)], edge=(0.62, 0.55, 0.40),
                      moss=[(0.12, 0.22, 0.04), (0.36, 0.52, 0.10)], moss_amount=0.7),
    'day_pebble': dict(stone=[(0.17, 0.18, 0.18), (0.27, 0.28, 0.27), (0.40, 0.40, 0.37)], edge=(0.72, 0.72, 0.66),
                       moss=[(0.10, 0.17, 0.04), (0.30, 0.42, 0.08)], moss_amount=0.25, noise=3.5),
}


def finish(parts, name):
    for p in parts:
        K.apply_all(p)
    high = K.join(parts, name + "_high")
    K.cut_below_ground(high)
    return high


S = 3.2   # 3e passe : compositions de 3-5 m, lisibles à la distance de la caméra ; échelle au sol (2e passe : à l'échelle du sol peint, tuile de 15 m) - la hauteur ne change pas


def stones_high(name, specs, pal_key, seed):
    """specs : liste (x, y, rx, ry, h, rot, nverts, irr). Une seule matière peinte."""
    r = random.Random(seed)
    parts = []
    for i, (x, y, rx, ry, h, rot, nv, irr) in enumerate(specs):
        x, y, rx, ry = x * S, y * S, rx * S, ry * S
        parts.append(K.slab_high("%s_%d" % (name, i), rx, ry, h, (x, y, 0), rot, seed=seed * 31 + i, nverts=nv, irr=irr,
                                 bevel=min(0.03, h * 0.35), chip=0.024 if rx > 0.3 else 0.01,
                                 wobble=0.02 if rx > 0.3 else 0.01, sink=h - r.uniform(0.035, 0.055)))
    high = finish(parts, name)
    high.data.materials.clear(); high.data.materials.append(K.painted_mat(name + "_paint", PAL[pal_key]))
    return high


# ------------------------------------------------------------------ pièces du JOUR (Modéré)
def day_slabs_a():
    r = random.Random(7)
    sl = [(-0.55, 0.30, 0.42, 0.30), (0.32, 0.44, 0.34, 0.36), (0.05, -0.32, 0.46, 0.27), (-0.82, -0.42, 0.27, 0.27),
          (0.90, -0.22, 0.24, 0.31), (-0.18, 1.00, 0.29, 0.22)]
    specs = [(x, y, a, b, r.uniform(0.07, 0.09), r.uniform(-0.5, 0.5), r.randint(6, 9), 0.22) for x, y, a, b in sl]
    for i in range(6):
        t = r.uniform(0, 6.28); d = r.uniform(1.05, 1.4); s = r.uniform(0.06, 0.10)
        specs.append((math.cos(t) * d, math.sin(t) * d, s, s * 0.8, 0.07, t, 6, 0.3))
    return stones_high("Day_Slabs_A", specs, 'day_stone', 7), 0.012


def day_slabs_b():
    """Bout d'ancien chemin : dalles alignées en courbe, certaines manquantes."""
    r = random.Random(21)
    specs = []
    for i in range(7):
        t = i / 6.0
        x = -1.4 + 2.8 * t; y = 0.35 * math.sin(t * 3.2)
        for side in (-1, 1):
            if r.random() < 0.25:
                continue
            specs.append((x + r.uniform(-0.05, 0.05), y + side * 0.24 + r.uniform(-0.04, 0.04), r.uniform(0.17, 0.22), r.uniform(0.11, 0.14),
                          r.uniform(0.07, 0.09), math.atan2(0.35 * 3.2 * math.cos(t * 3.2) / 2.8, 1) + r.uniform(-0.15, 0.15), r.randint(5, 7), 0.15))
    return stones_high("Day_Slabs_B", specs, 'day_stone', 21), 0.012


def day_pebbles():
    r = random.Random(33)
    specs = []
    for i in range(16):
        t = r.uniform(0, 6.28); d = r.uniform(0, 1.1) ** 0.8; s = r.uniform(0.07, 0.19)
        specs.append((math.cos(t) * d * 1.2, math.sin(t) * d * 0.9, s, s * r.uniform(0.6, 0.85), r.uniform(0.05, 0.08), t, 10, 0.1))
    return stones_high("Day_Pebbles", specs, 'day_pebble', 33), 0.007


def day_stone_circle():
    r = random.Random(45)
    specs = [(0, 0, 0.34, 0.30, 0.08, 0.3, 8, 0.12)]
    for i in range(10):
        t = i / 10 * 6.283 + r.uniform(-0.08, 0.08); d = 1.15 + r.uniform(-0.05, 0.05)
        specs.append((math.cos(t) * d, math.sin(t) * d, r.uniform(0.17, 0.21), r.uniform(0.12, 0.15), r.uniform(0.08, 0.10), t, r.randint(5, 7), 0.15))
    pal = dict(PAL['day_stone']); pal['moss_amount'] = 0.85
    PAL['day_circle'] = pal
    return stones_high("Day_StoneCircle", specs, 'day_circle', 45), 0.012


def flower_clump(name, seed, petal, petal2, heart, n_flowers, radius):
    r = random.Random(seed)
    radius *= S
    m_pet = K.flat_mat(name + "_petal", petal, petal2, edge=0.35)
    m_heart = K.flat_mat(name + "_heart", heart, (heart[0] * 0.8, heart[1] * 0.7, heart[2] * 0.5))
    m_leaf = K.flat_mat(name + "_leaf", (0.07, 0.16, 0.03), (0.20, 0.34, 0.06), edge=0.2)
    parts = []
    for i in range(int(n_flowers * 2.2)):
        t = r.uniform(0, 6.28); d = r.uniform(0, radius); ln = r.uniform(0.07, 0.11) * S * 0.8
        parts.append(K.blob("%s_lf%d" % (name, i), (ln, ln * 0.3, 0.015), (math.cos(t) * d, math.sin(t) * d, 0.008),
                            (r.uniform(-0.1, 0.1), r.uniform(-0.12, 0.05), r.uniform(0, 6.28)), m_leaf, (10, 5)))
    for i in range(n_flowers):
        t = r.uniform(0, 6.28); d = r.uniform(0, radius); fr = r.uniform(0.045, 0.065) * 3.2
        cx, cy, cz = math.cos(t) * d, math.sin(t) * d, r.uniform(0.03, 0.06)
        a0 = r.uniform(0, 6.28)
        for k in range(5):
            a = a0 + k * 1.2566
            parts.append(K.blob("%s_p%d_%d" % (name, i, k), (fr * 0.55, fr * 0.30, fr * 0.05),
                                (cx + math.cos(a) * fr * 0.55, cy + math.sin(a) * fr * 0.55, cz), (0, -0.18, a), m_pet, (10, 5)))
        parts.append(K.blob("%s_h%d" % (name, i), (fr * 0.28, fr * 0.28, fr * 0.16), (cx, cy, cz + fr * 0.08), (0, 0, 0), m_heart, (10, 6)))
    return finish(parts, name)


def day_flowers_a():
    return flower_clump("Day_Flowers_A", 51, (0.85, 0.82, 0.70), (0.95, 0.93, 0.85), (0.95, 0.65, 0.08), 26, 0.45), 1.0


def day_flowers_b():
    return flower_clump("Day_Flowers_B", 52, (0.48, 0.34, 0.72), (0.62, 0.50, 0.85), (0.95, 0.80, 0.25), 22, 0.40), 1.0


def day_flowers_c():
    return flower_clump("Day_Flowers_C", 53, (0.95, 0.72, 0.10), (1.0, 0.85, 0.30), (0.55, 0.30, 0.05), 28, 0.50), 1.0


def day_mush_ring():
    r = random.Random(61)
    m_cap = K.flat_mat("Day_Mush_cap", (0.48, 0.16, 0.05), (0.72, 0.30, 0.08), spots=((0.92, 0.86, 0.70), 28), edge=0.3)
    m_stem = K.flat_mat("Day_Mush_stem", (0.80, 0.74, 0.60), (0.90, 0.85, 0.72))
    m_leaf = K.flat_mat("Day_Mush_leaf", (0.40, 0.22, 0.06), (0.62, 0.40, 0.10), edge=0.2)
    parts = []
    n = 17
    for i in range(n):
        t = i / n * 6.283 + r.uniform(-0.12, 0.12); d = (0.85 + r.uniform(-0.08, 0.08)) * S
        x, y = math.cos(t) * d, math.sin(t) * d
        cr = r.uniform(0.06, 0.09) * S; sh = r.uniform(0.03, 0.045)
        parts.append(K.cyl("st%d" % i, cr * 0.32, sh + 0.01, (x, y, -0.005), m_stem, 10))
        parts.append(K.blob("cap%d" % i, (cr, cr, min(0.085, cr * 0.3)), (x, y, sh), (r.uniform(-0.15, 0.15), r.uniform(-0.15, 0.15), 0), m_cap, (18, 9)))
        for _ in range(r.randint(1, 2)):   # petits voisins
            a = r.uniform(0, 6.28); c2 = cr * 0.45
            parts.append(K.cyl("st%db" % i, c2 * 0.32, 0.02, (x + math.cos(a) * cr * 1.3, y + math.sin(a) * cr * 1.3, -0.005), m_stem, 8))
            parts.append(K.blob("cap%db" % i, (c2, c2, c2 * 0.35), (x + math.cos(a) * cr * 1.3, y + math.sin(a) * cr * 1.3, 0.018), (0, 0, 0), m_cap, (14, 7)))
    for i in range(14):   # feuilles mortes au milieu
        t = r.uniform(0, 6.28); d = r.uniform(0, 0.6) * S; ln = r.uniform(0.05, 0.08) * S
        parts.append(K.blob("lf%d" % i, (ln, ln * 0.45, 0.006), (math.cos(t) * d, math.sin(t) * d, 0.006), (r.uniform(-0.2, 0.2), r.uniform(-0.2, 0.2), r.uniform(0, 6.28)), m_leaf, (12, 6)))
    return finish(parts, "Day_MushRing"), 0.4


def day_ruin_floor():
    r = random.Random(77)
    specs = []
    n = 7; step = 0.27   # x S = 0,86 m -> ~6 m de côté
    for i in range(n):
        for j in range(n):
            cx, cy = (i - (n - 1) / 2) * step, (j - (n - 1) / 2) * step
            d = math.hypot(cx, cy) / (step * n * 0.5)
            if r.random() < 0.12 + 0.55 * d * d:   # bords effilochés : plus de dalles manquantes loin du centre
                continue
            if r.random() < 0.3:   # dalle cassée en 2
                for k in (-1, 1):
                    specs.append((cx + k * step * 0.22, cy + k * step * 0.05, step * 0.26, step * 0.36, r.uniform(0.07, 0.09),
                                  r.uniform(-0.12, 0.12), r.randint(5, 6), 0.12))
            else:
                specs.append((cx + r.uniform(-0.01, 0.01), cy + r.uniform(-0.01, 0.01), step * 0.66, step * 0.66, r.uniform(0.07, 0.09),
                              0.785 + r.uniform(-0.06, 0.06), 4, 0.04))
    pal = dict(PAL['day_stone']); pal['moss_amount'] = 0.75
    PAL['day_ruin'] = pal
    return stones_high("Day_RuinFloor", specs, 'day_ruin', 77), 0.01


PAL['road'] = dict(stone=[(0.22, 0.18, 0.12), (0.33, 0.27, 0.18), (0.45, 0.38, 0.26)], edge=(0.66, 0.58, 0.42),
                  moss=[(0.12, 0.22, 0.04), (0.34, 0.48, 0.10)], moss_amount=0.45, noise=3.0)


def road_segment(name, seed):
    """Tronçon de l'ancienne voie (6 x 3 m) : pavés irréguliers en rangs décalés, usés, manquants ; plus clairsemés sur les
    bords et vers les extrémités (les tronçons se chevauchent d'1 m en jeu et s'y fondent)."""
    r = random.Random(seed)
    parts = []
    L, W, c = 6.0, 3.0, 0.40
    rows = int(W / c)
    for j in range(rows):
        y = -W / 2 + (j + 0.5) * W / rows
        off = (j % 2) * c * 0.5
        x = -L / 2 + off + r.uniform(0, 0.1)
        while x < L / 2:
            w = c * r.uniform(0.8, 1.2)
            ex = abs(x) / (L / 2); ey = abs(y) / (W / 2)
            keep = 0.92 - 0.75 * max(0, ex - 0.6) / 0.4 - 0.55 * ey ** 3
            if r.random() < keep:
                h = r.uniform(0.07, 0.09)
                parts.append(K.slab_high("%s_%d" % (name, len(parts)), w * 0.56, c * 0.55, h, (x + w / 2, y + r.uniform(-0.03, 0.03), 0),
                                         r.uniform(-0.08, 0.08), seed=seed * 1000 + len(parts), nverts=r.randint(5, 7), irr=0.12,
                                         bevel=0.025, chip=0.012, wobble=0.01, sink=h - r.uniform(0.02, 0.045) - 0.012 * ey, depth=6))
            x += w
    high = finish(parts, name)
    high.data.materials.clear(); high.data.materials.append(K.painted_mat(name + "_paint", PAL['road']))
    return high


def road_a(): return road_segment("Road_A", 101), 0.02
def road_b(): return road_segment("Road_B", 202), 0.02
def road_c(): return road_segment("Road_C", 303), 0.02


PIECES = {
    'Road': [road_a, road_b, road_c],
    'Day': [day_ruin_floor, day_slabs_a, day_slabs_b, day_pebbles, day_stone_circle, day_flowers_a, day_flowers_b, day_flowers_c, day_mush_ring],
}
GROUND_TEX = {'Road': "Tex_Ground_Day.png", 'Day': "Tex_Ground_Day.png", 'Dusk': "Tex_Ground_Dusk.png", 'Night': "Tex_Ground_Night.png"}

# ------------------------------------------------------------------ fabrication
K.clear_scene()
K.setup_cycles(16)
done = []
for fn in PIECES[KIT]:
    if ONLY and fn.__name__ not in ONLY:
        continue
    keep = set(done)
    for o in list(bpy.data.objects):
        if o not in keep:
            bpy.data.objects.remove(o, do_unlink=True)
    high, ratio = fn()
    name = high.name[:-5]
    low = K.bake_piece(high, name, OUT, ratio=ratio)
    K.export_piece(low, OUT)
    print("PIECE", name, "tris", K.tris(low), "h", round(max(v.co.z for v in low.data.vertices), 3))
    bpy.data.objects.remove(high, do_unlink=True)
    low.location = (100 + len(done) * 10, 100, 0)   # hors du champ de l'AO des cuissons suivantes
    done.append(low)

# ------------------------------------------------------------------ planche d'aperçu (caméra du jeu : ortho, 65°)
sc = bpy.context.scene
cols = 3
for i, o in enumerate(done):
    o.location = ((i % cols) * 12 - 12, -(i // cols) * 9 + 9, 0)
bpy.ops.mesh.primitive_plane_add(size=1); g = bpy.context.active_object; g.scale = (60, 60, 1)
gm = bpy.data.materials.new("ground"); gm.use_nodes = True; nt = gm.node_tree
gb = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'); gt = nt.nodes.new('ShaderNodeTexImage')
gp = os.path.join(PROJECT, "Assets/Game/Assets 2D/Textures", GROUND_TEX[KIT])
if os.path.exists(gp):
    gt.image = bpy.data.images.load(gp)
    gmap = nt.nodes.new('ShaderNodeMapping'); gmap.inputs['Scale'].default_value = (4, 4, 1)   # 60 m / 15 m
    gtc = nt.nodes.new('ShaderNodeTexCoord'); nt.links.new(gtc.outputs['UV'], gmap.inputs[0]); nt.links.new(gmap.outputs[0], gt.inputs[0])
    nt.links.new(gt.outputs['Color'], gb.inputs['Base Color'])
g.data.materials.append(gm)
cam = bpy.data.cameras.new("cam"); cam.type = 'ORTHO'; cam.ortho_scale = 23 * 16 / 9 * 1.0
co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
co.rotation_euler = (math.radians(25), 0, 0)
co.location = (0, 0 - 40 * math.sin(math.radians(25)), 40 * math.cos(math.radians(25)))
sun = bpy.data.lights.new("sun", 'SUN'); sun.energy = 3.5; so = bpy.data.objects.new("sun", sun)
sc.collection.objects.link(so); so.rotation_euler = (math.radians(40), math.radians(15), math.radians(30))
sc.world = sc.world or bpy.data.worlds.new("w"); sc.world.use_nodes = True
bg = next(n for n in sc.world.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (0.5, 0.55, 0.6, 1); bg.inputs[1].default_value = 0.6
sc.view_settings.view_transform = 'Standard'
sc.render.resolution_x = 1600; sc.render.resolution_y = 900
sc.cycles.samples = 32
sc.render.filepath = os.path.join(PREV, "sheet_%s.png" % KIT)
bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PREV, "ground_hq_%s.blend" % KIT))
print("DONE", len(done))
