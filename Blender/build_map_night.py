"""Remparts de la carte NUIT (Apocalyptique, boîte fermée) : terre désolée, falaises de basalte, arbres morts, cristaux de mana.

Identité (arène du menu « nuit ») : terre désolée, faille d'énergie, cristaux, arbres morts. Les cristaux ne poussent QU'ICI, hors de la zone
jouable, par grappes rares au pied des falaises (pas au sol, pas de lueur diffuse). Aucun rouge.
Lancer dans Blender (MCP) :  exec(open(r'C:/Users/jules/My project/Aether Storm Survivor/Blender/build_map_night.py', encoding='utf-8').read())
"""
import sys, importlib, math
sys.path.insert(0, r"C:/Users/jules/My project/Aether Storm Survivor/Blender")
import map_kit
importlib.reload(map_kit)
from map_kit import *

reset_scene()
PALETTE.clear(); CATALOG.clear()
mat("Nt_RockLow", "#10121C"); mat("Nt_RockMid", "#2C3350"); mat("Nt_RockTop", "#58628A")
mat("Nt_RockMid2", "#262C45"); mat("Nt_RockTop2", "#48517A")
mat("Nt_WoodLow", "#14111C"); mat("Nt_WoodMid", "#2C2636"); mat("Nt_WoodTop", "#463E54")
mat("Nt_CrystalLow", "#3A30A0", "#3A30A0", 0.25); mat("Nt_CrystalMid", "#6A5AE4", "#5B4CE0", 0.55); mat("Nt_CrystalTop", "#B0A6FF", "#8E82FF", 0.7)
ROCK = ("Nt_RockLow", "Nt_RockMid", "Nt_RockTop")
ROCK2 = ("Nt_RockLow", "Nt_RockMid2", "Nt_RockTop2")
WOOD = ("Nt_WoodLow", "Nt_WoodMid", "Nt_WoodTop")
CRYS = ("Nt_CrystalLow", "Nt_CrystalMid", "Nt_CrystalTop")
TAU = math.pi * 2


def rock_low(name, length, seed):
    """Crête rocheuse basse : bord visible de la boîte. Continue, 0,8-1,5 m (côté sud de la caméra elle ne doit pas cacher le joueur)."""
    p = Piece(name, "Night", seed); r = p.rng
    x = -length / 2 + 0.7
    while x < length / 2 - 0.2:
        rx = r.uniform(0.9, 1.4)
        p.blob((x, r.uniform(-0.2, 0.2), 0.0), (rx, r.uniform(0.85, 1.1), r.uniform(0.9, 1.45)), r.choice((ROCK, ROCK2)), subdiv=1, amp=0.28, low_h=0.4,
               rot_z=r.uniform(0, 3))
        x += rx * 1.05
    for i in range(6):
        side = r.choice((-1, 1))
        p.blob((r.uniform(-length / 2 + 0.3, length / 2 - 0.3), side * r.uniform(0.9, 1.15), 0.0),
               (r.uniform(0.2, 0.4), r.uniform(0.2, 0.35), r.uniform(0.15, 0.3)), ROCK, subdiv=1, amp=0.3)
    return p.finish()


def spire(p, loc, r0, r1, h, lean=(0.0, 0.0), segs=5, low_h=1.2):
    r = p.rng
    p.cyl(loc, r0, r1, h, r.choice((ROCK, ROCK2)), segs=segs, rot=(lean[0], lean[1], r.uniform(0, 1)), jitter=0.11, low_h=low_h)


def cliff(name, length, seed, tall=1.0, mesa=False):
    p = Piece(name, "Night", seed); r = p.rng
    n = int(length / 2.0)
    for i in range(n + 1):
        x = -length / 2 + 1.0 + i * (length - 2.0) / max(1, n)
        p.blob((x, r.uniform(-0.3, 0.3), 0.0), (r.uniform(1.5, 2.0), r.uniform(1.4, 2.0), r.uniform(1.3, 1.9)), r.choice((ROCK, ROCK2)), subdiv=1, amp=0.25, low_h=0.6)
    if mesa:
        p.box((0, 0, 0.3), (length * 0.7, 2.6, 2.2 * tall), ROCK, bevel=0.3, wear=0.12, jitter=0.05, top_jitter=0.35, low_h=0.8, rot_z=0.02)
    for i in range(n + 1):
        x = -length / 2 + 0.9 + i * (length - 1.8) / max(1, n) + r.uniform(-0.4, 0.4)
        h = r.uniform(3.2, 5.6) * tall
        spire(p, (x, r.uniform(-0.6, 0.6), 0.2), r.uniform(1.0, 1.4), r.uniform(0.1, 0.28), h, lean=(r.uniform(-0.18, 0.18), r.uniform(-0.18, 0.18)))
    return p.finish()


def tall_spire(name, seed):
    p = Piece(name, "Night", seed); r = p.rng
    for i in range(3):
        a = i * TAU / 3 + r.uniform(0, 1)
        p.blob((math.cos(a) * 1.3, math.sin(a) * 1.3, 0), (1.5, 1.4, 1.2), ROCK, subdiv=1, amp=0.25, low_h=0.6)
    spire(p, (0, 0, 0.2), 1.6, 0.14, 7.6, lean=(0.05, -0.04), low_h=1.6)
    spire(p, (1.5, 0.6, 0.2), 1.0, 0.25, 4.6, lean=(-0.1, 0.12))
    spire(p, (-1.4, -0.4, 0.2), 0.9, 0.25, 3.4, lean=(0.1, -0.15))
    return p.finish()


def crystals(name, seed, count, h_range, r_range, spread):
    p = Piece(name, "Night", seed); r = p.rng
    for i in range(3):
        a = i * TAU / 3 + r.uniform(0, 1)
        p.blob((math.cos(a) * spread * 0.9, math.sin(a) * spread * 0.9, 0), (spread * 0.75, spread * 0.7, spread * 0.45), r.choice((ROCK, ROCK2)), subdiv=1, amp=0.28, low_h=0.35)
    for i in range(count):
        a = i * TAU / count + r.uniform(-0.4, 0.4)
        d = spread * r.uniform(0.0, 0.7) * (0 if i == 0 else 1)
        h = r.uniform(*h_range) * (1.0 if i else 1.3)
        rr = r.uniform(*r_range) * (1.0 if i else 1.2)
        tilt = r.uniform(0.0, 0.38) * (0 if i == 0 else 1)
        p.crystal((math.cos(a) * d, math.sin(a) * d, 0.1), h, rr, CRYS, tilt=(math.sin(a) * -tilt, math.cos(a) * tilt), rot_z=r.uniform(0, 1))
    return p.finish()


def boulders(name, seed):
    p = Piece(name, "Night", seed); r = p.rng
    for i in range(5):
        a = r.uniform(0, TAU); d = r.uniform(0, 1.3)
        s = r.uniform(0.8, 1.5)
        p.blob((math.cos(a) * d, math.sin(a) * d, 0), (s, s * 0.9, s * 0.85), r.choice((ROCK, ROCK2)), subdiv=1, amp=0.3, low_h=0.5)
    return p.finish()


def dead_tree(name, seed, segs_n, seg_h, r0):
    p = Piece(name, "Night", seed); r = p.rng
    pos = Vector((0, 0, -0.1))
    rx, ry = r.uniform(-0.12, 0.12), r.uniform(-0.12, 0.12)
    tips = []
    for i in range(segs_n):
        rad = r0 * (1 - i * 0.17)
        rx += r.uniform(-0.18, 0.18); ry += r.uniform(-0.18, 0.18)
        rx = max(-0.5, min(0.5, rx)); ry = max(-0.5, min(0.5, ry))
        p.cyl(tuple(pos), rad, rad * 0.8, seg_h, WOOD, segs=6, rot=(rx, ry, 0), jitter=0.03, low_h=1.0)
        pos = pos + Euler((rx, ry, 0)).to_matrix() @ Vector((0, 0, seg_h * 0.95))
        if i >= 1:
            tips.append((tuple(pos), rad))
    # branches : fines, tordues, vers le haut puis l'extérieur
    for (bp, rad) in tips:
        for k in range(r.choice((2, 3))):
            yaw = r.uniform(0, TAU)
            lean = r.uniform(0.7, 1.15)
            L = r.uniform(1.8, 3.0)
            p.cyl(bp, rad * 0.42, rad * 0.1, L, WOOD, segs=5, rot=(math.sin(yaw) * -lean, math.cos(yaw) * lean, 0), low_h=0.0)
            tip = Vector(bp) + Euler((math.sin(yaw) * -lean, math.cos(yaw) * lean, 0)).to_matrix() @ Vector((0, 0, L * 0.92))
            for j in range(2):
                y2 = yaw + r.uniform(-0.9, 0.9); l2 = lean + r.uniform(-0.3, 0.5)
                p.cyl(tuple(tip), rad * 0.16, rad * 0.04, L * 0.5, WOOD, segs=4, rot=(math.sin(y2) * -l2, math.cos(y2) * l2, 0), low_h=0.0)
    # racines
    for k in range(4):
        a = k * TAU / 4 + r.uniform(-0.3, 0.3)
        p.cyl((math.cos(a) * 0.15, math.sin(a) * 0.15, 0.05), r0 * 0.5, r0 * 0.1, 1.5, WOOD, segs=5, rot=(math.sin(a) * -1.2, math.cos(a) * 1.2, 0), low_h=0.0)
    return p.finish()


pieces = [
    rock_low("Night_RockLow_A", 6.0, 11),
    rock_low("Night_RockLow_B", 4.5, 12),
    rock_low("Night_RockLow_C", 6.0, 13),
    cliff("Night_Cliff_A", 8.0, 21),
    cliff("Night_Cliff_B", 7.0, 22, tall=0.85),
    cliff("Night_Cliff_C", 8.0, 23, tall=1.15),
    tall_spire("Night_Spire", 24),
    crystals("Night_Crystal_S", 31, 4, (0.9, 1.5), (0.2, 0.3), 0.8),
    crystals("Night_Crystal_M", 32, 6, (1.6, 2.8), (0.3, 0.45), 1.2),
    crystals("Night_Crystal_L", 33, 8, (2.6, 4.6), (0.4, 0.6), 1.7),
    boulders("Night_Boulders", 41),
    dead_tree("Night_DeadTree_A", 51, 4, 1.7, 0.46),
    dead_tree("Night_DeadTree_B", 52, 3, 1.6, 0.4),
    dead_tree("Night_DeadTree_C", 53, 5, 1.5, 0.42),
]
layout_row(pieces, 1.8)
export_all("Night", pieces)
for k, v in CATALOG.items():
    print(k, "min", v["min"], "max", v["max"], "tris", v["tris"])
