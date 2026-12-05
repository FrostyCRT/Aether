# Boss 2 (Cerf ancestral, modèle Deer.glb) : animation « Roar » (brame) du 2026-12-05.
# Version 3 (retour utilisateur : « pendant qu'il cambre, sa tête est déformée ») :
#  - la tête du modèle est pesée en partie sur Spine_4 et en partie sur Head : la faire tourner seule la déforme ;
#    l'os Chin n'a AUCUN sommet (la gueule ne peut pas s'ouvrir). On ne touche donc plus ni Head, ni Chin, ni les oreilles ;
#  - le cabrage reprend les poses de l'artiste : Idle -> début du saut (« Jump », ramassé puis cabré, images 0..13,5),
#    tenue cabrée, puis retour en douceur sur Idle (mélange slerp os par os) ;
#  - seuls ajouts : léger tremblement du cou (Spine_3) et pattes avant qui battent l'air (os du bas de patte) ;
#  - sabots arrière plantés au sol pendant tout le clip (correction automatique de la racine).
# 64 images à 24 i/s (2,67 s, tient dans le gel d'arrivée de 3 s). À exécuter dans DeerBoss.blend.
import bpy, math, sys
sys.path.insert(0, r"C:\Users\jules\My project\Aether Storm Survivor\Blender")
import importlib, boss_anims_common as C
importlib.reload(C)
from mathutils import Vector

X = (1, 0, 0)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE' and len(o.data.bones) > 10)
IDLE = bpy.data.actions["Idle"]
JUMP = bpy.data.actions["Jump"]
SLOW = 1.3                       # v5 : animation ralentie (« rends plus lente son animation »)
N = 83                           # 64 images en v3/v4 -> 83 (3,46 s)


def g(f):
    return 1 + (f - 1) / SLOW
HIND = ("Back_Leg_Tip_L", "Back_Leg_Tip_R")


def idle_t(f):
    return 0.8 + ((f - 1) % 31)


def pose(f):
    T = C.track
    f = g(f)
    # Les images 5..12 du saut (poussée, le corps file vers l'avant) ne sont pas reprises : on passe de la pose
    # « ramassée » (Jump 4) directement à la pose cabrée (Jump 13,5..14) par mélange os par os.
    idle = C.base_pose(IDLE, idle_t(f))
    gather = C.base_pose(JUMP, 4.0)
    rear = C.base_pose(JUMP, T([(1, 13.5), (26, 13.5), (38, 14.0), (48, 13.6)], f))
    w_g = T([(1, 0.0), (5, 0.0), (14, 1.0)], f)       # Idle -> ramassé
    w_r = T([(14, 0.0), (26, 1.0)], f)                # ramassé -> cabré
    w_out = T([(48, 0.0), (61, 1.0)], f)              # cabré -> Idle
    p = C.blend_pose(idle, gather, w_g)
    p = C.blend_pose(p, rear, w_r)
    return C.blend_pose(p, idle, w_out)


def extra(f):
    # v4 (2026-12-05, « ses mouvements ne sont pas assez amples ») : cabrage plus haut (corps entier basculé en plus
    # sur l'os racine : ~45° -> ~61°, sans déformer le maillage), tête rejetée en arrière (Spine_3), pattes avant qui
    # battent l'air plus large.
    # v5 (2026-12-06) : « ses pattes arrière sont aussi cambrées » -> le haut des pattes arrière se redresse (2 x la bascule de la
    # racine, comparé en rendu à x1 et x3 : jambes les plus droites, proches de la pose debout) ; « il tremble trop » -> tremblement ±1° plus lent ;
    # tout ralenti x1,3.
    T = C.track
    f = g(f)
    on = T([(1, 0), (25, 0), (29, 1), (44, 1), (48, 0)], f)
    tremble = math.sin(f * 1.6) * 1.0 * on
    paw = math.sin((f - 25) * 0.6) * 24.0 * on
    lift = T([(1, 0), (14, 0), (26, -15), (44, -15), (58, 0)], f)        # négatif = avant du corps qui monte
    throw = T([(1, 0), (22, 0), (30, -9), (44, -9), (52, 0)], f)          # tête rejetée en arrière
    return {
        "root": [(X, lift)],
        "Back_Leg_Upper_L": [(X, -2 * lift)], "Back_Leg_Upper_R": [(X, -2 * lift)],   # pattes arrière plus droites
        "Spine_3": [(X, tremble + throw)],
        "Front_Leg_Lower_L": [(X, paw)], "Front_Leg_Lower_R": [(X, -paw)],
    }


def hind_feet(f):
    bpy.context.scene.frame_set(f)
    hs = [arm.pose.bones[n].head for n in HIND]
    return (hs[0] + hs[1]) / 2


C.bake_pose(arm, "Roar", N, pose, extra)
ref = hind_feet(1)
corr = {f: Vector() for f in range(1, N + 1)}
for _ in range(3):
    for f in range(1, N + 1):
        d = ref - hind_feet(f)
        corr[f] = corr[f] + Vector((0, d.y, d.z))
    C.bake_pose(arm, "Roar", N, pose, extra, lambda f: {"root": corr[f]})
err = max((ref - hind_feet(f)).length for f in range(1, N + 1))
low = min(min(arm.pose.bones[n].head.z for n in ("Front_Leg_Tip_L", "Front_Leg_Tip_R"))
          for f in range(1, N + 1) if bpy.context.scene.frame_set(f) is None)
print("Deer: Roar cuite (v3), écart max sabots arrière = %.4f, sabot avant le plus bas = %.3f" % (err, low))
