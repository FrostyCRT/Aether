# Arène 2 (Violent, crépuscule) : le parvis du temple en ruine, feuillage d'automne. Golem.
exec(open(r'C:\Users\jules\My project\Aether\Blender\arena_common.py', encoding='utf-8').read())

ctx = begin(33, [(0.28, (0.22, 0.24, 0.05)), (0.55, (0.40, 0.38, 0.09)), (0.82, (0.62, 0.50, 0.15))], 'M_GrassDusk')
coll, rng, inner, top, Z = ctx['coll'], ctx['rng'], ctx['inner'], ctx['top'], ctx['Z']
stone = K.ramp_mat('M_TempleStone', [(0.32, (0.40, 0.36, 0.34)), (0.7, (0.66, 0.60, 0.52))], scale=8, rough=0.8, bevel=0.02)
stone_d = K.ramp_mat('M_TempleDark', [(0.32, (0.26, 0.24, 0.26)), (0.7, (0.46, 0.42, 0.42))], scale=8, rough=0.85, bevel=0.02)
metal = K.make_mat('M_Brazier', (0.12, 0.10, 0.10), rough=0.5, spec=0.6, bevel=0.01)
amber = P.emissive_mat('M_RuneGlow', (1.0, 0.55, 0.12), 0.0)
flame = P.emissive_mat('M_FlameGlow', (1.0, 0.5, 0.1), 0.0)

hx, hy = inner[0] / 2 - 0.34, inner[1] / 2 - 0.34
K2.stone_row(coll, (-hx, -hy), (hx, -hy), 0.5, 0.26, top - 0.05, stone, rng)
K2.stone_row(coll, (-hx, hy * 0.45), (-hx, -hy), 0.5, 0.26, top - 0.05, stone, rng)
K2.stone_row(coll, (hx, hy * 0.45), (hx, -hy), 0.5, 0.26, top - 0.05, stone, rng)
# allée dallée depuis le coin avant
y = -2.7
while y < -1.3:
    o = K.rounded_box('PathStone', (rng.uniform(1.0, 1.25), 0.62, 0.12), (rng.uniform(-0.06, 0.06), y, Z + 0.06), coll, stone, bevel=0.045, seg=3)
    o.rotation_euler[2] = math.radians(rng.uniform(-6, 6))
    y += 0.7

# estrade du temple au fond + escalier + colonnes brisées
K.rounded_slab('Podium', (5.4, 1.6, 0.34), (0, 2.45, Z + 0.17), coll, stone_d, corner=0.2, bevel=0.06)
K3.stairs(coll, (0, 1.55, Z), 2.4, 3, stone, rise=0.11, run=0.3)
for i, (px, h) in enumerate(((-2.0, 2.3), (-0.95, 3.4), (0.95, 3.4), (2.0, 1.4))):
    K3.broken_pillar(coll, (px, 2.55, Z + 0.34), h, 0.27, stone, rng, name='Col%d' % i)
K.rounded_box('Lintel', (2.2, 0.5, 0.4), (0, 2.55, Z + 0.34 + 2.2), coll, stone, bevel=0.07, seg=3).rotation_euler[1] = 0.08
K.rounded_box('Fallen', (0.5, 1.2, 0.5), (1.5, 1.1, Z + 0.25), coll, stone, bevel=0.1, seg=3).rotation_euler[2] = 0.6
K.rounded_box('FallenB', (0.45, 0.9, 0.45), (-1.6, 1.0, Z + 0.22), coll, stone, bevel=0.1, seg=3).rotation_euler[2] = -0.5
# cercle de runes sous le golem
RC = (0.0, -0.1)
K3.rune_circle(coll, (RC[0], RC[1], Z), 1.45, stone_d, amber, rng)
# braseros
LAN = []
for sx in (-1, 1):
    r_, pt = K3.brazier(coll, (sx * 1.9, -1.1, Z), 0.8, metal, flame, name='Brazier%d' % sx)
    LAN.append(pt)
for sx in (-1, 1):
    r_, pt = K3.brazier(coll, (sx * 2.4, 1.0, Z), 0.6, metal, flame, name='BrazierB%d' % sx)
    LAN.append(pt)

rockm = K.moss_rock_mat('M_RockDusk', (0.17, 0.15, 0.16), (0.34, 0.30, 0.29), (0.44, 0.40, 0.10), (0.58, 0.48, 0.14), moss_start=0.95)
# arbres d'automne
gold = {'dark': (0.55, 0.20, 0.03), 'mid': (0.92, 0.50, 0.07), 'light': (1.0, 0.80, 0.22)}
rust = {'dark': (0.42, 0.13, 0.03), 'mid': (0.78, 0.30, 0.05), 'light': (0.98, 0.58, 0.14)}
K.build_tree(coll, (2.9, 2.4, Z), rng, scale=0.7, lean=-0.3, palette=gold, core=(0.25, 0.1, 0.02))
K.build_tree(coll, (-3.05, 1.1, Z), rng, scale=0.48, lean=0.3, palette=rust, core=(0.22, 0.08, 0.02))
K2.build_bush(coll, (-2.9, -1.6, Z), rng, R=0.5, tone=0.1)
K.build_rock(coll, (3.0, -0.4, Z), rng, size=(0.95, 0.8, 0.8), cuts=8, rot=0.9, mat=rockm)
K.build_rock(coll, (-3.0, 3.0, Z), rng, size=(0.8, 0.7, 0.7), cuts=8, rot=0.3, seed_off=5, mat=rockm)
K.build_rock(coll, (2.3, -2.3, Z), rng, size=(0.6, 0.5, 0.45), cuts=7, rot=2.0, seed_off=2, mat=rockm)
K2.build_stump(coll, (-2.3, -2.4, Z), r=0.3, h=0.4)

avoid = [(0, RC[1], 1.8), (2.9, 2.4, 0.9), (-3.05, 1.1, 0.7), (-1.9, -1.1, 0.5), (1.9, -1.1, 0.5), (0, 2.45, 2.9), (0, -2.0, 0.8),
         (3.0, -0.4, 1.0), (-3.0, 3.0, 0.8), (-2.9, -1.6, 0.6), (-2.3, -2.4, 0.5), (2.3, -2.3, 0.5)]
area = (inner[0] - 0.9, inner[1] - 1.0)
K.build_grass_tufts(coll, rng, area, 120, avoid, Z)
P.build_flowers(coll, rng, 30, area, avoid, Z, [(1.0, 0.62, 0.15), (0.95, 0.85, 0.35), (0.85, 0.35, 0.1)])
P.build_pebbles(coll, rng, 12, area, avoid, Z, K.moss_rock_mat('M_PebbleD', (0.34, 0.30, 0.28), (0.52, 0.46, 0.40), (0.40, 0.36, 0.08), (0.55, 0.48, 0.12), moss_start=0.8))
EMB = P.emissive_mat('M_Firefly', (1.0, 0.6, 0.2), 0.0)
K2.build_fireflies(coll, rng, 18, (6.0, 5.0), 1.0, 4.6, EMB)

golem = E.import_golem('ENEMY_Golem', frame=70)
place_enemy(golem, 5.6, (RC[0], RC[1], 0), rot_z=-30, Zbase=Z + 0.12)
root = finish(ctx, golem)
P.light_dusk([tow(p) for p in LAN])
P.set_emission('M_FlameGlow', 5)
sc = bpy.context.scene
import os
FINAL = globals().get('FINAL', False)
if FINAL:
    K.setup_render(samples=128)
    sc.render.resolution_x, sc.render.resolution_y = 1500, 1400
    K.render_to('final_violent_raw.png')
else:
    sc.render.resolution_x, sc.render.resolution_y = 750, 700
    K.render_to('arena_dusk_prev.png')
print('ok')
