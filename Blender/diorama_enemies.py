# Importe les ennemis du jeu (modèles Tripo / Mixamo) et les fige dans une pose, pour le diorama. 2026-12-02.
import bpy, os, math
from mathutils import Vector, Matrix

BASE = r'C:\Users\jules\My project\Aether\Assets\Game\3D Models\Ennemi'


def _clean_helpers(names):
    for n in list(names):
        if n.startswith('Icosphere') and n in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)


def bake_pose(arm, meshes, coll):
    """Fige la pose actuelle de l'armature dans des maillages indépendants (sans armature)."""
    dg = bpy.context.evaluated_depsgraph_get()
    out = []
    for m in meshes:
        ev = m.evaluated_get(dg)
        me = bpy.data.meshes.new_from_object(ev, preserve_all_data_layers=True, depsgraph=dg)
        o = bpy.data.objects.new(coll.name + '_' + str(len(out)), me)
        o.matrix_world = m.matrix_world.copy()
        for slot in m.material_slots:
            pass
        coll.objects.link(o)
        out.append(o)
    return out


def import_enemy(kind, coll_name, frame=None, pose_fn=None, anim_file=None):
    """kind : 'wolf' | 'golem' | 'drake'. Retourne la liste des objets figés (dans la collection coll_name)."""
    scene = bpy.context.scene
    coll = bpy.data.collections.get(coll_name) or bpy.data.collections.new(coll_name)
    if coll.name not in scene.collection.children:
        scene.collection.children.link(coll)
    before = set(bpy.data.objects)
    if kind == 'wolf':
        bpy.ops.import_scene.gltf(filepath=os.path.join(BASE, 'exported-model (1).glb'))
    elif kind == 'drake':
        bpy.ops.import_scene.gltf(filepath=os.path.join(BASE, 'Drake.glb'))
    elif kind == 'golem':
        bpy.ops.import_scene.fbx(filepath=os.path.join(BASE, 'Golem', 'Golem.fbx'))
    elif kind == 'golem_attack':
        bpy.ops.import_scene.fbx(filepath=os.path.join(BASE, '..', 'Animation', 'Enemy', 'Golem', 'Attack.fbx'))
    elif kind == 'golem_walk':
        bpy.ops.import_scene.fbx(filepath=os.path.join(BASE, '..', 'Animation', 'Enemy', 'Golem', 'Walking.fbx'))
    new_names = [o.name for o in bpy.data.objects if o not in before]
    _clean_helpers(new_names)
    new = [bpy.data.objects[n] for n in new_names if n in bpy.data.objects]
    arm = next((o for o in new if o.type == 'ARMATURE'), None)
    meshes = [o for o in new if o.type == 'MESH']
    if pose_fn:
        pose_fn(arm)
    bpy.context.view_layer.update()
    baked = bake_pose(arm, meshes, coll)
    # on supprime les objets importés (armature + maillages d'origine)
    for n in [o.name for o in new]:
        if n in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    for o in list(bpy.data.objects):
        if o.type == 'EMPTY' and o.parent is None and not o.children and o.name not in ('Dio',):
            pass
    return baked


# --------------------------------------------------------------------------------------------------- retarget Mixamo -> Tripo
GOLEM_MAP = [('mixamorig:Hips', 'Pelvis'), ('mixamorig:Spine', 'Waist'), ('mixamorig:Spine1', 'Spine01'), ('mixamorig:Spine2', 'Spine02'),
             ('mixamorig:Neck', 'NeckTwist01'), ('mixamorig:Head', 'Head'),
             ('mixamorig:LeftShoulder', 'L_Clavicle'), ('mixamorig:LeftArm', 'L_Upperarm'), ('mixamorig:LeftForeArm', 'L_Forearm'), ('mixamorig:LeftHand', 'L_Hand'),
             ('mixamorig:RightShoulder', 'R_Clavicle'), ('mixamorig:RightArm', 'R_Upperarm'), ('mixamorig:RightForeArm', 'R_Forearm'), ('mixamorig:RightHand', 'R_Hand'),
             ('mixamorig:LeftUpLeg', 'L_Thigh'), ('mixamorig:LeftLeg', 'L_Calf'), ('mixamorig:LeftFoot', 'L_Foot'), ('mixamorig:LeftToeBase', 'L_ToeBase'),
             ('mixamorig:RightUpLeg', 'R_Thigh'), ('mixamorig:RightLeg', 'R_Calf'), ('mixamorig:RightFoot', 'R_Foot'), ('mixamorig:RightToeBase', 'R_ToeBase')]


def retarget(src, dst, mapping, frame):
    scene = bpy.context.scene
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    order = {b.name: i for i, b in enumerate(dst.data.bones)}
    for sname, dname in sorted(mapping, key=lambda m: order.get(m[1], 999)):
        sb = src.pose.bones.get(sname)
        db = dst.pose.bones.get(dname)
        if sb is None or db is None:
            continue
        sdata = src.data.bones[sname]
        ddata = dst.data.bones[dname]
        Rs_pose = (src.matrix_world @ sb.matrix).to_3x3().normalized()
        Rs_rest = (src.matrix_world @ sdata.matrix_local).to_3x3().normalized()
        delta = Rs_pose @ Rs_rest.inverted()
        Rd_rest = (dst.matrix_world @ ddata.matrix_local).to_3x3().normalized()
        cur = dst.matrix_world @ db.matrix
        M = Matrix.Translation(cur.translation) @ (delta @ Rd_rest).to_4x4()
        db.matrix = dst.matrix_world.inverted() @ M
        bpy.context.view_layer.update()


def import_golem(coll_name, frame=40):
    """Golem (rig Tripo) animé avec l'attaque Mixamo du jeu, figé à l'image `frame`."""
    scene = bpy.context.scene
    coll = bpy.data.collections.get(coll_name) or bpy.data.collections.new(coll_name)
    if coll.name not in scene.collection.children:
        scene.collection.children.link(coll)
    b0 = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(BASE, 'Golem', 'Golem.fbx'))
    g = [o for o in bpy.data.objects if o not in b0]
    garm = next(o for o in g if o.type == 'ARMATURE')
    gmesh = [o for o in g if o.type == 'MESH']
    b1 = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(BASE, '..', 'Animation', 'Enemy', 'Golem', 'Attack.fbx'))
    a = [o for o in bpy.data.objects if o not in b1]
    aarm = next(o for o in a if o.type == 'ARMATURE')
    retarget(aarm, garm, GOLEM_MAP, frame)
    baked = bake_pose(garm, gmesh, coll)
    for n in [o.name for o in g + a]:
        if n in bpy.data.objects:
            bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    return baked


# --------------------------------------------------------------------------------------------------- dragon : pose manuelle
def rot_about(arm, bone_name, axis, deg, pivot='head'):
    """Tourne un os autour d'un axe (repère de l'armature) en pivotant sur sa tête."""
    pb = arm.pose.bones[bone_name]
    cur = pb.matrix.copy()                      # repère armature
    head = Vector(arm.data.bones[bone_name].head_local) if pivot == 'rest' else cur.translation.copy()
    R = Matrix.Rotation(math.radians(deg), 4, axis)
    pb.matrix = Matrix.Translation(head) @ R @ Matrix.Translation(-head) @ cur
    bpy.context.view_layer.update()


def pose_drake(arm, wing_up=60.0, head_up=10.0, tail_curl=20.0):
    order = ['shoulder_l', 'wing_1_l', 'wing_2_l', 'wing_3_l', 'wing_4_l', 'wing_5_l',
             'shoulder_r', 'wing_1_r', 'wing_2_r', 'wing_3_r', 'wing_4_r', 'wing_5_r']
    # ailes : on lève chaque épaule autour de l'axe long du corps (Y)
    rot_about(arm, 'shoulder_l', 'Y', wing_up)
    rot_about(arm, 'shoulder_r', 'Y', -wing_up)
    # les extrémités se replient un peu vers l'arrière-haut
    for side, sgn in (('l', 1), ('r', -1)):
        rot_about(arm, 'wing_3_' + side, 'Y', sgn * 12)
        rot_about(arm, 'wing_5_' + side, 'Y', sgn * 22)
    # tête relevée, cou en S
    rot_about(arm, 'spine_3', 'X', head_up * 0.6)
    rot_about(arm, 'head', 'X', head_up)
    # queue qui s'enroule vers le côté
    rot_about(arm, 'tail_2', 'Z', tail_curl)
    rot_about(arm, 'tail_4', 'Z', tail_curl)
