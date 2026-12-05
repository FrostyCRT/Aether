# Outils communs aux animations ajoutées aux boss (2026-12-05) : cri, morsure du dragon, mort.
# Principe : on « cuit » une nouvelle action image par image = pose d'une action existante (vol battu, repos...)
# + des décalages de rotation exprimés en axes MONDE (plus simples à penser : X = flanc, -Y = museau, Z = haut),
# convertis dans le repère de chaque os. Les clés de décalage sont interpolées en douceur (smoothstep).
import bpy, math
from mathutils import Quaternion, Vector


def _smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def track(keys, f):
    """keys = [(frame, value), ...] triées ; valeur interpolée (float ou Vector) à l'image f."""
    if f <= keys[0][0]:
        return keys[0][1]
    for (f0, v0), (f1, v1) in zip(keys, keys[1:]):
        if f <= f1:
            t = _smooth((f - f0) / float(f1 - f0)) if f1 > f0 else 1.0
            return v0 + (v1 - v0) * t
    return keys[-1][1]


def base_pose(action, t):
    """{bone: {'rot': Quaternion, 'loc': Vector}} lus directement dans les courbes de l'action, au temps t."""
    slot = action.slots[0]
    cb = action.layers[0].strips[0].channelbag(slot)
    out = {}
    for fc in cb.fcurves:
        if not fc.data_path.startswith('pose.bones["'):
            continue
        bone = fc.data_path.split('"')[1]
        prop = fc.data_path.split('.')[-1]
        d = out.setdefault(bone, {'rot': [1, 0, 0, 0], 'loc': [0, 0, 0]})
        if prop == 'rotation_quaternion':
            d['rot'][fc.array_index] = fc.evaluate(t)
        elif prop == 'location':
            d['loc'][fc.array_index] = fc.evaluate(t)
    return {b: {'rot': Quaternion(v['rot']).normalized(), 'loc': Vector(v['loc'])} for b, v in out.items()}


def bake(arm, name, n_frames, base_fn, rot_fn, loc_fn=None):
    """base_fn(f) -> (action, temps) ; rot_fn(f) -> {bone: [(axe_monde Vector, degrés), ...]} ;
    loc_fn(f) -> {bone: Vector monde}. Crée/écrase l'action `name` (images 1..n_frames)."""
    old = bpy.data.actions.get(name)
    if old:
        bpy.data.actions.remove(old)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data.action = act
    pbs = arm.pose.bones
    for f in range(1, n_frames + 1):
        src, t = base_fn(f)
        pose = base_pose(src, t)
        rots = rot_fn(f)
        locs = loc_fn(f) if loc_fn else {}
        for pb in pbs:
            p = pose.get(pb.name, {'rot': Quaternion(), 'loc': Vector()})
            q = p['rot'].copy()
            loc = p['loc'].copy()
            inv = pb.bone.matrix_local.to_3x3().inverted()
            for axis, deg in rots.get(pb.name, []):
                if abs(deg) < 1e-4:
                    continue
                q = q @ Quaternion((inv @ Vector(axis)).normalized(), math.radians(deg))
            if pb.name in locs:
                loc = loc + inv @ Vector(locs[pb.name])
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = q
            pb.location = loc
            pb.keyframe_insert('rotation_quaternion', frame=f)
            pb.keyframe_insert('location', frame=f)
    return act


# ---- Ajouté le 2026-12-05 (cerf : brame refait à partir des poses de l'artiste) ----
def blend_pose(a, b, w):
    """Mélange de deux poses {bone: {'rot','loc'}} (slerp des rotations, lerp des positions), w = part de b."""
    out = {}
    for bone in set(a) | set(b):
        pa = a.get(bone, {'rot': Quaternion(), 'loc': Vector()})
        pb = b.get(bone, {'rot': Quaternion(), 'loc': Vector()})
        out[bone] = {'rot': pa['rot'].slerp(pb['rot'], w), 'loc': pa['loc'].lerp(pb['loc'], w)}
    return out


def bake_pose(arm, name, n_frames, pose_fn, rot_fn=None, loc_fn=None):
    """Comme bake(), mais pose_fn(f) rend directement la pose de base (ex. un mélange de deux actions)."""
    old = bpy.data.actions.get(name)
    if old:
        bpy.data.actions.remove(old)
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    arm.animation_data.action = act
    for f in range(1, n_frames + 1):
        pose = pose_fn(f)
        rots = rot_fn(f) if rot_fn else {}
        locs = loc_fn(f) if loc_fn else {}
        for pb in arm.pose.bones:
            p = pose.get(pb.name, {'rot': Quaternion(), 'loc': Vector()})
            q = p['rot'].copy()
            loc = p['loc'].copy()
            inv = pb.bone.matrix_local.to_3x3().inverted()
            for axis, deg in rots.get(pb.name, []):
                if abs(deg) > 1e-4:
                    q = q @ Quaternion((inv @ Vector(axis)).normalized(), math.radians(deg))
            if pb.name in locs:
                loc = loc + inv @ Vector(locs[pb.name])
            pb.rotation_mode = 'QUATERNION'
            pb.rotation_quaternion = q
            pb.location = loc
            pb.keyframe_insert('rotation_quaternion', frame=f)
            pb.keyframe_insert('location', frame=f)
    return act
