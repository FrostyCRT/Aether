"""Médaillon de la bannière du défi (2026-12-21) : disque d'émail nuit, cerclage de laiton clouté, deux épées croisées.
blender -b --python Blender/build_challenge_medal.py -> Assets/Resources/UI/ChallengeMedal.png (512, fond transparent)"""
import bpy, math, os
from mathutils import Vector
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def mat(name, col, metal, rough, bump=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    b = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = rough
    if bump:
        nz = nt.nodes.new('ShaderNodeTexNoise'); nz.inputs['Scale'].default_value = 5; nz.inputs['Detail'].default_value = 3
        bp = nt.nodes.new('ShaderNodeBump'); bp.inputs['Strength'].default_value = bump; bp.inputs['Distance'].default_value = 0.05
        nt.links.new(nz.outputs['Fac'], bp.inputs['Height']); nt.links.new(bp.outputs[0], b.inputs['Normal'])
    return m


BRASS = mat("brass", (0.86, 0.50, 0.14), 1.0, 0.30, 0.25)
DARK = mat("brassdark", (0.30, 0.15, 0.05), 1.0, 0.45, 0.2)
ENAMEL = mat("enamel", (0.024, 0.020, 0.080), 0.1, 0.32)
STEEL = mat("steel", (0.74, 0.79, 0.90), 1.0, 0.26, 0.12)
GRIP = mat("grip", (0.16, 0.055, 0.03), 0.0, 0.6, 0.3)
GEM = mat("gem", (0.30, 0.16, 0.95), 0.0, 0.12)
next(n for n in GEM.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Emission Color'].default_value = (0.35, 0.2, 1, 1)
next(n for n in GEM.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Emission Strength'].default_value = 0.7


def fin(o, m, bevel=0.0):
    o.data.materials.append(m)
    if bevel:
        b = o.modifiers.new("b", 'BEVEL'); b.width = bevel; b.segments = 3
    for p in o.data.polygons: p.use_smooth = True
    w = o.modifiers.new("w", 'WEIGHTED_NORMAL')
    return o


def cyl(r, h, z, m, bevel=0.02, v=128):
    bpy.ops.mesh.primitive_cylinder_add(vertices=v, radius=r, depth=h, location=(0, 0, z)); return fin(bpy.context.object, m, bevel)


def tor(R, r, z, m):
    bpy.ops.mesh.primitive_torus_add(major_radius=R, minor_radius=r, major_segments=128, minor_segments=24, location=(0, 0, z)); return fin(bpy.context.object, m)


cyl(1.0, 0.16, 0, DARK, 0.04); tor(0.93, 0.085, 0.07, BRASS); cyl(0.86, 0.10, 0.06, ENAMEL, 0.01); tor(0.80, 0.022, 0.115, BRASS)
for i in range(12):
    a = i / 12 * math.tau + math.tau / 24
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=0.034, location=(math.cos(a) * 0.93, math.sin(a) * 0.93, 0.155)); fin(bpy.context.object, BRASS)


def prism(pts, z0, ridge, m, name):
    """Contour 2D (x, y) avec arête centrale relevée : lame."""
    n = len(pts); vs = [(x, y, z0) for x, y in pts] + [(0, pts[0][1], z0 + ridge), (0, max(p[1] for p in pts) - 0.10, z0 + ridge)]
    me = bpy.data.meshes.new(name)
    # pts : bas-gauche, haut-gauche, pointe, haut-droite, bas-droite
    me.from_pydata(vs, [], [(0, 5, 6, 1), (1, 6, 2), (2, 6, 3), (3, 6, 5, 4), (0, 4, 5)]); me.update()
    o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); me.materials.append(m)
    b = o.modifiers.new("s", 'SOLIDIFY'); b.thickness = 0.03
    return o


def sword(angle, z):
    p = bpy.data.objects.new("sword", None); sc.collection.objects.link(p)
    parts = [prism([(-0.072, -0.26), (-0.060, 0.60), (0, 0.78), (0.060, 0.60), (0.072, -0.26)], z, 0.05, STEEL, "blade")]
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, -0.29, z + 0.03)); o = bpy.context.object; o.scale = (0.33, 0.075, 0.085); bpy.ops.object.transform_apply(location=False, scale=True); parts.append(fin(o, BRASS, 0.025))
    for s in (-1, 1):
        bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=0.055, location=(s * 0.165, -0.29, z + 0.03)); parts.append(fin(bpy.context.object, BRASS))
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.042, depth=0.24, location=(0, -0.44, z + 0.03), rotation=(math.pi / 2, 0, 0)); parts.append(fin(bpy.context.object, GRIP, 0.01))
    for k in range(4):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.043, minor_radius=0.008, location=(0, -0.36 - k * 0.05, z + 0.03), rotation=(math.pi / 2, 0, 0)); parts.append(fin(bpy.context.object, BRASS))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=14, radius=0.068, location=(0, -0.60, z + 0.03)); parts.append(fin(bpy.context.object, BRASS))
    for o in parts: o.parent = p
    p.rotation_euler = (0, 0, angle); return p


sword(math.radians(42), 0.14); sword(math.radians(-42), 0.24)
bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=0.085, location=(0, 0, 0.33)); g = bpy.context.object; g.scale.z = 0.6; fin(g, GEM)
tor(0.095, 0.022, 0.32, BRASS)

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.12; cam.location = (0, 0, 6)


def area(loc, e, size, col):
    l = bpy.data.lights.new("a", 'AREA'); l.energy = e; l.size = size; l.color = col
    o = bpy.data.objects.new("a", l); sc.collection.objects.link(o); o.location = loc; o.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()


area((-2.2, 2.8, 3.2), 260, 1.6, (1, .92, .78)); area((2.6, -1.6, 2.4), 70, 2, (.62, .60, 1)); area((0, 3.5, 1.2), 90, 1, (1, .85, .6))
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
nt = w.node_tree; bg = next(n for n in nt.nodes if n.type == 'BACKGROUND')   # dégradé : sans lui le métal reflète du noir
tc = nt.nodes.new('ShaderNodeTexCoord'); sp = nt.nodes.new('ShaderNodeSeparateXYZ'); rp = nt.nodes.new('ShaderNodeValToRGB')
nt.links.new(tc.outputs['Generated'], sp.inputs[0]); nt.links.new(sp.outputs['Y'], rp.inputs[0]); nt.links.new(rp.outputs[0], bg.inputs[0])
rp.color_ramp.elements[0].color = (.10, .09, .22, 1); rp.color_ramp.elements[1].color = (1, .88, .68, 1); rp.color_ramp.elements[1].position = 0.75
bg.inputs[1].default_value = 0.8
sc.render.engine = 'CYCLES'; sc.cycles.samples = 96; sc.cycles.use_denoising = True
try:
    pr = bpy.context.preferences.addons['cycles'].preferences; pr.compute_device_type = 'OPTIX'; pr.get_devices()
    for d in pr.devices: d.use = True
    sc.cycles.device = 'GPU'
except Exception as e: print(e)
sc.view_settings.view_transform = 'Standard'
sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = 512
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
sc.render.filepath = os.path.join(ROOT, "Assets", "Resources", "UI", "ChallengeMedal.png")
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Blender", "ChallengeMedal.blend"))
bpy.ops.render.render(write_still=True)
