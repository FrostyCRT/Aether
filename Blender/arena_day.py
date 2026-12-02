# Arène 1 (Modéré, jour) : la clairière du ruisseau. Loup.
exec(open(r'C:\Users\jules\My project\Aether\Blender\arena_common.py', encoding='utf-8').read())

ctx = begin(21, None, 'M_GrassDay')
coll, rng, inner, top, Z = ctx['coll'], ctx['rng'], ctx['inner'], ctx['top'], ctx['Z']
ruin = K2.sand_stone_mat('M_Ruin')
curb_mat = K.ramp_mat('M_StoneB', [(0.35, (0.55, 0.40, 0.24)), (0.7, (0.78, 0.60, 0.36))], scale=9, rough=0.7)
plank = K2.wood_mat('M_Plank')
cobble = K.ramp_mat('M_Cobble', [(0.35, (0.50, 0.47, 0.42)), (0.7, (0.74, 0.70, 0.60))], scale=10, rough=0.75)
wmat = K2.water_mat('M_Water')

CH_Y, CH_W = -1.55, 1.1
K2.build_channel(coll, inner, top, CH_Y, CH_W, rng, curb_mat, wmat)
hx, hy = inner[0] / 2 - 0.34, inner[1] / 2 - 0.34
K2.stone_row(coll, (-hx, -hy), (hx, -hy), 0.5, 0.26, top - 0.05, curb_mat, rng)
K2.stone_row(coll, (-hx, hy * 0.5), (-hx, -hy), 0.5, 0.26, top - 0.05, curb_mat, rng)
K2.stone_row(coll, (hx, hy * 0.5), (hx, -hy), 0.5, 0.26, top - 0.05, curb_mat, rng)

K2.build_bridge(coll, 0.0, CH_Y, CH_W, top - 0.04, rng, plank)
y = -2.4
while y < CH_Y - CH_W / 2 - 0.35:
    o = K.rounded_box('PathStone', (rng.uniform(1.0, 1.25), 0.62, 0.12), (rng.uniform(-0.07, 0.07), y, Z + 0.06), coll, cobble, bevel=0.045, seg=3)
    o.rotation_euler[2] = math.radians(rng.uniform(-6, 6))
    y += 0.7
PZ = 0.15
K.rounded_slab('Plaza', (2.5, 2.5, 0.12), (0, PZ, Z), coll, cobble, corner=1.2, bevel=0.05)
for i in range(12):
    a = 2 * math.pi * i / 12 + rng.uniform(-0.1, 0.1)
    o = K.rounded_box('PlazaStone', (0.46, 0.28, 0.16), (math.cos(a) * 1.22, PZ + math.sin(a) * 1.22, Z + 0.08), coll, ruin, bevel=0.05, seg=3)
    o.rotation_euler[2] = a + math.pi / 2

rune_mat = P.emissive_mat('M_RuneGlow', (0.35, 0.75, 1.0), 0.0)
K2.build_arch(coll, (0, 2.4, Z), 1.45, rng, ruin, rune_mat, missing=(9,), pillar_h=2.4)
K2.build_ivy(coll, rng, (-1.45, 2.4, Z), 3.4, 0.5, strands=5, leaf=0.3, name='IvyL')
K2.build_ivy(coll, rng, (1.45, 2.4, Z), 3.0, 0.5, strands=4, leaf=0.3, name='IvyR')
K2.build_wall(coll, -3.2, -2.05, 2.45, Z, rng, ruin, courses=3)
K2.build_wall(coll, 2.05, 3.2, 2.45, Z, rng, ruin, courses=3, gaps=0.4)
K2.build_hedge(coll, rng, -3.2, 3.2, 3.0, Z - 0.1, R=0.75, step=1.0, tone=-0.12)

K.build_tree(coll, (-2.95, 2.15, Z), rng, scale=0.72, lean=0.3)
K.build_tree(coll, (2.95, 2.2, Z), rng, scale=0.62, lean=-0.3, palette={'dark': (0.46, 0.06, 0.26), 'mid': (0.86, 0.22, 0.52), 'light': (1.0, 0.62, 0.78)}, core=(0.30, 0.04, 0.16),
             clumps=[((0.0, 0.0, 4.2), 1.6), ((-1.2, 0.1, 3.5), 1.05), ((1.2, -0.1, 3.7), 1.1)])
K2.build_bush(coll, (-2.2, 0.9, Z), rng, R=0.5, tone=0.05)
K2.build_bush(coll, (2.2, 0.6, Z), rng, R=0.5, tone=-0.05)
K2.build_bush(coll, (3.0, -0.4, Z), rng, R=0.5, tone=0.1)
K2.build_bush(coll, (-3.0, -0.5, Z), rng, R=0.55)
K.build_rock(coll, (-2.3, -2.05, Z), rng, size=(0.9, 0.75, 0.65), cuts=8, rot=0.4)
K.build_rock(coll, (2.35, -2.1, Z), rng, size=(0.65, 0.55, 0.5), cuts=8, rot=1.7, seed_off=9)
K2.build_stump(coll, (2.7, -1.2, Z), r=0.3, h=0.36)

avoid = [(-2.95, 2.15, 0.9), (2.95, 2.2, 0.8), (-2.3, -2.05, 0.95), (2.35, -2.1, 0.8), (0, PZ, 1.5), (0, CH_Y, 1.2), (0, -2.0, 0.8),
         (-2.2, 0.9, 0.6), (2.2, 0.6, 0.6), (3.0, -0.4, 0.6), (-3.0, -0.5, 0.65), (2.7, -1.2, 0.5)]
area = (inner[0] - 0.9, inner[1] - 1.0)
K.build_grass_tufts(coll, rng, area, 160, avoid, Z)
P.build_flowers(coll, rng, 40, area, avoid, Z, [(1, 0.95, 0.75), (1, 0.82, 0.2), (0.95, 0.45, 0.65), (0.6, 0.45, 0.95)])
P.build_pebbles(coll, rng, 10, area, avoid, Z, K.moss_rock_mat('M_Pebble', (0.30, 0.33, 0.40), (0.45, 0.48, 0.55), (0.1, 0.38, 0.035), (0.26, 0.58, 0.07), moss_start=0.7))
LAN = []
for sx in (-1, 1):
    P.build_lantern(coll, (sx * 1.4, -0.9, Z), height=0.95, name='Lantern%d' % sx)
    LAN.append((sx * 1.4, -0.9, Z + 0.95 + 0.26))
mush_cap = K.make_mat('M_MushCap', (0.72, 0.12, 0.1), rough=0.5, spec=0.4, sss=0.1)
for (mx, my, r) in ((2.0, -2.3, 0.15), (2.2, -2.45, 0.1), (-1.7, -2.4, 0.13), (-2.8, 0.4, 0.12)):
    P.build_mushroom(coll, (mx, my, Z), rng, r=r, cap_mat=mush_cap)
FF = P.emissive_mat('M_Firefly', (1.0, 0.9, 0.4), 0.0)
K2.build_fireflies(coll, rng, 16, (6.0, 5.0), 1.6, 4.4, FF)

# --- loup : bondit sur le parvis, de trois-quarts, tête basse
wolf = E.import_enemy('wolf', 'ENEMY_Wolf')
place_enemy(wolf, 5.0, (0.0, PZ, 0), rot_z=-25, tilt=(-13, 0), Zbase=Z + 0.12)
root = finish(ctx, wolf)
P.light_day([tow(p) for p in LAN])
sc = bpy.context.scene
import os
FINAL = globals().get('FINAL', False)
if FINAL:
    K.setup_render(samples=128)
    sc.render.resolution_x, sc.render.resolution_y = 1500, 1400
    K.render_to('final_moderate_raw.png')
else:
    sc.render.resolution_x, sc.render.resolution_y = 750, 700
    K.render_to('arena_day_prev.png')
print('ok')
