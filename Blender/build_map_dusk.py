"""Remparts de la carte CRÉPUSCULE (Violent, tunnel) : ruines d'un ancien domaine + arbres d'automne.

Identité (arène du menu « crépuscule ») : temple en ruine, arbres d'automne, pierre chaude. Aucun rouge (réservé aux zones à esquiver),
aucune lueur. Pièces : murets bas (bord du tunnel), colonnes, arche brisée, gravats, arbres, buissons.
Lancer dans Blender (MCP) :  exec(open(r'C:/Users/jules/My project/Aether Storm Survivor/Blender/build_map_dusk.py', encoding='utf-8').read())
"""
import sys, importlib, math
sys.path.insert(0, r"C:/Users/jules/My project/Aether Storm Survivor/Blender")
import map_kit
importlib.reload(map_kit)
from map_kit import *

reset_scene()
PALETTE.clear(); CATALOG.clear()
mat("Dk_StoneLow", "#463F34"); mat("Dk_StoneMid", "#756B5A"); mat("Dk_StoneTop", "#9C9078")
mat("Dk_MossLow", "#55602F"); mat("Dk_MossMid", "#6F7C3C"); mat("Dk_MossTop", "#93A04E")
mat("Dk_BarkLow", "#3B2A1E"); mat("Dk_BarkMid", "#5E432D"); mat("Dk_BarkTop", "#7A5A3E")
mat("Dk_LeafLow", "#74441F"); mat("Dk_LeafMid", "#A06428"); mat("Dk_LeafTop", "#C49042")
mat("Dk_LeafMid2", "#8E5A26"); mat("Dk_LeafTop2", "#B07C36")
STONE = ("Dk_StoneLow", "Dk_StoneMid", "Dk_StoneTop")
MOSS = ("Dk_MossLow", "Dk_MossMid", "Dk_MossTop")
BARK = ("Dk_BarkLow", "Dk_BarkMid", "Dk_BarkTop")
LEAF = ("Dk_LeafLow", "Dk_LeafMid", "Dk_LeafTop")
LEAF2 = ("Dk_LeafLow", "Dk_LeafMid2", "Dk_LeafTop2")
TAU = math.pi * 2


def wall_low(name, length, seed, stub=False):
    """Muret bas : bord visible du tunnel. Continu, haut 0,8-1,5 m, sommet cassé, gravats au pied. Jamais plus haut que ~1,6 m
    (côté sud de la caméra il ne doit pas cacher le joueur)."""
    p = Piece(name, "Dusk", seed); r = p.rng
    x = -length / 2
    while x < length / 2 - 0.3:
        w = min(r.uniform(1.0, 1.5), length / 2 - x)
        h = r.uniform(0.75, 1.5)
        p.box((x + w / 2, r.uniform(-0.08, 0.08), 0), (w + 0.1, 1.25 + r.uniform(-0.1, 0.12), h), STONE,
              rot_z=r.uniform(-0.05, 0.05), jitter=0.035, top_jitter=0.14, low_h=0.3)
        if r.random() < 0.28:
            p.blob((x + w / 2 + r.uniform(-0.2, 0.2), r.uniform(-0.25, 0.25), h - 0.05), (w * 0.38, 0.38, 0.12), MOSS, subdiv=1, amp=0.2)
        x += w - 0.04
    if stub:   # extrémité plus haute, éboulée
        p.box((length / 2 - 0.55, 0, 0), (1.0, 1.2, 1.7), STONE, jitter=0.04, top_jitter=0.2, low_h=0.3)
    for i in range(5):
        side = r.choice((-1, 1))
        p.blob((r.uniform(-length / 2 + 0.4, length / 2 - 0.4), side * r.uniform(0.75, 0.95), 0.0),
               (r.uniform(0.25, 0.45), r.uniform(0.25, 0.4), r.uniform(0.18, 0.3)), STONE, subdiv=1, amp=0.25)
    return p.finish()


def column_tall(name, seed):
    p = Piece(name, "Dusk", seed); r = p.rng
    p.box((0, 0, 0), (1.35, 1.35, 0.42), STONE, jitter=0.03, low_h=0.3)
    p.cyl((0, 0, 0.42), 0.52, 0.43, 3.3, STONE, segs=10, bevel=0.07, jitter=0.02, low_h=1.1)
    p.box((0, 0, 3.72), (1.2, 1.2, 0.38), STONE, rot_z=0.15, jitter=0.03, top_jitter=0.12, low_h=3.8)
    p.blob((0.42, 0.05, 1.4), (0.3, 0.3, 1.0), MOSS, subdiv=1, amp=0.25, squash_bottom=False)   # lierre
    p.blob((-0.1, 0.4, 0.45), (0.5, 0.35, 0.3), MOSS, subdiv=1, amp=0.2)
    for i in range(4):
        a = r.uniform(0, TAU)
        p.blob((math.cos(a) * 1.1, math.sin(a) * 1.0, 0), (r.uniform(0.3, 0.55), r.uniform(0.3, 0.5), r.uniform(0.2, 0.35)), STONE, subdiv=1, amp=0.25)
    return p.finish()


def column_broken(name, seed):
    p = Piece(name, "Dusk", seed); r = p.rng
    p.box((0, 0, 0), (1.35, 1.35, 0.4), STONE, jitter=0.03, low_h=0.3)
    v = p.cyl((0, 0, 0.4), 0.52, 0.46, 1.7, STONE, segs=10, bevel=0.07, jitter=0.02, low_h=1.0)
    for vv in v:                                  # cassure en biais
        if vv.co.z > 1.9:
            vv.co.z += (vv.co.x * 0.55) - 0.1 + r.uniform(-0.06, 0.06)
    p.cyl((1.5, 0.7, 0.46), 0.46, 0.46, 1.5, STONE, segs=10, bevel=0.07, rot=(0, math.pi / 2, 0.35), low_h=0.3, center=True)   # tambour couché
    p.cyl((-1.3, -0.8, 0.44), 0.44, 0.44, 0.9, STONE, segs=10, bevel=0.06, rot=(0, math.pi / 2, -0.6), low_h=0.3, center=True)
    p.blob((0.35, -0.15, 0.9), (0.28, 0.28, 0.7), MOSS, subdiv=1, amp=0.25, squash_bottom=False)
    for i in range(4):
        a = r.uniform(0, TAU)
        p.blob((math.cos(a) * 1.6, math.sin(a) * 1.1, 0), (r.uniform(0.25, 0.5), r.uniform(0.25, 0.4), r.uniform(0.15, 0.3)), STONE, subdiv=1, amp=0.25)
    return p.finish()


def arch(name, seed):
    p = Piece(name, "Dusk", seed); r = p.rng
    R = 2.35
    for sx in (-1, 1):
        p.box((sx * R, 0, 0), (1.15, 1.25, 3.5 + (0.0 if sx < 0 else -0.5)), STONE, jitter=0.03, top_jitter=0.1, low_h=1.0)
        p.box((sx * R, 0, 0), (1.45, 1.55, 0.45), STONE, jitter=0.03, low_h=0.3)
    cz = 3.5
    n = 9
    for i in range(n):
        a = math.pi - (i + 0.5) * math.pi / n                       # de gauche (180°) à droite (0°)
        if i in (5, 6):                                              # clé et claveau manquants : arche brisée
            continue
        cx, z = math.cos(a) * R, cz + math.sin(a) * R
        p.box((cx, 0, z), (0.92, 1.25, 0.8), STONE, tilt=(0.0, math.pi / 2 - a), jitter=0.03, low_h=0.0, pivot='center')
    p.box((1.0, 0.9, 0.0), (0.95, 1.1, 0.7), STONE, rot_z=0.5, tilt=(0.05, 0.0), jitter=0.04, low_h=0.3)   # claveaux tombés
    p.box((-0.4, -1.0, 0.0), (0.9, 0.9, 0.55), STONE, rot_z=-0.4, jitter=0.04, low_h=0.3)
    p.blob((-R, 0.1, 3.6), (0.6, 0.55, 0.3), MOSS, subdiv=1, amp=0.2)
    p.blob((-R + 0.55, 0.0, 1.8), (0.3, 0.3, 1.3), MOSS, subdiv=1, amp=0.25, squash_bottom=False)
    for i in range(5):
        a = r.uniform(0, TAU)
        p.blob((math.cos(a) * 2.2, math.sin(a) * 1.0, 0), (r.uniform(0.3, 0.55), r.uniform(0.3, 0.45), r.uniform(0.18, 0.32)), STONE, subdiv=1, amp=0.25)
    return p.finish()


def rubble(name, seed, n=8, spread=1.7):
    p = Piece(name, "Dusk", seed); r = p.rng
    for i in range(n):
        a = r.uniform(0, TAU); d = r.uniform(0, spread) * (1.0 - i / (n * 1.6))
        s = r.uniform(0.45, 0.95)
        if r.random() < 0.4:
            p.box((math.cos(a) * d, math.sin(a) * d, 0), (s * 1.2, s, s * 0.8), STONE, rot_z=r.uniform(0, 3), tilt=(r.uniform(-.2, .2), r.uniform(-.2, .2)), jitter=0.06, low_h=0.3)
        else:
            p.blob((math.cos(a) * d, math.sin(a) * d, 0), (s, s * 0.9, s * 0.75), STONE, subdiv=1, amp=0.3)
    p.blob((0.2, 0.1, 0.55), (0.9, 0.7, 0.2), MOSS, subdiv=1, amp=0.2)
    return p.finish()


def tree(name, seed, trunk_h, crown, spread, tall):
    p = Piece(name, "Dusk", seed); r = p.rng
    lean = r.uniform(-0.06, 0.06)
    p.cyl((0, 0, -0.1), 0.46, 0.24, trunk_h, BARK, segs=7, rot=(lean, 0.04, 0), jitter=0.02, low_h=0.8)
    for k in range(3):
        yaw = k * TAU / 3 + r.uniform(-0.3, 0.3)
        p.cyl((0, 0, trunk_h * 0.62), 0.17, 0.08, 1.9, BARK, segs=6, rot=(math.sin(yaw) * -0.75, math.cos(yaw) * 0.75, 0), low_h=0.5)
    p.blob((0, 0, trunk_h + 0.4), (crown, crown * 0.95, crown * 0.68), LEAF, subdiv=2, amp=0.16, low_h=trunk_h + 0.2, squash_bottom=False)
    n = 4 + int(r.random() * 3)
    for i in range(n):
        a = i * TAU / n + r.uniform(-0.3, 0.3)
        d = spread * r.uniform(0.7, 1.0)
        z = trunk_h + 0.2 + r.uniform(-0.2, 0.9) * tall
        c = crown * r.uniform(0.62, 0.8)
        p.blob((math.cos(a) * d, math.sin(a) * d, z), (c, c, c * 0.7), r.choice((LEAF, LEAF2)), subdiv=2, amp=0.18, low_h=trunk_h + 0.2, squash_bottom=False)
    p.blob((r.uniform(-.3, .3), r.uniform(-.3, .3), trunk_h + 0.4 + crown * 0.75 * tall), (crown * 0.62, crown * 0.62, crown * 0.46), LEAF2, subdiv=2, amp=0.16, low_h=trunk_h + 0.2, squash_bottom=False)
    for i in range(3):   # racines / feuilles mortes au pied
        a = r.uniform(0, TAU)
        p.blob((math.cos(a) * 0.9, math.sin(a) * 0.9, 0), (0.5, 0.4, 0.1), LEAF, subdiv=1, amp=0.2)
    return p.finish()


def bush(name, seed):
    p = Piece(name, "Dusk", seed); r = p.rng
    for i in range(4):
        a = i * TAU / 4 + r.uniform(-0.4, 0.4)
        c = r.uniform(0.7, 1.05)
        p.blob((math.cos(a) * 0.7, math.sin(a) * 0.7, 0.35), (c, c, c * 0.75), r.choice((LEAF, LEAF2)), subdiv=2, amp=0.18, low_h=0.5, squash_bottom=False)
    p.blob((0, 0, 0.55), (0.9, 0.9, 0.7), LEAF, subdiv=2, amp=0.18, low_h=0.5, squash_bottom=False)
    return p.finish()


pieces = [
    wall_low("Dusk_WallLow_A", 6.0, 11),
    wall_low("Dusk_WallLow_B", 4.2, 12, stub=True),
    wall_low("Dusk_WallLow_C", 6.0, 13),
    column_tall("Dusk_Column_Tall", 21),
    column_broken("Dusk_Column_Broken", 22),
    arch("Dusk_Arch", 23),
    rubble("Dusk_Rubble_A", 31),
    rubble("Dusk_Rubble_B", 32, n=6, spread=1.3),
    tree("Dusk_Tree_A", 41, 2.9, 2.1, 1.8, 1.0),
    tree("Dusk_Tree_B", 42, 2.3, 2.3, 2.3, 0.75),
    tree("Dusk_Tree_C", 43, 3.3, 1.8, 1.5, 1.2),
    bush("Dusk_Bush", 51),
]
layout_row(pieces, 1.8)
export_all("Dusk", pieces)
for k, v in CATALOG.items():
    print(k, "min", v["min"], "max", v["max"], "tris", v["tris"])
