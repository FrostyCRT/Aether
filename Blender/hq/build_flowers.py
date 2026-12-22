"""Fleurs des 3 cartes (2026-12-21) - « c'est toujours les mêmes, varier la quantité et les couleurs ».
4 espèces (marguerite, bouton d'or, cosmos rose, lavande) x 2 tailles de touffe (S, L). Pas de rouge (zones de danger) ni de vert vif (soins).
Pétales et feuilles = petites surfaces courbes ; couleurs = dégradés (racine -> pointe) dans une petite texture, une ligne par matière.
  blender -b --python Blender/hq/build_flowers.py   -> FBX + textures dans 3D Models/Maps/HQ/Nature, aperçu out/flowers.png
Ensuite dans Unity : menu « Aether/Maps/Construire les détails au sol HQ »."""
import bpy, bmesh, math, os, random, sys, glob
import numpy as np
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import hq_kit as K
ROOT = os.path.dirname(os.path.dirname(HERE))
OUT = os.path.join(ROOT, "Assets", "Game", "3D Models", "Maps", "HQ", "Nature")
RES, ROWS = 256, 8
LEAF = [((.17, .25, .12), (.40, .52, .24)), ((.20, .28, .12), (.52, .60, .28)), ((.15, .24, .14), (.33, .47, .27))]
# lignes (sRGB, racine -> pointe) : 0-2 pétales (3 nuances), 3 coeur, 4-6 feuilles, 7 pétale sombre (dessous)
SPECIES = {
    "Daisy":    dict(pet=[((.80, .78, .66), (.97, .96, .91)), ((.76, .76, .68), (.93, .94, .92)), ((.84, .78, .64), (.98, .94, .84))], heart=((.80, .47, .07), (.98, .80, .22))),
    "Butter":   dict(pet=[((.80, .56, .08), (.97, .87, .36)), ((.76, .52, .08), (.94, .81, .28)), ((.84, .64, .14), (.99, .92, .50))], heart=((.55, .33, .05), (.85, .58, .12))),
    "Cosmos":   dict(pet=[((.62, .27, .45), (.93, .64, .77)), ((.66, .34, .50), (.96, .76, .84)), ((.55, .22, .42), (.86, .52, .70))], heart=((.70, .45, .08), (.97, .82, .30))),
    "Lavender": dict(pet=[((.34, .25, .55), (.66, .55, .87)), ((.30, .22, .50), (.57, .46, .80)), ((.40, .31, .60), (.76, .67, .93))], heart=((.30, .22, .45), (.50, .40, .70))),
}


def atlas(name, sp):
    rows = [*sp['pet'], sp['heart'], *LEAF, tuple(tuple(c * .6 for c in k) for k in sp['pet'][0])]
    px = np.ones((RES, RES, 4), np.float32); t = np.linspace(0, 1, RES)[None, :, None]; h = RES // ROWS
    for i, (a, b) in enumerate(rows):
        v = np.linspace(-1, 1, h)[:, None, None]
        shade = 1 - .16 * np.abs(v) ** 3 - .10 * np.exp(-(v / .12) ** 2)        # bord et nervure un peu plus sombres
        px[i * h:(i + 1) * h, :, :3] = (np.array(a) * (1 - t ** .8) + np.array(b) * t ** .8) * shade
    img = bpy.data.images.new(name + "_albedo", RES, RES); img.pixels[:] = px.ravel()
    img.filepath_raw = os.path.join(OUT, name + "_albedo.png"); img.file_format = 'PNG'; img.save(); return img


class Builder:
    def __init__(s, seed): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new("UVMap"); s.r = random.Random(seed)

    def blade(s, M, ln, w, row, rise, droop, profile, nl=5, notch=0.0):
        """Surface courbe le long de +X : profil de largeur, monte de `rise` puis retombe de `droop`, creusée en gouttière."""
        g = []
        for i in range(nl + 1):
            t = i / nl; ww = w * profile(t); line = []
            for j in (-1, 0, 1):
                x = ln * (t - (notch * t ** 4 if j == 0 else 0))
                z = rise * math.sin(t * math.pi * .5) - droop * t * t + (0.12 * ww * abs(j))
                line.append((s.bm.verts.new(M @ Vector((x, j * ww, z))), (0.02 + .96 * t, (row + .5 + j * .44) / ROWS)))
            g.append(line)
        for a, b in zip(g, g[1:]):
            for j in range(2):
                q = [a[j], b[j], b[j + 1], a[j + 1]]; f = s.bm.faces.new([v for v, _ in q]); f.smooth = True
                for lp, (_, c) in zip(f.loops, q): lp[s.uv].uv = c

    def dome(s, M, rad, h, row):
        rings = []
        for i, (k, z) in enumerate(((1, 0), (.8, .6), (.45, .92))):
            rings.append([s.bm.verts.new(M @ Vector((math.cos(a) * rad * k, math.sin(a) * rad * k, h * z))) for a in [j * math.tau / 9 for j in range(9)]])
        top = s.bm.verts.new(M @ Vector((0, 0, h)))
        def face(vs, us):
            f = s.bm.faces.new(vs); f.smooth = True
            for lp, u in zip(f.loops, us): lp[s.uv].uv = (u, (row + .3) / ROWS)
        for i in range(2):
            for j in range(9): face([rings[i][j], rings[i][(j + 1) % 9], rings[i + 1][(j + 1) % 9], rings[i + 1][j]], [.1 + .4 * i] * 2 + [.5 + .4 * i] * 2)
        for j in range(9): face([rings[2][j], rings[2][(j + 1) % 9], top], (.8, .8, .98))


def at(x, y, z, yaw, tilt=0.0, tdir=0.0):
    return Matrix.Translation((x, y, z)) @ Matrix.Rotation(tilt, 4, Vector((math.cos(tdir), math.sin(tdir), 0))) @ Matrix.Rotation(yaw, 4, 'Z')


THIN = lambda t: .35 + .65 * math.sin(min(1, t * 1.15) * math.pi * .62) if t < .97 else .45
ROUND = lambda t: .28 + .78 * math.sin((t ** .8) * math.pi * .72) if t < .97 else .62
LEAFP = lambda t: max(.02, math.sin((.12 + .88 * t) * math.pi) ** .8)


def head(b, kind, x, y, z, s):
    r = b.r; yaw = r.uniform(0, 6.28); tilt = r.uniform(.05, .32); td = r.uniform(0, 6.28); row = r.randrange(3)
    n, ln, w, prof, rise, droop, hr, hh, notch = {
        "Daisy": (r.randint(12, 14), .165, .026, THIN, .02, .035, .052, .030, 0), "Butter": (5, .105, .056, ROUND, .055, .012, .026, .024, 0),
        "Cosmos": (8, .185, .050, ROUND, .035, .040, .036, .026, .10)}[kind]
    for k in range(n):
        M = at(x, y, z, 0, tilt, td) @ Matrix.Rotation(yaw + k * math.tau / n + r.uniform(-.06, .06), 4, 'Z') @ Matrix.Translation((hr * .55 * s, 0, .004 * (k % 2)))
        b.blade(M, ln * s * r.uniform(.92, 1.05), w * s, row, rise * s, droop * s, prof, 4, notch)
    b.dome(at(x, y, z, 0, tilt, td) @ Matrix.Translation((0, 0, .012 * s)), hr * s, hh * s, 3)


def spike(b, ang, x, y, ln, s):
    """Épi de lavande couché vers l'extérieur : petits fleurons en rangs serrés, de plus en plus petits."""
    r = b.r; d = Vector((math.cos(ang), math.sin(ang), 0)); n = 9
    b.blade(at(x, y, .03, ang), ln * .55, .008, 5, .09 * s, 0, lambda t: 1, 3)
    for i in range(n):
        t = i / (n - 1); p = Vector((x, y, .03)) + d * ln * (.42 + .58 * t); z = .03 + .09 * s + .05 * t; k = (1 - .55 * t) * s
        for q in (-1.0, 0, 1.0):
            b.blade(at(p.x, p.y, z + (.012 if q == 0 else 0), ang + q * .95 + r.uniform(-.2, .2)), .075 * k, .024 * k, r.randrange(3), .02, .0, ROUND, 2)


def build(kind, size, seed):
    name = "Fl_%s_%s" % (kind, size); b = Builder(seed); r = b.r; big = size == "L"
    R = .46 if big else .20; nf = {"Daisy": (8, 3), "Butter": (15, 6), "Cosmos": (6, 2), "Lavender": (13, 6)}[kind][0 if big else 1]
    for i in range(34 if big else 15):                                             # feuillage en rosette
        a = i * 2.39996 + r.uniform(-.3, .3); d = R * (.5 if kind == 'Lavender' else .75) * math.sqrt((i + .5) / (34 if big else 15)); thin = kind in ("Cosmos", "Lavender")
        b.blade(at(math.cos(a) * d, math.sin(a) * d, .004, a + r.uniform(-.6, .6)), r.uniform(.17, .28), .016 if thin else .034, 4 + r.randrange(3), .07, .05, LEAFP, 4)
    if kind == "Lavender":
        for i in range(nf):
            a = 1.35 + ((i + .5) / nf - .5) * 2.1 + r.uniform(-.22, .22)              # gerbe penchée d'un côté (une étoile faisait « soleil »)
            spike(b, a, r.uniform(-R, R) * .55, -R * .75 + r.uniform(-.3, .45) * R, R * r.uniform(.75, 1.25) + .16, 1.15)
    else:
        pts = []; gap = {"Daisy": .27, "Butter": .165, "Cosmos": .33}[kind]
        for _ in range(4000):                                                      # têtes réparties sans se recouvrir
            if len(pts) == nf: break
            a, d = r.uniform(0, 6.28), R * math.sqrt(r.random()) * (1.12 if big else 1.25)
            p = (math.cos(a) * d, math.sin(a) * d)
            if all(math.dist(p, q) > gap for q in pts): pts.append(p)
        for p in pts: head(b, kind, *p, r.uniform(.09, .15), r.uniform(.85, 1.12))
    me = bpy.data.meshes.new(name); b.bm.to_mesh(me); b.bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    img = atlas(name, SPECIES[kind]); m = bpy.data.materials.new(name); m.use_nodes = True
    bs = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); tx = m.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = img
    m.node_tree.links.new(tx.outputs[0], bs.inputs['Base Color']); bs.inputs['Roughness'].default_value = 1; me.materials.append(m)
    # faces vues du dessus : toutes vers le haut (rendu simple face dans Unity)
    bm = bmesh.new(); bm.from_mesh(me); bm.normal_update()
    bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.z < 0]); bm.to_mesh(me); bm.free()
    K.export_piece(o, OUT); print("FLOWER", name, K.tris(o), "tris", [round(x, 2) for x in o.dimensions]); return o


K.clear_scene(); K.setup_cycles(24); sc = bpy.context.scene; sc.view_settings.view_transform = 'Standard'
objs = [build(k, s, 100 + 7 * i + (3 if s == "S" else 0) + (1000 if k == "Cosmos" else 0)) for i, k in enumerate(SPECIES) for s in ("L", "S")]
for i, o in enumerate(objs): o.location = (-3 + (i // 2) * 2, .55 if i % 2 == 0 else -.6, 0)
bpy.ops.mesh.primitive_plane_add(size=30); g = bpy.context.active_object
for l in g.data.uv_layers.active.data: l.uv = l.uv * 2
m = bpy.data.materials.new("g"); m.use_nodes = True; tx = m.node_tree.nodes.new('ShaderNodeTexImage')
tx.image = bpy.data.images.load(glob.glob(os.path.join(ROOT, "Assets", "**", "Tex_Ground_Day.png"), recursive=True)[0])
bs = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'); m.node_tree.links.new(tx.outputs[0], bs.inputs['Base Color']); bs.inputs['Roughness'].default_value = 1; g.data.materials.append(m)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 8.4; t = math.radians(65); cam.location = (0, -20 * math.cos(t), 20 * math.sin(t)); cam.rotation_euler = (math.radians(25), 0, 0)
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sc.collection.objects.link(sun); sun.rotation_euler = (math.radians(38), math.radians(22), 0); sun.data.energy = 2.6; sun.data.color = (1, .93, .78)
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; bg = next(n for n in w.node_tree.nodes if n.type == 'BACKGROUND'); bg.inputs[0].default_value = (1, 1, 1, 1); bg.inputs[1].default_value = .55
sc.render.resolution_x, sc.render.resolution_y = 1600, 640; sc.render.filepath = os.path.join(HERE, "out", "flowers.png")
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "out", "flowers.blend")); bpy.ops.render.render(write_still=True)
