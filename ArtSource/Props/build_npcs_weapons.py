"""
Procedural build + rigging + animation of OVION's Villager/NPC character and stylized weapons/tools:
  - Assets/OVION/Resources/OVION/Characters/NPC/Villager.fbx  (multi-material slots: Cloth, Trim, Skin, Hair, Leather + 3 Actions: Idle, Walk, Talk)
  - Assets/OVION/Resources/OVION/Weapons/Weapon_<Type>.fbx    (Sword, MagicSword, Axe, Pickaxe, Bow, Shield, Staff; vertex-colored 'Col')
  - ArtSource/Props/NpcAndWeapons.blend
"""
import math
import os
import sys
import bpy
import bmesh
from mathutils import Euler, Matrix, Quaternion, Vector as V

sys.path.append(os.path.expanduser("~/.cache/ovion-blender-pylib"))
sys.path.insert(0, os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "Creatures")))
import build_creatures as bc

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
NPC_OUT = os.path.join(PROJECT, "Assets", "OVION", "Resources", "OVION", "Characters", "NPC")
WPN_OUT = os.path.join(PROJECT, "Assets", "OVION", "Resources", "OVION", "Weapons")
BLEND_OUT = os.path.join(HERE, "NpcAndWeapons.blend")


# ------------------------------------------------------------------ Multi-material Mesh Builder for Villager
class MultiMatMesh:
    def __init__(self, name, mat_names):
        self.name = name
        self.bm = bmesh.new()
        self.mat_names = list(mat_names)
        self.face_mat = {}
        self.face_bone = {}

    def _add(self, tmp, mat_name, bone=None):
        mi = self.mat_names.index(mat_name)
        start = len(self.bm.faces)
        me = bpy.data.meshes.new("_tmp")
        tmp.to_mesh(me)
        tmp.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        self.bm.faces.ensure_lookup_table()
        for i in range(start, len(self.bm.faces)):
            self.face_mat[i] = mi
            if bone is not None:
                self.face_bone[i] = bone

    def sphere(self, center, radii, mat_name, sub=2, rot=None, bone=None):
        tmp = bmesh.new()
        bmesh.ops.create_icosphere(tmp, subdivisions=sub, radius=1.0)
        rm = rot.to_matrix() if rot is not None else Matrix.Identity(3)
        c = V(center)
        for v in tmp.verts:
            p = V((v.co.x * radii[0], v.co.y * radii[1], v.co.z * radii[2]))
            v.co = (rm @ p) + c
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add(tmp, mat_name, bone)

    def cone(self, base, tip, r_base, r_tip, seg, mat_name, bone=None):
        tmp = bmesh.new()
        a, b = V(base), V(tip)
        d = b - a
        h = d.length
        if h < 1e-4:
            tmp.free()
            return
        bmesh.ops.create_cone(tmp, cap_ends=True, cap_tris=True, segments=seg,
                              radius1=max(r_base, 0.0005), radius2=max(r_tip, 0.0005), depth=h)
        rm = V((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
        mid = (a + b) * 0.5
        for v in tmp.verts:
            v.co = (rm @ v.co) + mid
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add(tmp, mat_name, bone)

    def box(self, center, size, mat_name, rot=None, bone=None):
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0)
        rm = rot.to_matrix() if rot is not None else Matrix.Identity(3)
        c = V(center)
        for v in tmp.verts:
            v.co = (rm @ V((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))) + c
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add(tmp, mat_name, bone)

    def loft(self, rings, mat_name, bone=None, cap_start=True, cap_end=True):
        """Lofted elliptical cross-section chain: rings = [(center, rx, ry), ...]."""
        tmp = bmesh.new()
        seg = 14
        loops = []
        for idx, (ctr, rx, ry) in enumerate(rings):
            c = V(ctr)
            if idx == 0:
                tan = (V(rings[1][0]) - c).normalized()
            elif idx == len(rings) - 1:
                tan = (c - V(rings[-2][0])).normalized()
            else:
                tan = (V(rings[idx + 1][0]) - V(rings[idx - 1][0])).normalized()
            ref = V((0, -1, 0)) if abs(tan.dot(V((0, -1, 0)))) < 0.92 else V((1, 0, 0))
            side = ref.cross(tan).normalized()
            fwd = tan.cross(side).normalized()
            loops.append([tmp.verts.new(c + side * (math.cos(a) * rx) + fwd * (math.sin(a) * ry))
                          for a in (2 * math.pi * k / seg for k in range(seg))])
        for i in range(len(loops) - 1):
            a, b = loops[i], loops[i + 1]
            for k in range(seg):
                tmp.faces.new((a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]))
        if cap_start:
            tmp.faces.new(loops[0][::-1])
        if cap_end:
            tmp.faces.new(loops[-1])
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add(tmp, mat_name, bone)

    def anime_head(self, center, radii, mat_name, bone=None):
        """Sculpted anime villager head with cheek/jaw taper & subtle nose bridge."""
        tmp = bmesh.new()
        bmesh.ops.create_uvsphere(tmp, u_segments=24, v_segments=18, radius=1.0)
        cx, cy, cz = center
        rx, ry, rz = radii
        for v in tmp.verts:
            x, y, z = v.co
            if z < 0:
                k = (-z) ** 1.45
                x *= 1.0 - 0.34 * k
                y *= (1.0 - 0.14 * k) if y < 0 else (1.0 - 0.34 * k)
                if y < 0:
                    y -= 0.055 * k * (1.0 - abs(x) * 0.7)
            if y < -0.52:
                y = -0.52 + (y + 0.52) * 0.58
            if y < -0.35:
                nose = math.exp(-(x ** 2 / 0.014 + (z + 0.25) ** 2 / 0.055))
                y -= 0.068 * nose
            v.co = V((cx + x * rx, cy + y * ry, cz + z * rz))
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add(tmp, mat_name, bone)

    def hair_blade(self, pts, w0, thick, mat_name, bone=None):
        """Tapered multi-segment anime hair blade strip."""
        tmp = bmesh.new()
        n = len(pts)
        rings = []
        for i in range(n):
            u = i / max(n - 1, 1)
            tan = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
            nrm = V((pts[i].x, pts[i].y, max(0.0, pts[i].z - 1.55))).normalized()
            side = tan.cross(nrm).normalized()
            nrm = side.cross(tan).normalized()
            env = math.sin(math.pi * (0.15 + 0.85 * u)) ** 0.5 * (1.0 - 0.90 * (u ** 2))
            hw = w0 * 0.5 * max(env, 0.06)
            th = thick * max(env, 0.15)
            p = V(pts[i])
            if i == n - 1:
                rings.append([tmp.verts.new(p)])
            else:
                rings.append([
                    tmp.verts.new(p - side * hw),
                    tmp.verts.new(p + nrm * th * 0.8),
                    tmp.verts.new(p + side * hw),
                    tmp.verts.new(p - nrm * th * 0.4),
                ])
        for i in range(n - 1):
            a, b = rings[i], rings[i + 1]
            if len(b) == 1:
                for k in range(4):
                    tmp.faces.new((a[k], b[0], a[(k + 1) % 4]))
            else:
                for k in range(4):
                    tmp.faces.new((a[k], b[k], b[(k + 1) % 4], a[(k + 1) % 4]))
        tmp.faces.new(rings[0][::-1])
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add(tmp, mat_name, bone)

    def build_object(self, name, materials):
        self.bm.verts.ensure_lookup_table()
        self.bm.faces.ensure_lookup_table()
        self.bm.verts.index_update()
        self.bm.faces.index_update()
        vert_forced = {}
        for fi, f in enumerate(self.bm.faces):
            f.material_index = self.face_mat.get(fi, 0)
            fb = self.face_bone.get(fi)
            if fb:
                for loop in f.loops:
                    vert_forced[loop.vert.index] = fb
        me = bpy.data.meshes.new(name + "_Mesh")
        self.bm.to_mesh(me)
        self.bm.free()
        me.shade_smooth()
        me.set_sharp_from_angle(angle=math.radians(65))
        for m in materials:
            me.materials.append(m)
        ob = bpy.data.objects.new(name + "_Mesh", me)
        bpy.context.scene.collection.objects.link(ob)
        return ob, vert_forced


def make_mat(name, rgba):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = rgba
        bsdf.inputs["Roughness"].default_value = 0.65
    return m


# ------------------------------------------------------------------ Rigged Stylized Anime Villager
def build_and_export_villager(preview_dir="/tmp/ovion_blender_previews/props"):
    bc.clear_scene()
    mat_specs = [
        ("Cloth", (0.28, 0.40, 0.56, 1.0)),
        ("Trim", (0.85, 0.80, 0.69, 1.0)),
        ("Skin", (0.98, 0.85, 0.77, 1.0)),
        ("Hair", (0.25, 0.17, 0.13, 1.0)),
        ("Leather", (0.31, 0.21, 0.14, 1.0)),
        ("EyeWhite", (0.97, 0.98, 0.99, 1.0)),
        ("EyeIris", (0.24, 0.44, 0.74, 1.0)),
    ]
    mats = [make_mat(n, c) for n, c in mat_specs]
    m = MultiMatMesh("Villager", [n for n, _ in mat_specs])

    # Tailored natural villager tunic, soft trapezius shoulder slope, belt & hip pouch
    m.loft([((0, 0, 0.68), 0.195, 0.145), ((0, 0, 0.80), 0.155, 0.118), ((0, 0, 0.90), 0.130, 0.098)], "Cloth", bone="Hips")
    m.loft([((0, 0, 0.90), 0.130, 0.098), ((0, 0, 1.06), 0.138, 0.102), ((0, 0, 1.24), 0.164, 0.110), ((0, 0, 1.38), 0.174, 0.108), ((0, 0, 1.43), 0.086, 0.068)], "Cloth", bone="Chest")
    m.loft([((0, -0.008, 1.06), 0.072, 0.106), ((0, -0.010, 1.24), 0.090, 0.114), ((0, -0.008, 1.38), 0.098, 0.112)], "Trim", bone="Chest")
    m.loft([((0, -0.004, 1.39), 0.136, 0.098), ((0, -0.006, 1.455), 0.098, 0.080)], "Trim", bone="Chest")
    m.loft([((0, 0, 0.865), 0.144, 0.108), ((0, 0, 0.935), 0.136, 0.102)], "Leather", bone="Hips")
    m.box((0, -0.108, 0.90), (0.056, 0.024, 0.048), "Trim", bone="Hips")
    m.box((0.155, -0.05, 0.84), (0.064, 0.078, 0.096), "Leather", bone="Hips")
    m.loft([((0, 0.003, 1.44), 0.056, 0.052), ((0, 0.006, 1.495), 0.048, 0.046), ((0, 0.008, 1.565), 0.045, 0.043)], "Skin", bone="Head")

    # Sculpted anime villager head, ears, natural gravity-draped hair & expressive eyes
    m.anime_head((0, -0.008, 1.655), (0.108, 0.114, 0.132), "Skin", bone="Head")
    for s in (-1, 1):
        m.sphere((s * 0.106, 0.006, 1.646), (0.015, 0.022, 0.032), "Skin", sub=1, rot=Euler((0, 0, math.radians(-16 * s))), bone="Head")
    m.sphere((0, 0.008, 1.694), (0.120, 0.124, 0.120), "Hair", sub=2, bone="Head")
    m.sphere((0, 0.132, 1.622), (0.056, 0.060, 0.068), "Hair", sub=1, bone="Head")
    # 5 continuous swept crown bangs + natural downward cheek/neck locks
    for bx, off_y, z_end, w0 in ((-0.070, -0.078, 1.662, 0.042), (-0.035, -0.096, 1.656, 0.044), (0.0, -0.102, 1.650, 0.048), (0.036, -0.096, 1.656, 0.044), (0.070, -0.078, 1.662, 0.042)):
        pts = [V((bx * 0.35, -0.015, 1.798)), V((bx * 0.72, -0.088, 1.745)), V((bx * 0.92, -0.104, 1.702)), V((bx, off_y, z_end))]
        m.hair_blade(pts, w0, 0.016, "Hair", bone="Head")
    for s in (-1, 1):
        pts_side = [V((s * 0.086, -0.024, 1.748)), V((s * 0.112, -0.056, 1.652)), V((s * 0.098, -0.066, 1.545))]
        m.hair_blade(pts_side, 0.046, 0.017, "Hair", bone="Head")
        pts_back = [V((s * 0.066, 0.055, 1.740)), V((s * 0.088, 0.092, 1.640)), V((s * 0.074, 0.088, 1.525))]
        m.hair_blade(pts_back, 0.052, 0.017, "Hair", bone="Head")
        ex = s * 0.045
        m.sphere((ex, -0.091, 1.638), (0.022, 0.008, 0.018), "EyeWhite", sub=1, bone="Head")
        m.sphere((ex, -0.095, 1.636), (0.014, 0.007, 0.016), "EyeIris", sub=1, bone="Head")
        m.sphere((ex + s * 0.005, -0.100, 1.645), (0.005, 0.004, 0.005), "EyeWhite", sub=0, bone="Head")
        m.box((ex, -0.096, 1.655), (0.046, 0.010, 0.006), "Hair", rot=Euler((0, math.radians(-6 * s), math.radians(-10 * s))), bone="Head")
        m.box((ex, -0.095, 1.674), (0.042, 0.009, 0.005), "Hair", rot=Euler((0, math.radians(-6 * s), 0)), bone="Head")
    m.box((0, -0.082, 1.568), (0.026, 0.005, 0.0035), "Leather", bone="Head")

    # Tucked sleeves, long forearm cuffs & rounded hands with thumbs
    for s, side in ((1, "L"), (-1, "R")):
        m.sphere((s * 0.178, 0, 1.37), (0.054, 0.056, 0.054), "Cloth", sub=1, bone=f"Arm{side}")
        m.loft([((s * 0.185, 0, 1.37), 0.052, 0.052), ((s * 0.235, 0.006, 1.24), 0.046, 0.046), ((s * 0.26, 0.01, 1.13), 0.042, 0.042)], "Cloth", bone=f"Arm{side}")
        m.loft([((s * 0.26, 0.01, 1.13), 0.042, 0.042), ((s * 0.26, -0.02, 0.99), 0.036, 0.036), ((s * 0.26, -0.045, 0.90), 0.040, 0.040)], "Trim", bone=f"Forearm{side}")
        m.sphere((s * 0.26, -0.050, 0.855), (0.026, 0.034, 0.046), "Skin", sub=1, bone=f"Forearm{side}")
        m.sphere((s * 0.244, -0.072, 0.865), (0.014, 0.018, 0.022), "Skin", sub=1, bone=f"Forearm{side}")

    # Trousers & grounded flat-sole boots with cuff trim
    for s, side in ((1, "L"), (-1, "R")):
        m.loft([((s * 0.095, 0, 0.88), 0.072, 0.072), ((s * 0.10, 0, 0.65), 0.062, 0.062), ((s * 0.10, 0, 0.46), 0.052, 0.052)], "Leather", bone=f"Leg{side}")
        m.loft([((s * 0.10, 0, 0.46), 0.054, 0.054), ((s * 0.10, 0, 0.24), 0.048, 0.048), ((s * 0.10, 0, 0.05), 0.044, 0.044)], "Leather", bone=f"Shin{side}")
        m.loft([((s * 0.10, 0, 0.41), 0.058, 0.058), ((s * 0.10, 0, 0.47), 0.062, 0.062)], "Trim", bone=f"Shin{side}")
        m.loft([((s * 0.10, 0.015, 0.030), 0.044, 0.028), ((s * 0.10, -0.055, 0.026), 0.046, 0.025), ((s * 0.10, -0.128, 0.020), 0.032, 0.017)], "Leather", bone=f"Shin{side}")

    bones = [
        ("Hips", (0, 0, 0.88), (0, 0, 1.02), None),
        ("Spine", (0, 0, 1.02), (0, 0, 1.22), "Hips"),
        ("Chest", (0, 0, 1.22), (0, 0, 1.44), "Spine"),
        ("Head", (0, 0, 1.44), (0, 0, 1.78), "Chest"),
        ("ArmL", (0.22, 0, 1.38), (0.26, 0.01, 1.13), "Chest"),
        ("ForearmL", (0.26, 0.01, 1.13), (0.26, -0.05, 0.87), "ArmL"),
        ("ArmR", (-0.22, 0, 1.38), (-0.26, 0.01, 1.13), "Chest"),
        ("ForearmR", (-0.26, 0.01, 1.13), (-0.26, -0.05, 0.87), "ArmR"),
        ("LegL", (0.095, 0, 0.88), (0.10, 0, 0.46), "Hips"),
        ("ShinL", (0.10, 0, 0.46), (0.10, 0, 0.04), "LegL"),
        ("LegR", (-0.095, 0, 0.88), (-0.10, 0, 0.46), "Hips"),
        ("ShinR", (-0.10, 0, 0.46), (-0.10, 0, 0.04), "LegR"),
    ]
    ob, forced = m.build_object("Villager", mats)
    arm = bc.create_armature("Villager", bones)
    bc.skin_mesh_to_armature(ob, arm, bones, forced, 0.05)

    def anim_idle(t):
        s = math.sin(t * math.tau)
        return {
            "Spine": (s * 1.5, 0, 0),
            "Head": (-2.0 + s * 2.0, 0, math.cos(t * math.tau) * 5.0),
            "ArmL": (s * 2.0, 4.0, 0),
            "ArmR": (-s * 2.0, -4.0, 0),
            "ForearmL": (-14.0, 0, 0),
            "ForearmR": (-14.0, 0, 0),
        }, (0, 0, s * 0.008), None

    def anim_walk(t):
        ang = t * math.tau
        s = math.sin(ang)
        c = math.cos(ang)
        return {
            "Hips": (2.0, 0, s * 4.0),
            "Spine": (4.0, 0, -s * 4.0),
            "ArmL": (s * 22.0, 3.0, 0),
            "ForearmL": (-18.0, 0, 0),
            "ArmR": (-s * 22.0, -3.0, 0),
            "ForearmR": (-18.0, 0, 0),
            "LegL": (-s * 26.0, 0, 0),
            "ShinL": (max(0.0, -c) * 34.0, 0, 0),
            "LegR": (s * 26.0, 0, 0),
            "ShinR": (max(0.0, c) * 34.0, 0, 0),
        }, (0, 0, abs(c) * 0.025), None

    def anim_talk(t):
        s = math.sin(t * math.tau)
        c = math.cos(t * math.tau)
        return {
            "Spine": (4.0, 0, s * 5.0),
            "Head": (c * 8.0, 0, s * 10.0),
            "ArmR": (-42.0 - s * 16.0, -6.0, 12.0),
            "ForearmR": (-52.0 + c * 14.0, 0, 0),
            "ArmL": (-24.0 + c * 10.0, 6.0, -8.0),
            "ForearmL": (-40.0, 0, 0),
        }, (0, 0, 0), None

    scn = bpy.context.scene
    scn.render.fps = 30
    for cname, frames, fn in (("Idle", 42, anim_idle), ("Walk", 28, anim_walk), ("Talk", 36, anim_talk)):
        bc.add_action(arm, cname, frames, fn, root_bone="Hips", step=3)
    arm.animation_data.action = bpy.data.actions["Villager_Idle"]
    scn.frame_set(1)

    previews = []
    if preview_dir:
        os.makedirs(preview_dir, exist_ok=True)
        try:
            scn.render.engine = "BLENDER_EEVEE_NEXT"
        except Exception:
            scn.render.engine = "BLENDER_EEVEE"
        scn.render.resolution_x, scn.render.resolution_y = 480, 560
        scn.world = scn.world or bpy.data.worlds.new("W")
        scn.world.use_nodes = True
        scn.world.node_tree.nodes["Background"].inputs[0].default_value = (0.16, 0.20, 0.26, 1.0)
        scn.world.node_tree.nodes["Background"].inputs[1].default_value = 0.85
        sun_d = bpy.data.lights.new("_NSun", "SUN"); sun_d.energy = 3.2
        sun = bpy.data.objects.new("_NSun", sun_d)
        sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
        scn.collection.objects.link(sun)
        cam_d = bpy.data.cameras.new("_NCam"); cam_d.lens = 45
        cam = bpy.data.objects.new("_NCam", cam_d)
        cam.location = V((1.5, -2.5, 1.25))
        cam.rotation_euler = (V((0, 0, 0.92)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scn.collection.objects.link(cam); scn.camera = cam
        for cname, frame in (("Idle", 1), ("Talk", 10)):
            arm.animation_data.action = bpy.data.actions[f"Villager_{cname}"]
            scn.frame_set(frame)
            bpy.context.view_layer.update()
            out_png = os.path.join(preview_dir, f"Villager_{cname}.png")
            scn.render.filepath = out_png
            bpy.ops.render.render(write_still=True)
            previews.append(out_png)
        bpy.data.objects.remove(cam, do_unlink=True); bpy.data.objects.remove(sun, do_unlink=True)
        bpy.data.cameras.remove(cam_d); bpy.data.lights.remove(sun_d)

    os.makedirs(NPC_OUT, exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = arm
    arm.rotation_euler = (0.0, 0.0, math.pi)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False, properties=False)

    fbx_path = os.path.join(NPC_OUT, "Villager.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path, use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", use_mesh_modifiers=False,
        mesh_smooth_type="FACE", add_leaf_bones=False,
        primary_bone_axis="Y", secondary_bone_axis="X", armature_nodetype="NULL",
        bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=0.25, path_mode="STRIP",
    )
    return {"name": "Villager", "fbx": fbx_path, "bytes": os.path.getsize(fbx_path), "previews": previews}


# ------------------------------------------------------------------ Handheld Anime Weapons & Tools
def build_weapon_parts(kind, vc_mat):
    p = bc.MeshPart(kind)
    wood = (0.48, 0.30, 0.16)
    dark_wood = (0.32, 0.20, 0.12)
    steel = (0.76, 0.80, 0.88)
    edge = (0.94, 0.96, 1.0)
    gold = (0.92, 0.76, 0.26)
    arcane = (0.42, 0.82, 1.0)
    crystal = (0.68, 0.44, 1.0)

    if kind in ("Weapon_Sword", "Weapon_MagicSword"):
        magic = kind == "Weapon_MagicSword"
        p.cone((0, 0, -0.14), (0, 0, 0.08), 0.025, 0.028, 8, dark_wood)
        p.sphere((0, 0, -0.16), (0.04, 0.04, 0.035), arcane if magic else gold, sub=1)
        p.box((0, 0, 0.09), (0.24, 0.055, 0.045), crystal if magic else gold)
        p.sphere((0, -0.025, 0.09), (0.032, 0.025, 0.032), arcane if magic else (0.9, 0.25, 0.3), sub=1)
        p.box((0, 0, 0.50), (0.075, 0.018, 0.78), arcane if magic else steel)
        p.box((0, 0, 0.50), (0.022, 0.024, 0.70), (0.85, 0.98, 1.0) if magic else edge)
        p.cone((0, 0, 0.89), (0, 0, 1.04), 0.042, 0.004, 4, edge)
    elif kind == "Weapon_Axe":
        p.cone((0, 0, -0.14), (0, 0, 0.66), 0.024, 0.028, 8, wood)
        p.box((0.02, 0, 0.54), (0.10, 0.065, 0.14), steel)
        p.fan_panel([(0.06, 0, 0.63), (0.24, 0, 0.67), (0.22, 0, 0.41), (0.06, 0, 0.47)], 0.035, edge)
    elif kind == "Weapon_Pickaxe":
        p.cone((0, 0, -0.14), (0, 0, 0.66), 0.024, 0.028, 8, wood)
        p.box((0, 0, 0.59), (0.12, 0.06, 0.08), steel)
        p.cone((0.05, 0, 0.59), (0.30, 0, 0.53), 0.04, 0.006, 6, edge)
        p.cone((-0.05, 0, 0.59), (-0.30, 0, 0.53), 0.04, 0.006, 6, edge)
    elif kind == "Weapon_Bow":
        pts = [
            V((0, -0.02, -0.58)), V((0, 0.06, -0.40)), V((0, 0.02, -0.18)),
            V((0, 0.0, 0.0)), V((0, 0.02, 0.18)), V((0, 0.06, 0.40)), V((0, -0.02, 0.58)),
        ]
        for a, b in zip(pts, pts[1:]):
            p.cone(a, b, 0.024, 0.022, 6, wood if abs(a.z) > 0.15 else dark_wood)
        p.cone((0, -0.02, -0.58), (0, -0.02, 0.58), 0.006, 0.006, 4, edge)
    elif kind == "Weapon_Shield":
        p.fan_panel([(-0.26, 0.04, 0.34), (0.26, 0.04, 0.34), (0.28, 0.04, -0.05), (0, 0.04, -0.38), (-0.28, 0.04, -0.05)], 0.045, (0.22, 0.32, 0.58))
        p.sphere((0, 0.01, 0.04), (0.09, 0.05, 0.09), gold, sub=1)
        p.sphere((0, 0.0, 0.04), (0.045, 0.03, 0.045), arcane, sub=1)
        p.box((0, 0.09, 0.0), (0.03, 0.06, 0.18), dark_wood)
    elif kind == "Weapon_Staff":
        p.cone((0, 0, -0.25), (0, 0, 1.05), 0.024, 0.030, 8, dark_wood)
        p.sphere((0, 0, 1.18), (0.09, 0.09, 0.12), arcane, sub=2)
        for s in (-1, 1):
            p.cone((s * 0.03, 0, 1.04), (s * 0.12, 0, 1.24), 0.022, 0.008, 6, gold)
    elif kind == "Weapon_Arrow":
        # Aligned along -Y in Blender so Unity export (axis_forward=-Z) aims cleanly along +Z forward
        feather = (0.86, 0.22, 0.20)
        p.cone((0, 0.40, 0), (0, -0.34, 0), 0.011, 0.012, 8, wood)
        p.sphere((0, 0.41, 0), (0.014, 0.016, 0.014), gold, sub=0)
        for i in range(3):
            ang = i * (math.tau / 3.0)
            cx, cz = math.cos(ang), math.sin(ang)
            p.fan_panel([
                (cx * 0.010, 0.39, cz * 0.010),
                (cx * 0.042, 0.35, cz * 0.042),
                (cx * 0.036, 0.22, cz * 0.036),
                (cx * 0.010, 0.22, cz * 0.010),
            ], 0.006, feather)
        p.cone((0, -0.34, 0), (0, -0.49, 0), 0.026, 0.002, 4, edge)
        p.cone((0, -0.33, 0), (0, -0.36, 0), 0.016, 0.022, 6, steel)
    ob, _ = p.build_mesh_object(kind, vc_mat, bake_ao=True)
    return ob


def build_and_export_weapons(preview_dir="/tmp/ovion_blender_previews/props"):
    kinds = ["Weapon_Sword", "Weapon_MagicSword", "Weapon_Axe", "Weapon_Pickaxe", "Weapon_Bow", "Weapon_Shield", "Weapon_Staff", "Weapon_Arrow"]
    os.makedirs(WPN_OUT, exist_ok=True)
    exported = []
    for kind in kinds:
        bc.clear_scene()
        mat = bc.get_vc_preview_material()
        ob = build_weapon_parts(kind, mat)
        ob.name = kind
        fbx_path = os.path.join(WPN_OUT, f"{kind}.fbx")
        bpy.ops.object.select_all(action="DESELECT")
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.export_scene.fbx(
            filepath=fbx_path, use_selection=True, object_types={"MESH"},
            apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
            bake_space_transform=True, axis_forward="-Z", axis_up="Y",
            mesh_smooth_type="OFF", use_mesh_modifiers=True, colors_type="SRGB",
            add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
        )
        exported.append({"name": kind, "fbx": fbx_path, "bytes": os.path.getsize(fbx_path), "polys": len(ob.data.polygons)})

    # Showcase blend + single combined lineup preview render of all 7 weapons
    bc.clear_scene()
    mat = bc.get_vc_preview_material()
    for i, kind in enumerate(kinds):
        ob = build_weapon_parts(kind, mat)
        ob.name = kind
        if kind == "Weapon_Arrow":
            ob.rotation_euler = (math.radians(-90), 0.0, 0.0)
        ob.location = ((i - 3.5) * 0.58, 0.0, 0.35)
    previews = []
    if preview_dir:
        os.makedirs(preview_dir, exist_ok=True)
        scn = bpy.context.scene
        try:
            scn.render.engine = "BLENDER_EEVEE_NEXT"
        except Exception:
            scn.render.engine = "BLENDER_EEVEE"
        scn.render.resolution_x, scn.render.resolution_y = 960, 420
        scn.world = scn.world or bpy.data.worlds.new("W")
        scn.world.use_nodes = True
        scn.world.node_tree.nodes["Background"].inputs[0].default_value = (0.16, 0.20, 0.26, 1.0)
        scn.world.node_tree.nodes["Background"].inputs[1].default_value = 0.85
        sun_d = bpy.data.lights.new("_WSun", "SUN"); sun_d.energy = 3.5
        sun = bpy.data.objects.new("_WSun", sun_d)
        sun.rotation_euler = (math.radians(52), 0, math.radians(-20))
        scn.collection.objects.link(sun)
        cam_d = bpy.data.cameras.new("_WCam"); cam_d.lens = 45
        cam = bpy.data.objects.new("_WCam", cam_d)
        cam.location = V((0.0, -7.2, 0.80))
        cam.rotation_euler = (V((0.0, 0.0, 0.68)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scn.collection.objects.link(cam); scn.camera = cam
        out_png = os.path.join(preview_dir, "Weapons_Lineup.png")
        scn.render.filepath = out_png
        bpy.ops.render.render(write_still=True)
        previews.append(out_png)
        bpy.data.objects.remove(cam, do_unlink=True); bpy.data.objects.remove(sun, do_unlink=True)
        bpy.data.cameras.remove(cam_d); bpy.data.lights.remove(sun_d)

    saved_blend = BLEND_OUT
    try:
        bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    except RuntimeError:
        saved_blend = os.path.join(HERE, "NpcAndWeapons_Showcase.blend")
        bpy.ops.wm.save_as_mainfile(filepath=saved_blend)
    return {"blend": saved_blend, "weapons": exported, "previews": previews}


def run_all(render_preview=True):
    pdir = "/tmp/ovion_blender_previews/props" if render_preview else None
    npc_res = build_and_export_villager(pdir)
    wpn_res = build_and_export_weapons(pdir)
    return {"npc": npc_res, "weapons": wpn_res}


if __name__ == "__main__":
    if "--factory" in sys.argv:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    print(run_all(render_preview="--preview" in sys.argv))
