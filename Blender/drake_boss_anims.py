# Boss 1 (dragon, modèle Drake.glb) : animations ajoutées le 2026-12-05 — Roar (cri), Bite (morsure en vol), Death.
# À exécuter dans Blender avec Drake.glb importé (armature « Skinned Mesh 3.001 ») ; boss_anims_common.py à côté.
import bpy, math, sys, os
sys.path.insert(0, os.path.dirname(bpy.data.filepath) if bpy.data.filepath else r"C:\Users\jules\My project\Aether Storm Survivor\Blender")
import importlib, boss_anims_common as C
importlib.reload(C)
from mathutils import Vector

X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE' and len(o.data.bones) > 10)
FLAP = bpy.data.actions["Fly Flap"]      # 18 images (1..18)
GLIDE = bpy.data.actions["Fly Glide"]


def flap(rate=1.0):
    return lambda f: (FLAP, 1 + ((f - 1) * rate) % 17)


# ---- Cri : se cabre, gueule grande ouverte, cou tendu en avant, vibration ----
# 62 images (2,6 s) depuis le 2026-12-05 : UN SEUL cri ; le corps reprend sa place PENDANT que la gueule se referme
# (images 54-61) et le clip finit à l'image 62 : plus de temps mort après la gueule fermée (« il y a un temps long d'1 s
# après qu'il ferme sa gueule, retire ça »). Le gel de l'arrivée finit avec le clip (BossIntro.RoarFinished).
# Historique : 48, 66 (« trop rapide »), 96 à deux cris, 42 (« ne pas raccourcir »), 96 à un cri, 72.
# MODIFIÉ (2026-12-10, « il ouvre la bouche 1 s, la ferme [...] je veux que sa gueule soit ouverte presque tout le long
# de son introduction ») - même durée (62 images = la pause), mais la gueule s'ouvre dès l'image 6 (grande ouverte à 12)
# et reste ouverte jusqu'à l'image 55 (avant : ouverture lente jusqu'à 30, ouverte ~1,1 s seulement). Mesuré en jeu :
# la pause dure exactement le clip (2,6 s).
# MODIFIÉ (2026-12-10, 2e retour : « quand il a sa gueule ouverte c'est quand il a la tête en l'air [...] quand il baisse
# sa tête il ferme sa gueule ») - la tête monte (images 1-10) et RESTE relevée pendant tout le cri ; elle ne redescend
# qu'aux images 54-61, en même temps que la gueule se ferme.
ROAR_N = 62


def roar_rot(f):
    T = C.track
    shake = math.sin(f * 1.7) * 2.5 if 12 <= f <= 53 else 0.0
    neck = T([(1, 0), (10, -24), (30, -26), (53, -24), (61, 0)], f)   # négatif = museau qui monte
    head = T([(1, 0), (10, -18), (30, -20), (53, -18), (61, 0)], f) + shake
    jaw = T([(1, 0), (6, 22), (12, 52), (53, 50), (60, 0)], f) + shake * 0.6
    rear = T([(1, 0), (10, -16), (53, -14), (61, 0)], f)   # tout le corps se cabre
    chest = T([(1, 0), (10, -10), (53, -8), (61, 0)], f)
    tail = T([(1, 0), (8, 6), (20, -4), (54, -4), (61, 0)], f)
    return {
        "root": [(X, rear)],
        "spine_1": [(X, chest)], "spine_2": [(X, chest)],
        "spine_3": [(X, neck)], "spine_4": [(X, neck)],
        "head": [(X, head)], "mouth_lower": [(X, jaw)],
        "tail_1": [(X, tail)], "tail_2": [(X, tail)], "tail_3": [(X, tail)],
    }


def roar_loc(f):
    return {"root": Vector((0, C.track([(1, 0), (10, 0.06), (53, 0.05), (61, 0)], f), 0))}


# ---- Morsure : recul de la tête, gueule ouverte, détente du cou, claquement à l'image 12 ; 22 images ----
def bite_rot(f):
    T = C.track
    neck = T([(1, 0), (8, -16), (12, 8), (16, 6), (22, 0)], f)
    head = T([(1, 0), (8, -12), (12, 6), (16, 4), (22, 0)], f)
    jaw = T([(1, 0), (8, 38), (11, 38), (12, 0), (16, 4), (22, 0)], f)
    return {"spine_3": [(X, neck)], "spine_4": [(X, neck)], "head": [(X, head)], "mouth_lower": [(X, jaw)],
            "spine_2": [(X, neck * 0.5)]}


def bite_loc(f):
    return {"root": Vector((0, C.track([(1, 0), (8, 0.05), (12, -0.16), (16, -0.12), (22, 0)], f), 0))}


# ---- Mort : cri de douleur, les ailes se replient et tombent, le corps bascule sur le flanc ; 60 images ----
def death_base(f):
    # vol battu qui ralentit puis s'arrête sur la pose de vol plané
    return (FLAP, 1 + ((f - 1) * 0.6) % 17) if f < 14 else (GLIDE, 1)


def death_rot(f):
    T = C.track
    roll = T([(1, 0), (14, -6), (40, 22), (60, 20)], f)
    neck = T([(1, 0), (8, -18), (16, -18), (40, 16), (60, 20)], f)
    head = T([(1, 0), (8, -14), (16, -10), (40, 22), (60, 26)], f)
    jaw = T([(1, 0), (6, 40), (18, 34), (40, 14), (60, 12)], f)
    droop = T([(1, 0), (12, 0), (40, 18), (60, 20)], f)         # bouts d'ailes vers le sol
    fold = T([(1, 0), (12, 0), (40, 38), (60, 42)], f)          # ailes ramenées vers l'arrière
    curl = T([(1, 0), (16, 0), (44, 6), (60, 7)], f)
    legs = T([(1, 0), (20, 0), (44, 30), (60, 34)], f)
    return {
        "root": [(Y, roll)],
        "spine_3": [(X, neck), (Z, curl * 0.6)], "spine_4": [(X, neck), (Z, curl * 0.6)], "head": [(X, head)],
        "mouth_lower": [(X, jaw)],
        "wing_1_l": [(Y, droop), (Z, fold)], "wing_2_l": [(Y, droop * 0.6)], "wing_4_l": [(Y, droop * 0.5)],
        "wing_1_r": [(Y, -droop), (Z, -fold)], "wing_2_r": [(Y, -droop * 0.6)], "wing_4_r": [(Y, -droop * 0.5)],
        **{"tail_%d" % i: [(Z, curl), (X, curl * 0.7)] for i in range(1, 7)},
        "front_leg_l": [(X, -legs)], "front_leg_r": [(X, -legs)], "back_leg_l": [(X, legs)], "back_leg_r": [(X, legs)],
    }


def death_loc(f):
    return {"root": Vector((0, 0, C.track([(1, 0), (8, 0.05), (40, 0.04), (60, 0.03)], f)))}


C.bake(arm, "Roar", ROAR_N, flap(0.6), roar_rot, roar_loc)
C.bake(arm, "Bite", 22, flap(17 / 21), bite_rot, bite_loc)   # boucle : un battement complet sur 21 images
C.bake(arm, "Death", 60, death_base, death_rot, death_loc)
print("Drake: Roar/Bite/Death cuites")
