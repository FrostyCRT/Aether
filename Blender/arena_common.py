# Base commune des 3 arènes : socle carré, racine tournée de 45° (vue en coin / losange), caméra, rendu.
import sys, importlib, math, random
sys.path.insert(0, r'C:\Users\jules\My project\Aether\Blender')
import bpy
from mathutils import Vector
import diorama_kit as K, diorama_props as P, diorama_kit2 as K2, diorama_kit3 as K3, diorama_enemies as E
for m in (K, P, K2, K3, E):
    importlib.reload(m)

W = 7.4
GZ = 0.74 + 0.34


def begin(seed, grass_stops, grass_name, soil_rgb=None):
    bpy.context.window.scene = bpy.data.scenes['Scene']
    for o in list(bpy.data.objects):
        if o.name.startswith('ENEMY_'):
            bpy.data.objects.remove(o, do_unlink=True)
    K.reset_scene()
    rng = random.Random(seed)
    coll = bpy.data.collections.new('Diorama')
    bpy.context.scene.collection.children.link(coll)
    mats, inner = K.build_plaque(coll, W, W)
    grass, gmat = K.build_grass_top(coll, inner, GZ - 0.02, stops=grass_stops, name=grass_name)
    top = GZ - 0.02 + 0.16
    return dict(coll=coll, rng=rng, inner=inner, top=top, Z=top - 0.02, grass=grass, mats=mats)


def finish(ctx, enemy_objs=(), res=(1500, 1400), dist=30.0, pitch=47.0, target=(0, 0, 2.3)):
    """Parente tout ce qui est dans la collection (et les ennemis) à une racine tournée de 45°."""
    root = bpy.data.objects.new('DioRoot', None)
    bpy.context.scene.collection.objects.link(root)
    root.rotation_euler[2] = math.radians(45)
    for o in list(ctx['coll'].objects) + list(enemy_objs):
        if o.parent is None:
            o.parent = root
    K.setup_camera(target=target, dist=dist, pitch=pitch, lens=80, res=res)
    K.setup_render(samples=64)
    return root


def place_enemy(objs, scale, loc, rot_z=0.0, tilt=(0, 0), lift=0.0, Zbase=None):
    """Pose un ennemi (liste d'objets figés) : échelle, position locale, orientation, pieds posés sur Zbase."""
    for o in objs:
        o.scale = (scale,) * 3
        o.rotation_euler = (math.radians(tilt[0]), math.radians(tilt[1]), math.radians(rot_z))
        o.location = (loc[0], loc[1], 0)
    bpy.context.view_layer.update()
    zmin = min((o.matrix_world @ v.co).z for o in objs for v in o.data.vertices)
    for o in objs:
        o.location.z += (Zbase if Zbase is not None else loc[2]) - zmin + lift


def rnd_avoid(avoid):
    return avoid


def tow(p):
    """Point local -> monde (la racine est tournée de 45°) : pour placer les lumières, qui ne sont pas parentées."""
    c, sn = math.cos(math.radians(45)), math.sin(math.radians(45))
    return (p[0] * c - p[1] * sn, p[0] * sn + p[1] * c, p[2])
