# Arène 3 (Apocalyptique, nuit) : la terre désolée, faille d'énergie, cristaux. Dragon.
exec(open(r'C:\Users\jules\My project\Aether\Blender\arena_common.py', encoding='utf-8').read())

ctx = begin(47, [(0.28, (0.05, 0.045, 0.085)), (0.55, (0.11, 0.09, 0.15)), (0.82, (0.20, 0.17, 0.26))], 'M_GrassNight')
coll, rng, inner, top, Z = ctx['coll'], ctx['rng'], ctx['inner'], ctx['top'], ctx['Z']
stone = K.ramp_mat('M_NightStone', [(0.32, (0.20, 0.19, 0.27)), (0.7, (0.40, 0.38, 0.50))], scale=8, rough=0.8, bevel=0.02)
stone_d = K.ramp_mat('M_NightStoneD', [(0.32, (0.10, 0.09, 0.15)), (0.7, (0.24, 0.22, 0.32))], scale=8, rough=0.85, bevel=0.02)
cry = K3.crystal_mat('M_Crystal', (0.45, 0.35, 1.0), 0.0)
cry2 = K3.crystal_mat('M_Crystal2', (0.2, 0.85, 1.0), 0.0)
crack = P.emissive_mat('M_Crack', (0.55, 0.35, 1.0), 0.0)
rune = P.emissive_mat('M_RuneGlow', (0.5, 0.8, 1.0), 0.0)
flame = P.emissive_mat('M_FlameGlow', (0.35, 0.6, 1.0), 0.0)
metal = K.make_mat('M_Brazier', (0.08, 0.08, 0.12), rough=0.5, spec=0.6, bevel=0.01)
energy = K2.water_mat('M_Water')

# faille d'énergie en travers, pont de pierre cassé
CH_Y, CH_W = -1.5, 1.05
K2.build_channel(coll, inner, top, CH_Y, CH_W, rng, stone_d, energy)
hx, hy = inner[0] / 2 - 0.34, inner[1] / 2 - 0.34
K2.stone_row(coll, (-hx, -hy), (hx, -hy), 0.5, 0.26, top - 0.05, stone_d, rng)
K2.stone_row(coll, (-hx, hy * 0.45), (-hx, -hy), 0.5, 0.26, top - 0.05, stone_d, rng)
K2.stone_row(coll, (hx, hy * 0.45), (hx, -hy), 0.5, 0.26, top - 0.05, stone_d, rng)
K2.build_bridge(coll, 0.0, CH_Y, CH_W, top - 0.04, rng, stone_d)
y = -2.7
while y < CH_Y - CH_W / 2 - 0.3:
    o = K.rounded_box('PathStone', (rng.uniform(1.0, 1.2), 0.6, 0.12), (rng.uniform(-0.06, 0.06), y, Z + 0.06), coll, stone, bevel=0.045, seg=3)
    o.rotation_euler[2] = math.radians(rng.uniform(-8, 8))
    y += 0.7

# portail en ruine au fond, énergie dans l'arche
K2.build_arch(coll, (0, 2.5, Z), 1.5, rng, stone, rune, missing=(2, 9), pillar_h=2.4)
K2.build_wall(coll, -3.2, -2.1, 2.7, Z, rng, stone, courses=3)
K2.build_wall(coll, 2.1, 3.2, 2.7, Z, rng, stone, courses=2, gaps=0.5)

# butte de pierre sous le dragon
mound = K.build_rock(coll, (0, 0.5, Z), rng, size=(2.0, 1.6, 0.8), cuts=9, rot=0.2, mat=stone_d)
for (cx, cy, s_) in ((-1.5, 0.9, 1.0), (1.4, 0.2, 0.8)):
    K.build_rock(coll, (cx, cy, Z), rng, size=(0.7 * s_, 0.6 * s_, 0.55 * s_), cuts=7, rot=cx, mat=stone_d, seed_off=int(cx * 3))

# arbres morts
K3.dead_tree(coll, (-2.8, 2.0, Z), rng, scale=0.85)
K3.dead_tree(coll, (2.9, 1.0, Z), rng, scale=0.6, height=2.6)

# cristaux
K3.crystal_cluster(coll, (-2.4, -0.4, Z), rng, cry, n=6, size=1.15)
K3.crystal_cluster(coll, (2.55, -0.6, Z), rng, cry2, n=5, size=0.95)
K3.crystal_cluster(coll, (2.7, 2.7, Z), rng, cry, n=4, size=0.8)
K3.crystal_cluster(coll, (-1.7, -2.4, Z), rng, cry2, n=3, size=0.6)
K3.crystal_cluster(coll, (1.6, -2.5, Z), rng, cry, n=3, size=0.55)
K.build_rock(coll, (-3.0, -1.8, Z), rng, size=(0.7, 0.6, 0.55), cuts=7, rot=0.4, mat=stone_d, seed_off=4)
K.build_rock(coll, (3.0, -2.0, Z), rng, size=(0.6, 0.5, 0.5), cuts=7, rot=1.2, mat=stone_d, seed_off=6)

avoid = [(0, 0.5, 2.0), (-2.8, 2.0, 0.8), (2.9, 1.0, 0.6), (0, CH_Y, 1.3), (0, -2.1, 0.7), (-2.4, -0.4, 0.8), (2.55, -0.6, 0.7), (2.7, 2.7, 0.7)]
area = (inner[0] - 0.8, inner[1] - 0.9)
K3.ground_cracks(coll, rng, (inner[0] - 2.0, inner[1] - 2.0), 26, crack, Z, avoid)
K.build_grass_tufts(coll, rng, area, 50, avoid, Z)
P.build_pebbles(coll, rng, 16, area, avoid, Z, stone_d)
# braseros bleus
LAN = []
for sx in (-1, 1):
    r_, pt = K3.brazier(coll, (sx * 1.8, -0.55, Z), 0.8, metal, flame, name='Brazier%d' % sx)
    LAN.append(pt)
WISP = P.emissive_mat('M_Firefly', (0.5, 0.85, 1.0), 0.0)
K2.build_fireflies(coll, rng, 22, (6.0, 5.0), 1.0, 5.0, WISP)

drake = E.import_enemy('drake', 'ENEMY_Drake', pose_fn=lambda a: E.pose_drake(a, wing_up=78, head_up=14))
# sommet de la butte : z du dessus de la roche
bpy.context.view_layer.update()
mtop = max((mound.matrix_world @ v.co).z for v in mound.data.vertices)
place_enemy(drake, 4.8, (0.0, 0.5, 0), rot_z=-30, Zbase=mtop - 0.1)
root = finish(ctx, drake, target=(0, 0, 2.5))
P.light_night([])
bpy.data.objects['Moon'].data.energy = 1.8
bpy.data.objects['Fill'].data.energy = 0.6
bpy.context.scene.view_settings.exposure = 0.5
P.set_emission('M_Crystal', 9)
P.set_emission('M_Crystal2', 9)
P.set_emission('M_Crack', 3.5)
P.set_emission('M_RuneGlow', 12)
P.set_emission('M_FlameGlow', 6)
P.set_emission('M_Firefly', 20)
for i, (p, col, pw) in enumerate((((-2.4, -0.4, Z + 0.7), (0.5, 0.35, 1.0), 40), ((2.55, -0.6, Z + 0.6), (0.2, 0.8, 1.0), 35),
                                  ((0, 2.5, Z + 1.6), (0.4, 0.7, 1.0), 45), ((-1.8, -0.55, Z + 1.3), (0.35, 0.6, 1.0), 14), ((1.8, -0.55, Z + 1.3), (0.35, 0.6, 1.0), 14))):
    P.add_light('NightLight%d' % i, 'POINT', tow(p), col, pw, size=0.3)
sc = bpy.context.scene
import os
FINAL = globals().get('FINAL', False)
if FINAL:
    K.setup_render(samples=128)
    sc.render.resolution_x, sc.render.resolution_y = 1500, 1400
    K.render_to('final_apoc_raw.png')
else:
    sc.render.resolution_x, sc.render.resolution_y = 750, 700
    K.render_to('arena_night_prev.png')
print('ok')
