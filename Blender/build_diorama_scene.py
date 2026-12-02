# Diorama de la page Accueil : décor commun aux trois paliers (jour / crépuscule / nuit). 2026-12-02.
import importlib, sys
sys.path.insert(0, r'C:\Users\jules\My project\Aether\Blender')
import diorama_kit as K
import diorama_props as P
import diorama_kit2 as K2
for m in (K, P, K2):
    importlib.reload(m)
import bpy, math, random
from mathutils import Vector

main = bpy.data.scenes['Scene']
bpy.context.window.scene = main
K.reset_scene()
rng = random.Random(11)
coll = bpy.data.collections.new('Diorama')
bpy.context.scene.collection.children.link(coll)

# -------------------------------------------------------------------------------------------------- socle et sol
mats, inner = K.build_plaque(coll)
GZ = 0.74 + 0.34
grass, grass_mat = K.build_grass_top(coll, inner, GZ - 0.02)
top = GZ - 0.02 + 0.16
Z = top - 0.02
ruin = K2.sand_stone_mat('M_Ruin')
curb_mat = K.ramp_mat('M_StoneB', [(0.35, (0.55, 0.40, 0.24)), (0.7, (0.78, 0.60, 0.36))], scale=9, rough=0.7)
plank = K2.wood_mat('M_Plank')
cobble = K.ramp_mat('M_Cobble', [(0.35, (0.50, 0.47, 0.42)), (0.7, (0.74, 0.70, 0.60))], scale=10, rough=0.75)
wmat = K2.water_mat('M_Water')

# canal en travers (devant la porte) + berges
CH_Y, CH_W = -0.95, 1.15
water, banks = K2.build_channel(coll, inner, top, CH_Y, CH_W, rng, curb_mat, wmat)
# bordure de pierres du pourtour (devant, gauche, droite)
hx, hy = inner[0] / 2 - 0.34, inner[1] / 2 - 0.34
K2.stone_row(coll, (-hx, -hy), (hx, -hy), 0.5, 0.26, top - 0.05, curb_mat, rng)
K2.stone_row(coll, (-hx, hy * 0.55), (-hx, -hy), 0.5, 0.26, top - 0.05, curb_mat, rng)
K2.stone_row(coll, (hx, hy * 0.55), (hx, -hy), 0.5, 0.26, top - 0.05, curb_mat, rng)
K2.stone_row(coll, (-hx, hy * 0.55), (-hx * 0.75, hy * 0.95), 0.5, 0.26, top - 0.05, curb_mat, rng)
K2.stone_row(coll, (hx, hy * 0.55), (hx * 0.75, hy * 0.95), 0.5, 0.26, top - 0.05, curb_mat, rng)

# -------------------------------------------------------------------------------------------------- allée, pont, parvis
bridge = K2.build_bridge(coll, 0.0, CH_Y, CH_W, top - 0.04, rng, plank)
y = -2.3
while y < CH_Y - CH_W / 2 - 0.35:
    o = K.rounded_box('PathStone', (rng.uniform(1.0, 1.3), 0.62, 0.12), (rng.uniform(-0.08, 0.08), y, Z + 0.06), coll, cobble, bevel=0.045, seg=3)
    o.rotation_euler[2] = math.radians(rng.uniform(-6, 6))
    y += 0.7
# parvis circulaire sous l'ennemi
ring = K.rounded_slab('Plaza', (2.4, 2.4, 0.12), (0, 0.65, Z), coll, cobble, corner=1.15, bevel=0.05)
for i in range(12):
    a = 2 * math.pi * i / 12 + rng.uniform(-0.1, 0.1)
    o = K.rounded_box('PlazaStone', (0.46, 0.28, 0.16), (math.cos(a) * 1.17, 0.65 + math.sin(a) * 1.17, Z + 0.08), coll, ruin, bevel=0.05, seg=3)
    o.rotation_euler[2] = a + math.pi / 2
y = 2.0
for i in range(2):
    K.rounded_box('PathStone', (rng.uniform(1.0, 1.25), 0.6, 0.12), (rng.uniform(-0.06, 0.06), 1.95 + i * 0.0 - 0.0, Z + 0.06), coll, curb_mat, bevel=0.045, seg=3)
    break

# -------------------------------------------------------------------------------------------------- porte en ruine
rune_mat = P.emissive_mat('M_RuneGlow', (0.35, 0.75, 1.0), 0.0)
arch, zc = K2.build_arch(coll, (0, 2.2, Z), 1.6, rng, ruin, rune_mat, missing=(9,), pillar_h=2.6)
K2.build_ivy(coll, rng, (-1.6, 2.2, Z), 3.6, 0.5, strands=5, leaf=0.3, name='IvyL')
K2.build_ivy(coll, rng, (1.6, 2.2, Z), 3.2, 0.5, strands=4, leaf=0.3, name='IvyR')

K2.build_wall(coll, -3.7, -2.25, 2.25, Z, rng, ruin, courses=3)
K2.build_wall(coll, 2.25, 3.7, 2.25, Z, rng, ruin, courses=3, gaps=0.4)
for sx, name in ((-1, 'IvyWL'), (1, 'IvyWR')):
    K2.build_ivy(coll, rng, (sx * 3.0, 2.25, Z), 1.0, 0.5, strands=3, leaf=0.24, name=name, wrap=0.0)

K2.build_hedge(coll, rng, -3.7, 3.7, 3.0, Z - 0.1, R=0.78, step=1.0, tone=-0.12)
# -------------------------------------------------------------------------------------------------- arbres, buissons, rochers
tree_l = K.build_tree(coll, (-3.25, 1.7, Z), rng, scale=0.86, lean=0.3)
tree_r = K.build_tree(coll, (3.3, 1.9, Z), rng, scale=0.7, lean=-0.3, palette={'dark': (0.46, 0.06, 0.26), 'mid': (0.86, 0.22, 0.52), 'light': (1.0, 0.62, 0.78)}, core=(0.30, 0.04, 0.16),
                      clumps=[((0.0, 0.0, 4.2), 1.6), ((-1.2, 0.1, 3.5), 1.05), ((1.2, -0.1, 3.7), 1.1)])
K2.build_bush(coll, (-2.0, 1.15, Z), rng, R=0.65, tone=0.05)
K2.build_bush(coll, (2.05, 1.05, Z), rng, R=0.55, tone=-0.05)
K2.build_bush(coll, (3.35, -0.35, Z), rng, R=0.55, tone=0.1)
K2.build_bush(coll, (-3.45, -0.7, Z), rng, R=0.6, tone=0.0)
rock_a = K.build_rock(coll, (-2.55, -1.9, Z), rng, size=(0.95, 0.8, 0.7), cuts=8, rot=0.4)
rock_b = K.build_rock(coll, (2.7, -1.95, Z), rng, size=(0.7, 0.6, 0.55), cuts=8, rot=1.7, seed_off=9)
rock_c = K.build_rock(coll, (-3.3, -1.3, Z), rng, size=(0.45, 0.4, 0.38), cuts=6, rot=2.4, seed_off=3)
K2.build_stump(coll, (3.1, -1.1, Z), r=0.34, h=0.38)

# -------------------------------------------------------------------------------------------------- petits détails
avoid = [(-3.25, 1.7, 0.9), (3.3, 1.9, 0.8), (-2.55, -1.9, 1.0), (2.7, -1.95, 0.8), (0, 0.65, 1.4), (0.0, -0.95, 1.1),
         (0, -2.0, 0.8), (-1.75, 1.35, 0.8), (1.85, 1.2, 0.7), (3.35, -0.35, 0.7), (-3.45, -0.7, 0.7), (3.1, -1.1, 0.6)]
area = (inner[0] - 0.9, inner[1] - 1.0)
for yband in ((-2.6, -1.5), (-0.4, 2.7)):
    pass
tuft_avoid = avoid + [(0, CH_Y, 1.0)]
K.build_grass_tufts(coll, rng, area, 190, tuft_avoid, Z)
P.build_flowers(coll, rng, 46, area, tuft_avoid, Z, [(1, 0.95, 0.75), (1, 0.82, 0.2), (0.95, 0.45, 0.65), (0.6, 0.45, 0.95)])
P.build_pebbles(coll, rng, 12, area, tuft_avoid, Z, K.moss_rock_mat('M_Pebble', (0.30, 0.33, 0.40), (0.45, 0.48, 0.55), (0.1, 0.38, 0.035), (0.26, 0.58, 0.07), moss_start=0.7))
LAN = []
for sx in (-1, 1):
    r_, g_ = P.build_lantern(coll, (sx * 1.15, -0.22, Z), height=0.95, name='Lantern%d' % sx)
    LAN.append(g_)
    r2, g2 = P.build_lantern(coll, (sx * 1.0, -1.95, Z), height=0.8, name='LanternF%d' % sx)
    LAN.append(g2)
# champignons
mush_cap = K.make_mat('M_MushCap', (0.72, 0.12, 0.1), rough=0.5, spec=0.4, sss=0.1)
for (mx, my, r) in ((2.3, -2.2, 0.16), (2.5, -2.35, 0.1), (-1.9, -2.3, 0.14), (-3.05, 0.35, 0.12), (3.75, 0.2, 0.13)):
    P.build_mushroom(coll, (mx, my, Z), rng, r=r, cap_mat=mush_cap)
FF_MAT = P.emissive_mat('M_Firefly', (1.0, 0.9, 0.4), 0.0)
FIREFLIES = K2.build_fireflies(coll, rng, 26, (7.0, 5.0), 1.6, 4.6, FF_MAT)

# -------------------------------------------------------------------------------------------------- éclairages, caméra
P.light_day(LAN)
K.setup_camera(target=(0, 0.7, 3.3), dist=27, pitch=50, lens=80, res=(1500, 1400))
K.setup_render(samples=64)
print('scene ok', len(bpy.data.objects), 'objets')
