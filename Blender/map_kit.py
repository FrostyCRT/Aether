"""Briques communes pour les décors de remparts des cartes (refonte du 2026-12-12).

Chaque pièce est une mosaïque de formes facettées (low-poly, ombrage plat) dont le matériau dépend de la hauteur et de l'orientation :
  bas des faces = teinte sombre (faux AO, ancre la pièce au sol), flancs = teinte moyenne, dessus = teinte claire (lisibilité
  vue de dessus avec la caméra à 65°).
Convention : pièce posée sur le plan z = 0, origine au centre de l'emprise, axe long = X. Export FBX (défauts Blender,
bake_space_transform) vers Assets/Game/3D Models/Maps/<kit>/<pièce>.fbx + catalogue JSON des dimensions et palette JSON.
"""
import bpy, bmesh, math, random, json, os
from mathutils import Vector, Matrix, Euler, noise

ROOT = r"C:/Users/jules/My project/Aether Storm Survivor/Assets/Game/3D Models/Maps"

PALETTE = {}          # nom -> {"color": "#rrggbb", "emission": "#rrggbb" | None, "strength": float}
CATALOG = {}          # nom de pièce -> {"kit", "min", "max", "mats"}


def hex_to_lin(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


def mat(name, color, emission=None, strength=0.0):
    PALETTE[name] = {"color": color, "emission": emission, "strength": strength}
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = hex_to_lin(color) + [1.0]
    bsdf.inputs["Roughness"].default_value = 0.85
    m.diffuse_color = hex_to_lin(color) + [1.0]
    return m


def reset_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)


class Piece:
    def __init__(self, name, kit, seed=0):
        self.name, self.kit = name, kit
        self.bm = bmesh.new()
        self.mats = []
        self.rng = random.Random(seed)
        self.seed = seed

    def mi(self, matname):
        if matname not in self.mats:
            self.mats.append(matname)
        return self.mats.index(matname)

    # -- affectation du matériau par face : bas / flanc / dessus -------------------------------------------------------
    def _shade(self, faces, ramp, low_h):
        low, mid, top = (self.mi(ramp[0]), self.mi(ramp[1]), self.mi(ramp[2]))
        for f in faces:
            if f.normal.z > 0.55:
                f.material_index = top
            elif f.calc_center_median().z < low_h:
                f.material_index = low
            else:
                f.material_index = mid

    def _xf(self, verts, scale=(1, 1, 1), rot=(0, 0, 0), loc=(0, 0, 0)):
        m = Matrix.Translation(loc) @ Euler(rot).to_matrix().to_4x4() @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        bmesh.ops.transform(self.bm, matrix=m, verts=verts)

    def _jit(self, verts, amp):
        if amp <= 0:
            return
        for v in verts:
            v.co += Vector((self.rng.uniform(-amp, amp), self.rng.uniform(-amp, amp), self.rng.uniform(-amp, amp)))

    @staticmethod
    def _faces(verts):
        return list({f for v in verts for f in v.link_faces})

    def _round_off(self, before, bevel, wear, segments=2):
        """Pierre usée par le temps : arêtes adoucies (biseau) + petits éclats irréguliers. Retourne les sommets de la pièce."""
        new_faces = [f for f in self.bm.faces if f not in before]
        edges = list({e for f in new_faces for e in f.edges})
        res = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, offset_type='OFFSET', segments=segments, profile=0.55,
                              affect='EDGES', clamp_overlap=True)
        new_faces = [f for f in self.bm.faces if f not in before]
        verts = list({v for f in new_faces for v in f.verts})
        if wear > 0:
            for v in verts:
                n = noise.noise(v.co * 2.3 + Vector((self.seed * 7.1, 3.3, 1.7)))
                v.co += Vector((n, noise.noise(v.co * 2.3 + Vector((9.0, 1.0, 5.0))), noise.noise(v.co * 2.3 + Vector((2.0, 8.0, 4.0))))) * wear
        return verts

    # -- primitives ----------------------------------------------------------------------------------------------------
    def box(self, loc, size, ramp, rot_z=0.0, tilt=(0.0, 0.0), jitter=0.0, low_h=0.35, top_jitter=0.0, pivot='base', bevel=None, wear=0.05):
        """Bloc : loc = centre de la BASE (x, y, z), ou du bloc si pivot='center'. bevel=None : arrondi automatique (pierre ancienne)."""
        before = set(self.bm.faces)
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = res["verts"]
        for v in verts:
            v.co.z += 0.5 if pivot == 'base' else 0.0
        self._jit(verts, jitter)
        if top_jitter > 0:
            for v in verts:
                if v.co.z > 0.9:   # sommet : on casse la ligne de crête (jitter exprimé en mètres)
                    v.co.z += self.rng.uniform(-top_jitter, top_jitter) / max(size[2], 1e-4)
        self._xf(verts, scale=size, rot=(tilt[0], tilt[1], rot_z), loc=loc)
        if bevel is None:
            bevel = min(0.28, max(0.05, 0.22 * min(size)))
        if bevel > 0:
            verts = self._round_off(before, bevel, wear)
        self._shade(self._faces(verts), ramp, low_h)
        return verts

    def blob(self, loc, radii, ramp, subdiv=2, amp=0.15, low_h=0.35, rot_z=0.0, squash_bottom=True):
        """Rocher / feuillage : icosphère déformée. loc = centre ; la moitié basse est aplatie (posé, pas flottant)."""
        res = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=1.0)
        verts = res["verts"]
        ox, oy, oz = (self.rng.uniform(-50, 50) for _ in range(3))
        for v in verts:
            n = noise.noise(Vector((v.co.x * 1.6 + ox, v.co.y * 1.6 + oy, v.co.z * 1.6 + oz)))
            v.co *= (1.0 + n * amp)
            if squash_bottom and v.co.z < 0:
                v.co.z *= 0.45
        self._xf(verts, scale=radii, rot=(0, 0, rot_z), loc=loc)
        self._shade(self._faces(verts), ramp, low_h)
        return verts

    def cyl(self, loc, r0, r1, h, ramp, segs=8, rot=(0, 0, 0), jitter=0.0, low_h=0.35, cap_top=True, center=False, bevel=0.0, wear=0.03):
        """Cylindre / cône tronqué ; loc = centre de la base (ou du volume si center=True)."""
        before = set(self.bm.faces)
        res = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r0, radius2=r1, depth=h)
        verts = res["verts"]
        for v in verts:
            v.co.z += 0.0 if center else h * 0.5
        self._jit(verts, jitter)
        self._xf(verts, rot=rot, loc=loc)
        if bevel > 0:
            verts = self._round_off(before, bevel, wear)
        self._shade(self._faces(verts), ramp, low_h)
        return verts

    def crystal(self, loc, h, r, ramp, tilt=(0.0, 0.0), rot_z=0.0):
        """Cristal de mana : prisme hexagonal + pointe. loc = base."""
        body = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=6, radius1=r, radius2=r * 0.86, depth=h * 0.68)
        bv = body["verts"]
        for v in bv:
            v.co.z += h * 0.34
        tip = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=6, radius1=r * 0.86, radius2=r * 0.04, depth=h * 0.32)
        tv = tip["verts"]
        for v in tv:
            v.co.z += h * 0.68 + h * 0.16
        allv = bv + tv
        self._xf(allv, rot=(tilt[0], tilt[1], rot_z), loc=loc)
        self._shade(self._faces(allv), ramp, 0.01)
        return allv

    # -- finalisation ----------------------------------------------------------------------------------------------------
    def finish(self, floor=-0.25):
        for v in self.bm.verts:
            if v.co.z < floor:
                v.co.z = floor
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for p in me.polygons:
            p.use_smooth = False
        for mn in self.mats:
            me.materials.append(bpy.data.materials[mn])
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        mn = Vector((min(v.co.x for v in me.vertices), min(v.co.y for v in me.vertices), min(v.co.z for v in me.vertices)))
        mx = Vector((max(v.co.x for v in me.vertices), max(v.co.y for v in me.vertices), max(v.co.z for v in me.vertices)))
        CATALOG[self.name] = {"kit": self.kit, "min": [round(x, 3) for x in mn], "max": [round(x, 3) for x in mx], "mats": list(self.mats),
                              "tris": sum(len(p.vertices) - 2 for p in me.polygons)}
        return ob


def export_all(kit, objs):
    d = os.path.join(ROOT, kit)
    os.makedirs(d, exist_ok=True)
    for o in objs:
        loc = o.location.copy()
        o.location = (0, 0, 0)
        bpy.ops.object.select_all(action="DESELECT")
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        bpy.ops.export_scene.fbx(filepath=os.path.join(d, o.name + ".fbx"), use_selection=True, object_types={'MESH'},
                                 mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                                 apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True)
        o.location = loc
    with open(os.path.join(ROOT, kit + "_palette.txt"), "w", encoding="utf-8") as f:   # lu par MapKitSetup.cs (Unity) : nom;couleur;émission;force
        for n, c in PALETTE.items():
            f.write("%s;%s;%s;%s\n" % (n, c["color"], c["emission"] or "-", c["strength"]))
    with open(os.path.join(ROOT, kit + "_catalog.json"), "w", encoding="utf-8") as f:
        json.dump({"palette": PALETTE, "pieces": {k: v for k, v in CATALOG.items() if v["kit"] == kit}}, f, indent=1)


def layout_row(objs, gap=2.0):
    x = 0.0
    for o in objs:
        w = max(v.co.x for v in o.data.vertices) - min(v.co.x for v in o.data.vertices)
        o.location = (x + w * 0.5, 0, 0)
        x += w + gap
