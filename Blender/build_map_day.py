"""Détails AU SOL de la carte JOUR (Modéré, carte infinie) - 2026-12-19.

Retour utilisateur : « la carte de Modéré est un peu trop simple » + « la map d'un survivor c'est plat : on doit passer dessus sans
problème, et ça ne doit pas gâcher la vue si on va dessus ». Donc : uniquement des éléments À RAS DU SOL (≤ ~0,12 m), comme un relief
léger du sol : dalles d'un ancien chemin, pierres plates, touffes de fleurs, rond de champignons, cercle de pierres. Aucun cristal,
aucun rouge, aucune lueur. Pas d'ombre portée (réglé côté Unity). Peu nombreux mais soignés (les petits décors procéduraux en
grand nombre avaient été refusés en octobre).
Lancer dans Blender (MCP) :  exec(open(r'C:/Users/jules/My project/Aether Storm Survivor/Blender/build_map_day.py', encoding='utf-8').read())
"""
import sys, importlib, math
sys.path.insert(0, r"C:/Users/jules/My project/Aether Storm Survivor/Blender")
import map_kit
importlib.reload(map_kit)
from map_kit import *

reset_scene()
PALETTE.clear(); CATALOG.clear()
mat("Dy_StoneLow", "#5A5444"); mat("Dy_StoneMid", "#7E7662"); mat("Dy_StoneTop", "#9F967D")   # 2e passe : plus chaud, moins clair
mat("Dy_MossLow", "#4C6530"); mat("Dy_MossMid", "#62813A"); mat("Dy_MossTop", "#7C9E47")
mat("Dy_LeafLow", "#3C5726"); mat("Dy_LeafMid", "#517531"); mat("Dy_LeafTop", "#678F3D")
mat("Dy_PetalWhite", "#F1EDDF"); mat("Dy_PetalYellow", "#EEC54A"); mat("Dy_PetalLilac", "#B7A0DF"); mat("Dy_Heart", "#E3A43A")
mat("Dy_CapLow", "#7A5636"); mat("Dy_CapMid", "#B98B5C"); mat("Dy_CapTop", "#E2C59A"); mat("Dy_Stem", "#E4DAC2")
STONE = ("Dy_StoneLow", "Dy_StoneMid", "Dy_StoneTop")
MOSS = ("Dy_MossLow", "Dy_MossMid", "Dy_MossTop")
LEAF = ("Dy_LeafLow", "Dy_LeafMid", "Dy_LeafTop")
CAP = ("Dy_CapLow", "Dy_CapMid", "Dy_CapTop")
STEM = ("Dy_Stem", "Dy_Stem", "Dy_Stem")
HEART = ("Dy_Heart", "Dy_Heart", "Dy_Heart")
TAU = math.pi * 2


def petal_ramp(c):
    return (c, c, c)


def slabs(name, seed, cols, rows, size=0.62, missing=0.3):
    """Dalles d'un ancien chemin : grille irrégulière de pierres plates enfoncées (dessus à ~6-9 cm), quelques dalles manquantes,
    mousse dans les joints."""
    p = Piece(name, "Day", seed); r = p.rng
    for i in range(cols):
        for j in range(rows):
            if r.random() < missing:
                continue
            w = size * r.uniform(0.8, 1.05); d = size * r.uniform(0.75, 1.0)
            x = (i - (cols - 1) / 2) * size * 1.08 + r.uniform(-0.05, 0.05)
            y = (j - (rows - 1) / 2) * size * 1.08 + (size * 0.5 if i % 2 else 0) + r.uniform(-0.05, 0.05)
            top = r.uniform(0.05, 0.09)
            p.box((x, y, top - 0.14), (w, d, 0.14), STONE, rot_z=r.uniform(-0.12, 0.12), tilt=(r.uniform(-0.03, 0.03), r.uniform(-0.03, 0.03)),
                  jitter=0.012, low_h=-0.02, bevel=0.035, wear=0.012)
    for k in range(int(cols * rows * 0.6)):   # mousse dans les joints : galettes très plates
        a = r.uniform(0, TAU)
        p.blob((r.uniform(-cols, cols) * size * 0.5, r.uniform(-rows, rows) * size * 0.5, 0.0),
               (r.uniform(0.12, 0.22), r.uniform(0.08, 0.14), 0.035), MOSS, subdiv=1, amp=0.25, low_h=-1, rot_z=a)
    return p.finish(floor=-0.1)


def flat_stones(name, seed, n, spread):
    """Galets plats à demi enterrés (≤ 10 cm)."""
    p = Piece(name, "Day", seed); r = p.rng
    for k in range(n):
        a = r.uniform(0, TAU); d = spread * math.sqrt(r.random())
        rx = r.uniform(0.16, 0.42)
        p.blob((math.cos(a) * d, math.sin(a) * d, 0.0), (rx, rx * r.uniform(0.6, 0.9), r.uniform(0.06, 0.1)), STONE, subdiv=2, amp=0.12,
               low_h=0.02, rot_z=r.uniform(0, TAU))
    for k in range(n // 2):
        a = r.uniform(0, TAU); d = spread * math.sqrt(r.random())
        p.blob((math.cos(a) * d, math.sin(a) * d, 0.0), (r.uniform(0.1, 0.18), r.uniform(0.07, 0.12), 0.03), MOSS, subdiv=1, amp=0.25, low_h=-1,
               rot_z=r.uniform(0, TAU))
    return p.finish(floor=-0.1)


def flower(p, x, y, petal, size):
    r = p.rng
    z = r.uniform(0.04, 0.07)
    rot = r.uniform(0, TAU)
    for k in range(5):
        a = rot + k * TAU / 5
        p.blob((x + math.cos(a) * size * 0.55, y + math.sin(a) * size * 0.55, z), (size * 0.5, size * 0.3, 0.012), petal_ramp(petal), subdiv=1,
               amp=0.05, low_h=-1, rot_z=a, squash_bottom=False)
    p.blob((x, y, z + 0.006), (size * 0.3, size * 0.3, 0.018), HEART, subdiv=1, amp=0.05, low_h=-1, squash_bottom=False)


def flowers(name, seed, n, spread, colors):
    """Touffe de fleurs posées dans des feuilles basses (≤ 8 cm)."""
    p = Piece(name, "Day", seed); r = p.rng
    for k in range(n + 6):   # feuilles : rosettes plates
        a = r.uniform(0, TAU); d = spread * math.sqrt(r.random())
        cx, cy = math.cos(a) * d, math.sin(a) * d
        for j in range(4):
            b = r.uniform(0, TAU)
            p.blob((cx + math.cos(b) * 0.07, cy + math.sin(b) * 0.07, 0.01), (0.12, 0.05, 0.015), LEAF, subdiv=1, amp=0.1, low_h=-1, rot_z=b,
                   squash_bottom=False)
    for k in range(n):
        a = r.uniform(0, TAU); d = spread * math.sqrt(r.random())
        flower(p, math.cos(a) * d, math.sin(a) * d, r.choice(colors), r.uniform(0.06, 0.09))
    return p.finish(floor=-0.05)


def mushroom_ring(name, seed, radius, n):
    """Rond de petits champignons (≤ 12 cm) - repère discret."""
    p = Piece(name, "Day", seed); r = p.rng
    for k in range(n):
        a = k * TAU / n + r.uniform(-0.15, 0.15)
        rr = radius * r.uniform(0.9, 1.1)
        x, y = math.cos(a) * rr, math.sin(a) * rr
        h = r.uniform(0.06, 0.09); c = r.uniform(0.09, 0.13)
        p.cyl((x, y, 0), 0.02, 0.016, h, STEM, segs=6)
        p.blob((x, y, h), (c, c, c * 0.55), CAP, subdiv=1, amp=0.08, low_h=h + 0.005)
        if r.random() < 0.35:   # petit voisin
            b = r.uniform(0, TAU)
            p.cyl((x + math.cos(b) * 0.1, y + math.sin(b) * 0.1, 0), 0.014, 0.012, h * 0.6, STEM, segs=6)
            p.blob((x + math.cos(b) * 0.1, y + math.sin(b) * 0.1, h * 0.6), (c * 0.6, c * 0.6, c * 0.33), CAP, subdiv=1, amp=0.08, low_h=h)
    for k in range(6):   # herbe plus sombre (mousse) dans l'anneau
        a = r.uniform(0, TAU)
        p.blob((math.cos(a) * radius, math.sin(a) * radius, 0.0), (0.2, 0.1, 0.025), MOSS, subdiv=1, amp=0.25, low_h=-1, rot_z=a + math.pi / 2)
    return p.finish(floor=-0.05)


def stone_circle(name, seed, radius=1.35):
    """Ancien cercle de pierre au ras du sol : dalle centrale ronde + couronne de pierres courbes, quelques-unes manquantes."""
    p = Piece(name, "Day", seed); r = p.rng
    p.cyl((0, 0, -0.06), 0.62, 0.6, 0.14, STONE, segs=14, bevel=0.03, wear=0.012, low_h=-0.02)
    n = 12
    for k in range(n):
        if r.random() < 0.2:
            continue
        a = k * TAU / n
        w = TAU * radius / n * 0.92
        top = r.uniform(0.05, 0.08)
        p.box((math.cos(a) * radius, math.sin(a) * radius, top - 0.14), (0.42, w, 0.14), STONE, rot_z=a + r.uniform(-0.04, 0.04),
              jitter=0.01, low_h=-0.02, bevel=0.03, wear=0.012)
    for k in range(7):
        a = r.uniform(0, TAU); d = r.uniform(0.7, radius + 0.3)
        p.blob((math.cos(a) * d, math.sin(a) * d, 0.0), (r.uniform(0.12, 0.25), r.uniform(0.08, 0.14), 0.035), MOSS, subdiv=1, amp=0.25, low_h=-1,
               rot_z=a + math.pi / 2)
    return p.finish(floor=-0.1)


W, Y, L = "Dy_PetalWhite", "Dy_PetalYellow", "Dy_PetalLilac"
pieces = [
    slabs("Day_Slabs_A", 11, 3, 2),
    slabs("Day_Slabs_B", 12, 5, 2, missing=0.35),
    slabs("Day_Slabs_C", 13, 2, 4, missing=0.25),
    flat_stones("Day_Stones_A", 21, 5, 0.7),
    flat_stones("Day_Stones_B", 22, 8, 1.1),
    flowers("Day_Flowers_A", 31, 12, 0.6, (W, Y)),
    flowers("Day_Flowers_B", 32, 10, 0.55, (L, W)),
    flowers("Day_Flowers_C", 33, 16, 0.8, (Y, W, L)),
    mushroom_ring("Day_MushRing", 41, 0.8, 10),
    stone_circle("Day_StoneCircle", 51),
]
layout_row(pieces, 1.0)
export_all("Day", pieces)
for k, v in CATALOG.items():
    print(k, "min", v["min"], "max", v["max"], "tris", v["tris"])
