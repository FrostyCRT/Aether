# Ébauche du diorama : socle + un arbre + un rocher + accessoires, trois éclairages.
import importlib, sys
sys.path.insert(0, r'C:\Users\jules\My project\Aether\Blender')
import diorama_kit as K
import diorama_props as P
importlib.reload(K)
importlib.reload(P)
import bpy, math, random
from mathutils import Vector

K.reset_scene()
rng = random.Random(7)
coll = bpy.data.collections.new('Diorama')
bpy.context.scene.collection.children.link(coll)

mats, inner = K.build_plaque(coll)
GZ = 0.74 + 0.34
grass, grass_mat = K.build_grass_top(coll, inner, GZ - 0.02)
top = GZ - 0.02 + 0.16
stone_b = K.ramp_mat('M_StoneB', [(0.35, (0.62, 0.42, 0.22)), (0.7, (0.80, 0.60, 0.34))], scale=9, rough=0.7)
K.build_curb(coll, inner, top - 0.05, rng, stone_b)
K.build_path(coll, rng, stone_b, y0=-2.1, y1=1.4, x=0.35, z=top - 0.02)
tree = K.build_tree(coll, (-2.2, 1.35, top - 0.02), rng, scale=1.0, lean=0.5)
rock = K.build_rock(coll, (2.5, -0.9, top - 0.02), rng, size=(1.0, 0.85, 0.75), cuts=8, rot=0.5)
avoid = [(-2.2, 1.35, 1.0), (2.5, -0.9, 1.0), (0.35, -0.4, 0.95), (-1.9, -2.1, 0.5), (1.9, -2.1, 0.5)]
K.build_grass_tufts(coll, rng, (inner[0] - 0.8, inner[1] - 0.9), 140, avoid, top - 0.02)
LAN = []
for sx in (-1, 1):
    r_, glow_pt = P.build_lantern(coll, (sx * 1.9, -2.1, top - 0.02), name='Lantern%d' % sx)
    LAN.append(glow_pt)
P.build_flowers(coll, rng, 40, (inner[0] - 0.9, inner[1] - 1.0), avoid, top - 0.02, [(1, 0.95, 0.75), (1, 0.82, 0.2), (0.95, 0.45, 0.65), (0.6, 0.45, 0.95)])
P.build_pebbles(coll, rng, 9, (inner[0] - 0.9, inner[1] - 1.0), avoid, top - 0.02,
                K.moss_rock_mat('M_Pebble', (0.30, 0.33, 0.40), (0.45, 0.48, 0.55), (0.1, 0.38, 0.035), (0.26, 0.58, 0.07), moss_start=0.7))
P.light_day(LAN)
K.setup_camera(target=(0, 0.3, 3.0), dist=25.5, pitch=44, lens=80, res=(1400, 1300))
K.setup_render(samples=64)
print('ok')
