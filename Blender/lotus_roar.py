# Boss 3 (Lotus de la Source) : clip « Roar » ajouté le 2026-12-05 (cri du boss) sans reconstruire le modèle.
# À lancer dans Archon.blend (collections Lotus + LotusRig déjà construites par lotus_build.py / lotus_rig.py).
# Reprend la fonction pose() de lotus_rig.py à l'identique. Le cri : la fleur se ramasse, puis S'OUVRE D'UN COUP en
# grand, le cœur de cristal jaillit, enfle et vibre, les racines se tordent ; retour au repos.
import bpy, math, json
from mathutils import Vector, Quaternion, Euler

FPS = 60
def V(*a): return Vector(a)
src = bpy.data.collections['Lotus']
rig = bpy.data.objects['Lotus_Rig']
PET = []
for o in src.objects:
    if o.name.startswith('Lotus_Petal_'):
        wi, k, a = o['whorl'], o.name.split('_')[-1], o['azimuth']
        PET.append(('P%d_%s' % (wi, k), wi, a, V(-math.sin(a), math.cos(a), 0)))
NROOTS = len(json.loads(src.objects['Lotus_Roots']['roots']))

REST_Q = {b.name: b.matrix_local.to_quaternion() for b in rig.data.bones}
S = math.sin
def ease(x): x = max(0.0, min(1.0, x)); return x * x * (3 - 2 * x)
def keyed(keys, t):
    for (t0, v0), (t1, v1) in zip(keys, keys[1:]):
        if t0 <= t <= t1: return v0 + (v1 - v0) * ease((t - t0) / (t1 - t0))
    return keys[-1][1]

def pose(t, open_=(0, 0, 0), wave=1.0, speed=1, body_rx=0.0, body_z=0.0, heart_up=0.0, heart_spin=1.0, heart_scale=0.0,
         tremble=0.0, root_amp=1.0, front_snap=0.0, droop=(0, 0, 0), body_scale=0.0):
    w = 2 * math.pi * t * speed; P = {}
    P['Body'] = (Euler((math.radians(body_rx + 1.2 * wave * S(w)), 0, math.radians(1.5 * wave * S(w + 1))), 'XYZ').to_quaternion(), V(0, 0, body_z + 0.12 * wave * S(w)), body_scale)
    P['Heart'] = (Quaternion(V(0, 0, 1), math.radians(45 * heart_spin * t * (1 if speed else 0))), V(0, 0, heart_up + 0.08 * S(w * 2)), heart_scale + 0.03 * S(w * 2))
    P['Pod'] = (Quaternion(), V(0, 0, 0), 0.02 * S(w * 2 + 1))
    for name, wi, a, side in PET:
        base = open_[wi] + droop[wi] + wave * (2.5 + 1.5 * wi) * S(w + a * 2) + tremble * S(w * 7 + a * 3)
        if front_snap and wi == 0: base += front_snap * max(0.0, -math.sin(a)) ** 2
        for i in range(3):
            ang = base * (0.65, 0.25, 0.15)[i] + droop[wi] * (0, 0.35, 0.5)[i]
            P['%s_%d' % (name, i)] = (Quaternion(side, math.radians(ang)), V(0, 0, 0), 0.0)
    for ri in range(NROOTS):
        aa = 2 * math.pi * ri / 6 + 0.5; side = V(-math.sin(aa), math.cos(aa), 0)
        for i in range(3):
            P['R%d_%d' % (ri, i)] = (Quaternion(side, math.radians(root_amp * 6 * S(w * 2 - i * 1.1 + ri))) @ Quaternion(V(0, 0, 1), math.radians(root_amp * 5 * S(w + ri - i))), V(0, 0, 0), 0.0)
    return P

def clip_roar(t):
    k = keyed([(0, 0.0), (0.14, -0.35), (0.26, 1.0), (0.78, 1.0), (1.0, 0.0)], t)      # -0.35 = se ramasse, 1 = grand ouvert
    shake = keyed([(0, 0.0), (0.26, 0.0), (0.3, 1.0), (0.74, 1.0), (0.85, 0.0), (1.0, 0.0)], t)
    o = (18 * k, 34 * k, 40 * k)
    return pose(t, open_=o, wave=0.4, speed=1, body_rx=-5 * max(k, 0) + 4 * min(k, 0), body_z=0.1 * max(k, 0),
                heart_up=0.55 * max(k, 0) + 0.4 * min(k, 0), heart_spin=2, heart_scale=0.22 * max(k, 0),
                tremble=3.5 * shake, root_amp=1 + 2.5 * shake)

def apply(P):
    for pb in rig.pose.bones:
        q, loc, sc = P.get(pb.name, (Quaternion(), V(0, 0, 0), 0.0))
        r = REST_Q[pb.name]
        pb.rotation_quaternion = r.inverted() @ q @ r
        pb.location = r.inverted() @ loc
        s = 1.0 + sc; pb.scale = (s, s, s)

old = bpy.data.actions.get('Lotus_Roar')
if old: bpy.data.actions.remove(old)
act = bpy.data.actions.new('Lotus_Roar'); act.use_fake_user = True
prev = rig.animation_data.action
rig.animation_data.action = act
N = int(round(2.0 * FPS))
for f in range(N + 1):
    apply(clip_roar(f / N))
    for pb in rig.pose.bones:
        pb.keyframe_insert('rotation_quaternion', frame=f); pb.keyframe_insert('location', frame=f); pb.keyframe_insert('scale', frame=f)
act.frame_range = (0, N)
print('Lotus_Roar', N, 'images')
