"""
Procedural build + rigging + animation of OVION's stylized anime-fantasy creatures and World Boss:
  - Slime, Wolf, Goblin, Skeleton, Deer, Rabbit, AncientDragon

Outputs:
  ArtSource/Creatures/Creatures.blend
  Assets/OVION/Resources/OVION/Creatures/<Name>.fbx   (single skinned mesh per creature with sRGB 'Col'
      vertex colours + AO shading + Armature + 6 Actions: Idle, Walk, Run, Attack, Hurt, Die)

Conventions (matching ArtSource/Bahrom/build_bahrom.py):
  Blender space: 1 unit = 1 m, Z-up, faces -Y, left = +X.
  Unity export: rotated +180 deg Z + transform_apply before FBX export (axis_forward='-Z', axis_up='Y')
  so every creature faces +Z in Unity.
"""
import math
import os
import sys
import bpy
import bmesh
from mathutils import Euler, Matrix, Quaternion, Vector as V
from mathutils.bvhtree import BVHTree

sys.path.append(os.path.expanduser("~/.cache/ovion-blender-pylib"))

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT_DIR = os.path.join(PROJECT, "Assets", "OVION", "Resources", "OVION", "Creatures")
MOUNTS_OUT_DIR = os.path.join(PROJECT, "Assets", "OVION", "Resources", "OVION", "Mounts")
BLEND_OUT = os.path.join(HERE, "Creatures.blend")
FPS = 30


def clamp01(x):
    return min(max(x, 0.0), 1.0)


def clear_scene():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for col in (bpy.data.meshes, bpy.data.materials, bpy.data.armatures, bpy.data.actions, bpy.data.cameras, bpy.data.lights, bpy.data.libraries):
        for db in list(col):
            if db.users == 0:
                col.remove(db)
    try:
        bpy.data.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)
    except TypeError:
        bpy.data.orphans_purge()


# ------------------------------------------------------------------ Mesh Builder
class MeshPart:
    """Bmesh builder that stores per-face colors and assigns vertex color layer 'Col' cleanly."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.face_colors = {}  # face index -> (r, g, b, a)
        self.face_bones = {}   # face index -> forced single-bone name or None (for auto segment skinning)

    def _add_tmp(self, tmp, color, bone=None):
        start = len(self.bm.faces)
        me = bpy.data.meshes.new("_tmp")
        tmp.to_mesh(me)
        tmp.free()
        self.bm.from_mesh(me)
        bpy.data.meshes.remove(me)
        self.bm.faces.ensure_lookup_table()
        col4 = (color[0], color[1], color[2], 1.0)
        for i in range(start, len(self.bm.faces)):
            self.face_colors[i] = col4
            if bone is not None:
                self.face_bones[i] = bone

    def sphere(self, center, radii, color, sub=2, rot=None, bone=None):
        tmp = bmesh.new()
        bmesh.ops.create_icosphere(tmp, subdivisions=sub, radius=1.0)
        rm = rot.to_matrix() if rot is not None else Matrix.Identity(3)
        c = V(center)
        for v in tmp.verts:
            p = V((v.co.x * radii[0], v.co.y * radii[1], v.co.z * radii[2]))
            v.co = (rm @ p) + c
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add_tmp(tmp, color, bone)

    def cone(self, base, tip, r_base, r_tip, seg, color, bone=None):
        tmp = bmesh.new()
        a = V(base)
        b = V(tip)
        d = b - a
        h = d.length
        if h < 1e-4:
            tmp.free()
            return
        bmesh.ops.create_cone(
            tmp,
            cap_ends=True,
            cap_tris=True,
            segments=seg,
            radius1=max(r_base, 0.0005),
            radius2=max(r_tip, 0.0005),
            depth=h,
        )
        # create_cone is centered at origin along Z; shift and align +Z to d
        q = V((0, 0, 1)).rotation_difference(d.normalized())
        rm = q.to_matrix()
        mid = (a + b) * 0.5
        for v in tmp.verts:
            v.co = (rm @ v.co) + mid
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add_tmp(tmp, color, bone)

    def box(self, center, size, color, rot=None, bone=None):
        tmp = bmesh.new()
        bmesh.ops.create_cube(tmp, size=1.0)
        rm = rot.to_matrix() if rot is not None else Matrix.Identity(3)
        c = V(center)
        for v in tmp.verts:
            p = V((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
            v.co = (rm @ p) + c
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add_tmp(tmp, color, bone)

    def fan_panel(self, pts, thick, color, bone=None):
        """Extruded double-sided wing/cape polygon panel given clockwise/ccw 3D corner points."""
        tmp = bmesh.new()
        n = len(pts)
        if n < 3:
            tmp.free()
            return
        center = sum((V(pt) for pt in pts), V((0, 0, 0))) / float(n)
        nrm = (V(pts[1]) - V(pts[0])).cross(V(pts[2]) - V(pts[0]))
        if nrm.length_squared < 1e-8:
            nrm = V((0, 0, 1))
        else:
            nrm.normalize()
        off = nrm * (thick * 0.5)
        top_v = [tmp.verts.new(V(pt) + off) for pt in pts]
        bot_v = [tmp.verts.new(V(pt) - off) for pt in pts]
        tmp.faces.new(top_v)
        tmp.faces.new(list(reversed(bot_v)))
        for i in range(n):
            j = (i + 1) % n
            tmp.faces.new([top_v[i], top_v[j], bot_v[j], bot_v[i]])
        bmesh.ops.triangulate(tmp, faces=[f for f in tmp.faces if len(f.verts) > 4])
        bmesh.ops.recalc_face_normals(tmp, faces=tmp.faces[:])
        self._add_tmp(tmp, color, bone)

    def eyes(self, center, spacing, radius, iris_col, angry=False, bone="Head"):
        c = V(center)
        for s in (-1, 1):
            e = c + V((s * spacing, 0.0, 0.0))
            self.sphere(e, (radius, radius * 0.55, radius * 1.25), (0.97, 0.98, 1.0), sub=1, bone=bone)
            self.sphere(e + V((0.0, -radius * 0.42, -radius * 0.1)), (radius * 0.62, radius * 0.25, radius * 0.85), iris_col, sub=1, bone=bone)
            self.sphere(e + V((radius * 0.24 * s, -radius * 0.56, radius * 0.32)), (radius * 0.24, radius * 0.16, radius * 0.24), (1.0, 1.0, 1.0), sub=0, bone=bone)
            if angry:
                brow_rot = Euler((0.0, math.radians(-20.0 * s), 0.0))
                self.box(e + V((0.0, -radius * 0.35, radius * 1.25)), (radius * 1.65, radius * 0.32, radius * 0.28), (0.14, 0.10, 0.10), rot=brow_rot, bone=bone)

    def build_mesh_object(self, name, material, bake_ao=True):
        self.bm.verts.ensure_lookup_table()
        self.bm.faces.ensure_lookup_table()
        self.bm.verts.index_update()
        self.bm.faces.index_update()
        self.bm.normal_update()

        # Optional subtle vertex AO for depth
        vert_ao = [1.0] * len(self.bm.verts)
        if bake_ao and len(self.bm.faces) > 0:
            bvh = BVHTree.FromBMesh(self.bm)
            dirs = [V((0, 0, 1)), V((0.6, -0.6, 0.5)).normalized(), V((-0.6, -0.6, 0.5)).normalized(), V((0, 0.7, 0.7)).normalized()]
            for vi, v in enumerate(self.bm.verts):
                n = v.normal if v.normal.length_squared > 1e-6 else V((0, 0, 1))
                origin = v.co + n * 0.015
                hits = 0
                for d in dirs:
                    if d.dot(n) > 0.05:
                        loc, _, _, dist = bvh.ray_cast(origin, d, 0.45)
                        if loc is not None and dist > 0.02:
                            hits += 1
                vert_ao[vi] = 1.0 - hits * 0.085

        # Write face-corner color attribute "Col"
        col_layer = self.bm.loops.layers.color.new("Col")
        vert_forced = {}
        for fi, f in enumerate(self.bm.faces):
            fc = self.face_colors.get(fi, (0.8, 0.8, 0.8, 1.0))
            fb = self.face_bones.get(fi)
            for loop in f.loops:
                ao = vert_ao[loop.vert.index]
                loop[col_layer] = (clamp01(fc[0] * ao), clamp01(fc[1] * ao), clamp01(fc[2] * ao), 1.0)
                if fb is not None:
                    vert_forced[loop.vert.index] = fb

        me = bpy.data.meshes.new(name + "_Mesh")
        self.bm.to_mesh(me)
        self.bm.free()
        me.shade_smooth()
        me.set_sharp_from_angle(angle=math.radians(48))
        me.materials.append(material)

        ob = bpy.data.objects.new(name + "_Mesh", me)
        bpy.context.scene.collection.objects.link(ob)
        return ob, vert_forced


# ------------------------------------------------------------------ Shared Material & Rig Helpers
def get_vc_preview_material():
    m = bpy.data.materials.get("CreatureVertexColor")
    if m is not None:
        return m
    m = bpy.data.materials.new("CreatureVertexColor")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    attr = nt.nodes.new("ShaderNodeVertexColor")
    attr.layer_name = "Col"
    nt.links.new(attr.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.72
    return m


def create_armature(name, bones_spec):
    """bones_spec: list of (bone_name, head, tail, parent_name)."""
    arm_data = bpy.data.armatures.new(name + "_Armature")
    arm_data.display_type = "STICK"
    arm = bpy.data.objects.new(name, arm_data)
    bpy.context.scene.collection.objects.link(arm)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for bname, head, tail, par in bones_spec:
        eb = arm_data.edit_bones.new(bname)
        eb.head = V(head)
        eb.tail = V(tail)
        if par:
            eb.parent = arm_data.edit_bones[par]
        eb.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    return arm


def seg_dist(p, a, b):
    ab = b - a
    len_sq = ab.length_squared
    if len_sq < 1e-8:
        return (p - a).length
    t = clamp01((p - a).dot(ab) / len_sq)
    return (p - (a + ab * t)).length


def skin_mesh_to_armature(mesh_ob, arm, bones_spec, vert_forced, default_falloff=0.06):
    mesh_ob.parent = arm
    mod = mesh_ob.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    segs = [(n, V(h), V(t)) for n, h, t, _ in bones_spec]
    groups = {n: mesh_ob.vertex_groups.new(name=n) for n, _, _, _ in bones_spec}

    for v in mesh_ob.data.vertices:
        forced = vert_forced.get(v.index)
        if forced and forced in groups:
            groups[forced].add([v.index], 1.0, "REPLACE")
            continue

        # Smooth blend across top 2 closest bones so joints bend organically without tearing
        dists = sorted(((seg_dist(v.co, a, b), n) for n, a, b in segs), key=lambda x: x[0])
        d0, n0 = dists[0]
        if len(dists) > 1 and dists[1][0] - d0 < default_falloff:
            d1, n1 = dists[1]
            w0 = clamp01(0.5 + 0.5 * (d1 - d0) / max(default_falloff, 1e-4))
            groups[n0].add([v.index], w0, "REPLACE")
            groups[n1].add([v.index], 1.0 - w0, "REPLACE")
        else:
            groups[n0].add([v.index], 1.0, "REPLACE")


def arm_rot(pb, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    r_arm = (
        Matrix.Rotation(math.radians(rz_deg), 3, "Z")
        @ Matrix.Rotation(math.radians(rx_deg), 3, "X")
        @ Matrix.Rotation(math.radians(ry_deg), 3, "Y")
    )
    m = pb.bone.matrix_local.to_3x3()
    return (m.inverted() @ r_arm @ m).to_quaternion()


def arm_loc(pb, dx=0.0, dy=0.0, dz=0.0):
    m = pb.bone.matrix_local.to_3x3()
    return m.inverted() @ V((dx, dy, dz))


def add_action(arm, clip_name, frames_total, eval_fn, root_bone="Root", step=2):
    full_name = f"{arm.name}_{clip_name}"
    old = bpy.data.actions.get(full_name)
    if old:
        bpy.data.actions.remove(old)
    act = bpy.data.actions.new(full_name)
    arm.animation_data_create()
    arm.animation_data.action = act

    frames = list(range(1, frames_total + 1, step))
    if frames[-1] != frames_total:
        frames.append(frames_total)

    for f in frames:
        t = 0.0 if frames_total <= 1 else (f - 1) / float(frames_total - 1)
        rot_map, loc_vec, scale_map = eval_fn(t)
        for pb in arm.pose.bones:
            pb.rotation_mode = "QUATERNION"
            pb.rotation_quaternion = Quaternion((1, 0, 0, 0))
            pb.location = V((0, 0, 0))
            pb.scale = V((1, 1, 1))
        for bname, angs in rot_map.items():
            pb = arm.pose.bones.get(bname)
            if pb:
                pb.rotation_quaternion = arm_rot(pb, *angs)
                pb.keyframe_insert("rotation_quaternion", frame=f)
        if root_bone in arm.pose.bones:
            rb = arm.pose.bones[root_bone]
            rb.location = arm_loc(rb, *loc_vec)
            rb.keyframe_insert("location", frame=f)
            if root_bone not in rot_map:
                rb.keyframe_insert("rotation_quaternion", frame=f)
        if scale_map:
            for bname, sc in scale_map.items():
                pb = arm.pose.bones.get(bname)
                if pb:
                    pb.scale = V(sc)
                    pb.keyframe_insert("scale", frame=f)
    return act


def set_only_creature_actions_for_export(arm, keep_actions):
    """Temporarily unlink unrelated actions so FBX bakes ONLY this creature's clips."""
    # Move unrelated actions out temporarily via dummy stash? Even simpler: build one creature at a time!
    pass


# ================================================================== Creature Definitions
def build_slime(mat):
    p = MeshPart("Slime")
    green = (0.34, 0.88, 0.50)
    dark = (0.14, 0.55, 0.34)
    core = (0.08, 0.38, 0.28)
    cheek = (0.95, 0.52, 0.65)
    p.sphere((0, 0, 0.36), (0.46, 0.46, 0.40), green, sub=3, bone="Body")
    p.sphere((0, -0.02, 0.14), (0.44, 0.44, 0.16), dark, sub=2, bone="Body")
    p.sphere((0, 0.04, 0.48), (0.28, 0.28, 0.24), core, sub=2, bone="Core")
    p.sphere((-0.18, -0.22, 0.58), (0.10, 0.08, 0.07), (0.88, 1.0, 0.92), sub=1, bone="Body")
    p.eyes((0, -0.40, 0.38), 0.15, 0.075, (0.10, 0.25, 0.20), angry=False, bone="Body")
    for s in (-1, 1):
        p.sphere((s * 0.25, -0.35, 0.28), (0.06, 0.04, 0.04), cheek, sub=1, bone="Body")

    bones = [
        ("Root", (0, 0, 0), (0, 0, 0.15), None),
        ("Body", (0, 0, 0.08), (0, 0, 0.65), "Root"),
        ("Core", (0, 0.04, 0.38), (0, 0.04, 0.62), "Body"),
    ]
    ob, forced = p.build_mesh_object("Slime", mat)
    arm = create_armature("Slime", bones)
    skin_mesh_to_armature(ob, arm, bones, forced, 0.12)

    def anim_idle(t):
        s = math.sin(t * math.tau)
        sq = 1.0 + s * 0.08
        inv = 1.0 / math.sqrt(sq)
        return {"Body": (0, 0, s * 3.0)}, (0, 0, 0), {"Body": (inv, sq, inv)}

    def anim_move(t, hop):
        s = max(0.0, math.sin(t * math.tau))
        sq = 1.0 + math.sin(t * math.tau) * 0.18
        inv = 1.0 / math.sqrt(sq)
        return {"Body": (math.cos(t * math.tau) * 10.0, 0, 0)}, (0, 0, s * hop), {"Body": (inv, sq, inv)}

    def anim_attack(t):
        if t < 0.35:
            k = t / 0.35
            return {"Body": (-18 * k, 0, 0)}, (0, 0.12 * k, -0.04 * k), {"Body": (1.15, 0.78, 1.15)}
        k = math.sin(min(1.0, (t - 0.35) / 0.4) * math.pi)
        return {"Body": (24 * k, 0, 0)}, (0, -0.35 * k, 0.18 * k), {"Body": (0.85, 1.25, 0.85)}

    def anim_hurt(t):
        k = math.sin(t * math.pi)
        return {"Body": (-22 * k, 0, 0)}, (0, 0.14 * k, 0), {"Body": (1.22, 0.75, 1.22)}

    def anim_die(t):
        k = min(1.0, t * 1.2)
        return {"Body": (0, 0, 0)}, (0, 0, -0.05 * k), {"Body": (1.0 + 0.5 * k, 1.0 - 0.82 * k, 1.0 + 0.5 * k)}

    clips = [
        ("Idle", 32, anim_idle),
        ("Walk", 22, lambda t: anim_move(t, 0.22)),
        ("Run", 16, lambda t: anim_move(t, 0.36)),
        ("Attack", 18, anim_attack),
        ("Hurt", 12, anim_hurt),
        ("Die", 20, anim_die),
    ]
    return arm, [ob], clips


def build_quadruped(name, palette, mat, antlers=False, bone_scale=1.0):
    fur, fur2, belly, eye_col, horn_col = palette
    p = MeshPart(name)
    S = bone_scale
    z0 = 0.62 * S

    # Torso & chest ruff
    p.sphere((0, 0.05 * S, z0), (0.24 * S, 0.52 * S, 0.24 * S), fur, sub=2, bone="Spine")
    p.sphere((0, -0.25 * S, z0 + 0.04 * S), (0.27 * S, 0.30 * S, 0.27 * S), fur2 if antlers else fur, sub=2, bone="Chest")
    p.sphere((0, 0.0 * S, z0 - 0.14 * S), (0.19 * S, 0.42 * S, 0.12 * S), belly, sub=2, bone="Spine")
    if not antlers:
        # Wolf mane ruff
        p.cone((0, -0.34 * S, z0 - 0.02 * S), (0, -0.52 * S, z0 + 0.14 * S), 0.26 * S, 0.22 * S, 10, fur2, bone="Chest")

    # Neck + Head + Snout + Ears (+ Antlers for Deer / Fangs & Brow for Wolf)
    hz = z0 + (0.48 * S if antlers else 0.28 * S)
    hy = -0.62 * S if antlers else -0.58 * S
    if antlers:
        p.cone((0, -0.38 * S, z0 + 0.08 * S), (0, hy + 0.06 * S, hz - 0.06 * S), 0.14 * S, 0.10 * S, 10, fur, bone="Neck")
    else:
        p.cone((0, -0.34 * S, z0 + 0.05 * S), (0, hy + 0.08 * S, hz - 0.04 * S), 0.17 * S, 0.13 * S, 10, fur, bone="Neck")
    p.sphere((0, hy, hz), (0.20 * S, 0.22 * S, 0.19 * S), fur, sub=2, bone="Head")
    p.sphere((0, hy - 0.20 * S, hz - 0.05 * S), (0.10 * S, 0.15 * S, 0.08 * S), belly if antlers else fur2, sub=1, bone="Head")
    p.sphere((0, hy - 0.33 * S, hz - 0.03 * S), (0.045 * S, 0.04 * S, 0.038 * S), (0.10, 0.08, 0.09), sub=1, bone="Head")
    p.box((0, hy - 0.17 * S, hz - 0.095 * S), (0.095 * S, 0.16 * S, 0.042 * S), fur2, bone="Jaw")
    p.eyes((0, hy - 0.16 * S, hz + 0.04 * S), 0.11 * S, 0.048 * S, eye_col, angry=(not antlers), bone="Head")

    for s in (-1, 1):
        p.cone((s * 0.14 * S, hy + 0.05 * S, hz + 0.12 * S), (s * 0.22 * S, hy + 0.10 * S, hz + (0.28 if not antlers else 0.24) * S), 0.07 * S, 0.01 * S, 6, fur, bone="Head")
        if not antlers:
            # Cheek tufts & sharp upper fangs
            p.cone((s * 0.16 * S, hy - 0.02 * S, hz - 0.02 * S), (s * 0.26 * S, hy + 0.04 * S, hz - 0.08 * S), 0.06 * S, 0.012 * S, 5, fur2, bone="Head")
            p.cone((s * 0.042 * S, hy - 0.26 * S, hz - 0.07 * S), (s * 0.045 * S, hy - 0.27 * S, hz - 0.125 * S), 0.015 * S, 0.002 * S, 5, (0.97, 0.96, 0.92), bone="Head")
        if antlers:
            base = V((s * 0.09 * S, hy + 0.02 * S, hz + 0.16 * S))
            mid = V((s * 0.18 * S, hy + 0.08 * S, hz + 0.44 * S))
            tip = V((s * 0.28 * S, hy + 0.05 * S, hz + 0.68 * S))
            ivory = (0.96, 0.92, 0.82)
            p.cone(base, mid, 0.032 * S, 0.022 * S, 6, horn_col, bone="Head")
            p.cone(mid, tip, 0.022 * S, 0.008 * S, 6, ivory, bone="Head")
            p.cone(mid, mid + V((s * 0.15 * S, -0.14 * S, 0.18 * S)), 0.019 * S, 0.006 * S, 5, ivory, bone="Head")
            p.cone(base + V((s * 0.03 * S, 0.02 * S, 0.08 * S)), base + V((s * 0.09 * S, -0.15 * S, 0.18 * S)), 0.019 * S, 0.006 * S, 5, ivory, bone="Head")

    # Tail
    if antlers:
        p.cone((0, 0.54 * S, z0 + 0.04 * S), (0, 0.68 * S, z0 + 0.18 * S), 0.07 * S, 0.02 * S, 6, belly, bone="Tail_1")
    else:
        p.cone((0, 0.52 * S, z0 + 0.02 * S), (0, 0.85 * S, z0 - 0.08 * S), 0.10 * S, 0.06 * S, 8, fur, bone="Tail_1")
        p.cone((0, 0.85 * S, z0 - 0.08 * S), (0, 1.08 * S, z0 - 0.04 * S), 0.06 * S, 0.015 * S, 8, fur2, bone="Tail_2")

    # 4 Articulated Legs with sculpted thighs, digitigrade hind hocks, knees & toes/hooves
    leg_defs = [
        ("FL", -1, -0.34 * S),
        ("FR", 1, -0.34 * S),
        ("BL", -1, 0.36 * S),
        ("BR", 1, 0.36 * S),
    ]
    r_leg = 0.058 * S if antlers else 0.080 * S
    r_paw = 0.040 * S if antlers else 0.062 * S
    knee_z = z0 * 0.50
    for lname, side, ly in leg_defs:
        lx = side * 0.16 * S
        is_back = ly > 0
        knee_y = ly + (0.085 if is_back else -0.025) * S
        p.sphere((lx, ly, z0 - 0.04 * S), (r_leg * (1.30 if is_back else 1.15), r_leg * (1.65 if is_back else 1.30), r_leg * 1.45), fur, sub=1, bone=f"Leg{lname}_U")
        p.cone((lx, ly, z0 - 0.05 * S), (lx, knee_y, knee_z), r_leg * (1.15 if is_back else 1.0), r_leg * 0.78, 8, fur, bone=f"Leg{lname}_U")
        p.sphere((lx, knee_y, knee_z), (r_leg * 0.74, r_leg * 0.76, r_leg * 0.74), fur2 if not antlers else fur, sub=1, bone=f"Leg{lname}_L")
        p.cone((lx, knee_y, knee_z), (lx, ly, 0.05 * S), r_leg * 0.74, r_paw, 8, fur2 if not antlers else fur, bone=f"Leg{lname}_L")
        for toe_s in (-0.42, 0.42):
            p.sphere((lx + toe_s * r_paw, ly - 0.042 * S, 0.036 * S), (r_paw * 0.55, r_paw * 0.95, 0.036 * S), horn_col if antlers else fur2, sub=1, bone=f"Leg{lname}_L")

    bones = [
        ("Root", (0, 0, z0), (0, -0.1 * S, z0), None),
        ("Spine", (0, 0.05 * S, z0), (0, 0.48 * S, z0), "Root"),
        ("Chest", (0, 0.0, z0), (0, -0.40 * S, z0 + 0.04 * S), "Root"),
        ("Neck", (0, -0.40 * S, z0 + 0.06 * S), (0, hy + 0.05 * S, hz - 0.05 * S), "Chest"),
        ("Head", (0, hy + 0.04 * S, hz - 0.04 * S), (0, hy - 0.25 * S, hz + 0.05 * S), "Neck"),
        ("Jaw", (0, hy - 0.06 * S, hz - 0.11 * S), (0, hy - 0.28 * S, hz - 0.12 * S), "Head"),
        ("Tail_1", (0, 0.50 * S, z0), (0, 0.80 * S, z0 - 0.04 * S), "Spine"),
        ("Tail_2", (0, 0.80 * S, z0 - 0.04 * S), (0, 1.05 * S, z0 - 0.02 * S), "Tail_1"),
    ]
    for lname, side, ly in leg_defs:
        lx = side * 0.16 * S
        knee_y = ly + (0.085 if ly > 0 else -0.025) * S
        par = "Chest" if ly < 0 else "Spine"
        bones.append((f"Leg{lname}_U", (lx, ly, z0 - 0.05 * S), (lx, knee_y, knee_z), par))
        bones.append((f"Leg{lname}_L", (lx, knee_y, knee_z), (lx, ly, 0.04 * S), f"Leg{lname}_U"))

    ob, forced = p.build_mesh_object(name, mat)
    arm = create_armature(name, bones)
    skin_mesh_to_armature(ob, arm, bones, forced, 0.05 * S)

    def anim_idle(t):
        s = math.sin(t * math.tau)
        return {
            "Chest": (s * 1.5, 0, 0),
            "Neck": (-s * 3.0, 0, s * 3.0),
            "Head": (s * 4.0, 0, math.sin(t * math.tau * 0.5) * 6.0),
            "Tail_1": (s * 8.0, 0, math.cos(t * math.tau) * 14.0),
            "Tail_2": (s * 6.0, 0, math.cos(t * math.tau - 0.7) * 16.0),
        }, (0, 0, s * 0.01), None

    def anim_gait(t, amp, bob, gallop=False):
        ang = t * math.tau
        s = math.sin(ang)
        c = math.cos(ang)
        if gallop:
            fl, fr, bl, br = math.sin(ang), math.sin(ang + 0.4), -math.sin(ang), -math.sin(ang + 0.4)
        else:
            fl, fr, bl, br = s, -s, -s, s
        return {
            "Root": (c * (6.0 if gallop else 2.0), 0, 0),
            "Spine": (-c * (8.0 if gallop else 2.0), 0, s * 3.0),
            "Neck": (c * 5.0, 0, 0),
            "Head": (-c * 4.0, 0, 0),
            "Tail_1": (10.0 - s * 10.0, 0, s * 8.0),
            "LegFL_U": (-fl * amp, 0, 0),
            "LegFL_L": (max(0.0, fl) * amp * 0.9, 0, 0),
            "LegFR_U": (-fr * amp, 0, 0),
            "LegFR_L": (max(0.0, fr) * amp * 0.9, 0, 0),
            "LegBL_U": (-bl * amp, 0, 0),
            "LegBL_L": (max(0.0, bl) * amp * 0.9, 0, 0),
            "LegBR_U": (-br * amp, 0, 0),
            "LegBR_L": (max(0.0, br) * amp * 0.9, 0, 0),
        }, (0, 0, abs(c) * bob), None

    def anim_attack(t):
        k = math.sin(t * math.pi)
        return {
            "Root": (-18.0 * k, 0, 0),
            "Neck": (22.0 * k, 0, 0),
            "Head": (10.0 * k, 0, 0),
            "Jaw": (35.0 * k, 0, 0),
            "LegFL_U": (-42.0 * k, 0, 0),
            "LegFR_U": (-42.0 * k, 0, 0),
            "Tail_1": (20.0 * k, 0, 0),
        }, (0, -0.18 * k, 0.14 * k), None

    def anim_hurt(t):
        k = math.sin(t * math.pi)
        return {"Root": (-12.0 * k, 0, 0), "Neck": (-16.0 * k, 0, 10.0 * k)}, (0, 0.12 * k, 0), None

    def anim_die(t):
        k = min(1.0, t * 1.15)
        return {
            "Root": (0, 88.0 * k, 0),
            "Neck": (14.0 * k, 0, 0),
            "LegFL_U": (-25.0 * k, 0, 20.0 * k),
            "LegBL_U": (-25.0 * k, 0, 20.0 * k),
        }, (0, 0, -z0 * 0.65 * k), None

    clips = [
        ("Idle", 36, anim_idle),
        ("Walk", 26, lambda t: anim_gait(t, 28.0, 0.025, False)),
        ("Run", 18, lambda t: anim_gait(t, 44.0, 0.06, True)),
        ("Attack", 16, anim_attack),
        ("Hurt", 12, anim_hurt),
        ("Die", 22, anim_die),
    ]
    return arm, [ob], clips


def build_goblin(mat):
    p = MeshPart("Goblin")
    skin = (0.45, 0.72, 0.28)
    skin2 = (0.34, 0.56, 0.20)
    tunic = (0.58, 0.34, 0.18)
    leather = (0.28, 0.18, 0.10)
    club_c = (0.48, 0.30, 0.16)
    iron = (0.55, 0.58, 0.64)

    # Chunky mischievous goblin torso, tunic, shoulder strap & loincloth
    p.sphere((0, 0, 0.72), (0.24, 0.20, 0.28), skin, sub=2, bone="Chest")
    p.cone((0, 0, 0.42), (0, 0, 0.72), 0.25, 0.22, 10, tunic, bone="Hips")
    p.cone((0, 0, 0.50), (0, 0, 0.58), 0.25, 0.25, 10, leather, bone="Hips")
    p.box((0, -0.23, 0.54), (0.09, 0.04, 0.07), (0.85, 0.72, 0.25), bone="Hips")
    p.cone((-0.14, 0.0, 0.88), (0.16, 0.0, 0.54), 0.04, 0.04, 6, leather, bone="Chest")
    p.box((0.20, -0.14, 0.52), (0.09, 0.08, 0.11), leather, rot=Euler((0, 0, math.radians(-22))), bone="Hips")
    p.fan_panel([(-0.11, -0.23, 0.52), (0.11, -0.23, 0.52), (0.08, -0.26, 0.30), (-0.09, -0.25, 0.33)], 0.022, tunic, bone="Hips")
    p.fan_panel([(-0.12, 0.22, 0.52), (0.12, 0.22, 0.52), (0.10, 0.26, 0.32), (-0.11, 0.25, 0.34)], 0.022, tunic, bone="Hips")

    # Head, big nose, pointed ears, teeth, brow ridge, angry eyes
    p.sphere((0, -0.02, 1.15), (0.22, 0.21, 0.21), skin, sub=2, bone="Head")
    p.sphere((0, -0.175, 1.23), (0.13, 0.05, 0.032), skin2, sub=1, bone="Head")
    p.sphere((0, -0.21, 1.11), (0.06, 0.09, 0.055), skin2, sub=1, bone="Head")
    for s in (-1, 1):
        p.cone((s * 0.19, 0.0, 1.16), (s * 0.44, 0.08, 1.24), 0.065, 0.008, 6, skin, bone="Head")
        p.cone((s * 0.05, -0.20, 1.03), (s * 0.055, -0.21, 1.07), 0.015, 0.002, 5, (0.95, 0.92, 0.85), bone="Head")
    p.eyes((0, -0.18, 1.18), 0.095, 0.048, (0.92, 0.22, 0.10), angry=True, bone="Head")

    # Arms + Elbow Wraps + Hands + Banded Iron-Spiked Mace on Right Hand
    for s, side in ((1, "L"), (-1, "R")):
        p.sphere((s * 0.27, 0, 0.85), (0.082, 0.082, 0.082), skin, sub=1, bone=f"Arm{side}")
        p.cone((s * 0.28, 0, 0.86), (s * 0.34, -0.03, 0.62), 0.075, 0.06, 8, skin, bone=f"Arm{side}")
        p.sphere((s * 0.34, -0.03, 0.61), (0.068, 0.068, 0.055), leather, sub=1, bone=f"Forearm{side}")
        p.cone((s * 0.34, -0.03, 0.62), (s * 0.34, -0.08, 0.42), 0.062, 0.054, 8, leather, bone=f"Forearm{side}")
        p.sphere((s * 0.34, -0.09, 0.38), (0.06, 0.06, 0.06), skin, sub=1, bone=f"Forearm{side}")
    p.cone((-0.34, -0.04, 0.38), (-0.34, -0.64, 0.38), 0.032, 0.075, 8, club_c, bone="ForearmR")
    p.sphere((-0.34, -0.03, 0.38), (0.044, 0.044, 0.044), iron, sub=1, bone="ForearmR")
    p.cone((-0.34, -0.45, 0.38), (-0.34, -0.62, 0.38), 0.076, 0.088, 8, iron, bone="ForearmR")
    p.sphere((-0.34, -0.64, 0.38), (0.078, 0.065, 0.078), iron, sub=1, bone="ForearmR")
    for a in range(6):
        ang = a * math.tau / 6.0
        p.cone((-0.34 + math.cos(ang) * 0.075, -0.54, 0.38 + math.sin(ang) * 0.075),
               (-0.34 + math.cos(ang) * 0.145, -0.54, 0.38 + math.sin(ang) * 0.145), 0.022, 0.004, 4, iron, bone="ForearmR")

    # Legs + Knee Pads + Calf Wraps
    for s, side in ((1, "L"), (-1, "R")):
        p.cone((s * 0.12, 0, 0.48), (s * 0.13, -0.02, 0.25), 0.08, 0.065, 8, skin2, bone=f"Leg{side}")
        p.sphere((s * 0.13, -0.045, 0.25), (0.068, 0.055, 0.058), leather, sub=1, bone=f"Shin{side}")
        p.cone((s * 0.13, -0.02, 0.25), (s * 0.13, 0.0, 0.05), 0.065, 0.052, 8, tunic, bone=f"Shin{side}")
        p.sphere((s * 0.13, -0.05, 0.045), (0.07, 0.10, 0.045), leather, sub=1, bone=f"Shin{side}")

    bones = [
        ("Hips", (0, 0, 0.48), (0, 0, 0.62), None),
        ("Spine", (0, 0, 0.62), (0, 0, 0.78), "Hips"),
        ("Chest", (0, 0, 0.78), (0, 0, 0.96), "Spine"),
        ("Head", (0, 0, 0.96), (0, -0.02, 1.32), "Chest"),
        ("ArmL", (0.28, 0, 0.86), (0.34, -0.03, 0.62), "Chest"),
        ("ForearmL", (0.34, -0.03, 0.62), (0.34, -0.09, 0.38), "ArmL"),
        ("ArmR", (-0.28, 0, 0.86), (-0.34, -0.03, 0.62), "Chest"),
        ("ForearmR", (-0.34, -0.03, 0.62), (-0.34, -0.09, 0.38), "ArmR"),
        ("LegL", (0.12, 0, 0.48), (0.13, -0.02, 0.25), "Hips"),
        ("ShinL", (0.13, -0.02, 0.25), (0.13, 0.0, 0.04), "LegL"),
        ("LegR", (-0.12, 0, 0.48), (-0.13, -0.02, 0.25), "Hips"),
        ("ShinR", (-0.13, -0.02, 0.25), (-0.13, 0.0, 0.04), "LegR"),
    ]
    ob, forced = p.build_mesh_object("Goblin", mat)
    arm = create_armature("Goblin", bones)
    skin_mesh_to_armature(ob, arm, bones, forced, 0.05)

    def anim_idle(t):
        s = math.sin(t * math.tau)
        return {
            "Spine": (8.0 + s * 3.0, 0, 0),
            "Head": (-6.0, 0, s * 10.0),
            "ArmL": (-14.0, 0, 0),
            "ForearmL": (-30.0, 0, 0),
            "ArmR": (-22.0 + s * 5.0, 0, 0),
            "ForearmR": (-42.0, 0, 0),
        }, (0, 0, s * 0.02), None

    def anim_stride(t, amp, lean):
        ang = t * math.tau
        s = math.sin(ang)
        c = math.cos(ang)
        return {
            "Hips": (lean * 0.3, 0, s * 6.0),
            "Spine": (lean, 0, -s * 8.0),
            "Head": (-lean * 0.6, 0, 0),
            "ArmL": (s * amp - 10.0, 0, 0),
            "ForearmL": (-30.0, 0, 0),
            "ArmR": (-s * amp - 18.0, 0, 0),
            "ForearmR": (-38.0, 0, 0),
            "LegL": (-s * amp, 0, 0),
            "ShinL": (max(0.0, -c) * amp, 0, 0),
            "LegR": (s * amp, 0, 0),
            "ShinR": (max(0.0, c) * amp, 0, 0),
        }, (0, 0, abs(c) * 0.03), None

    def anim_attack(t):
        wind = math.sin(min(1.0, t / 0.30) * math.pi * 0.5) if t < 0.30 else max(0.0, 1.0 - (t - 0.30) / 0.25)
        smash = 0.0 if t < 0.25 else math.sin(min(1.0, (t - 0.25) / 0.50) * math.pi)
        return {
            "Spine": (-16.0 * wind + 32.0 * smash, 0, -18.0 * wind + 24.0 * smash),
            "ArmR": (-145.0 * wind - 85.0 * smash, 0, 0),
            "ForearmR": (-22.0, 0, 0),
            "ArmL": (-45.0 * smash, 0, 0),
        }, (0, 0, -0.05 * smash), None

    def anim_hurt(t):
        k = math.sin(t * math.pi)
        return {"Spine": (-24.0 * k, 0, 0), "Head": (-14.0 * k, 0, 0)}, (0, 0.1 * k, 0), None

    def anim_die(t):
        k = min(1.0, t * 1.15)
        return {"Hips": (-85.0 * k, 0, 12.0 * k), "ArmL": (-35.0 * k, 0, 0), "ArmR": (-45.0 * k, 0, 0)}, (0, 0, -0.44 * k), None

    return arm, [ob], [
        ("Idle", 36, anim_idle),
        ("Walk", 26, lambda t: anim_stride(t, 28.0, 10.0)),
        ("Run", 18, lambda t: anim_stride(t, 42.0, 22.0)),
        ("Attack", 16, anim_attack),
        ("Hurt", 12, anim_hurt),
        ("Die", 22, anim_die),
    ]


def build_skeleton(mat):
    p = MeshPart("Skeleton")
    bone_c = (0.92, 0.89, 0.80)
    cloak_c = (0.28, 0.16, 0.42)
    socket_c = (0.08, 0.04, 0.12)
    glow_eye = (0.76, 0.42, 1.0)
    blade_c = (0.68, 0.74, 0.86)

    # Spine + Arched Ribcage + Sternum + Pelvis + Collar & Jagged Cloak
    p.cone((0, 0, 0.78), (0, 0, 1.42), 0.04, 0.04, 8, bone_c, bone="Spine")
    p.box((0, 0, 0.82), (0.32, 0.16, 0.10), bone_c, bone="Hips")
    p.cone((0, -0.13, 1.02), (0, -0.14, 1.34), 0.032, 0.045, 6, bone_c, bone="Chest")
    for r in range(4):
        rz = 1.04 + r * 0.088
        rw = 0.20 - r * 0.015
        for s in (-1, 1):
            p.cone((s * 0.04, 0.06, rz), (s * rw, -0.02, rz + 0.01), 0.022, 0.020, 6, bone_c, bone="Chest")
            p.cone((s * rw, -0.02, rz + 0.01), (s * 0.03, -0.13, rz), 0.020, 0.018, 6, bone_c, bone="Chest")
    p.cone((0, 0.04, 1.40), (0, 0.12, 1.52), 0.26, 0.30, 8, cloak_c, bone="Chest")
    p.fan_panel([(-0.24, 0.15, 1.40), (0.24, 0.15, 1.40), (0.30, 0.25, 0.65), (0.08, 0.22, 0.76), (0.0, 0.26, 0.56), (-0.10, 0.22, 0.76), (-0.30, 0.25, 0.65)], 0.03, cloak_c, bone="Cloak")

    # Skull + Jaw + Glowing Purple Eyes
    p.sphere((0, 0, 1.62), (0.17, 0.18, 0.19), bone_c, sub=2, bone="Head")
    p.box((0, -0.08, 1.46), (0.14, 0.14, 0.08), bone_c, bone="Head")
    for s in (-1, 1):
        p.sphere((s * 0.07, -0.15, 1.61), (0.045, 0.03, 0.05), socket_c, sub=1, bone="Head")
        p.sphere((s * 0.07, -0.17, 1.61), (0.022, 0.02, 0.022), glow_eye, sub=0, bone="Head")

    # Bony limbs + Pauldrons + Kneecaps + Curved Fantasy Scimitar in right hand
    for s, side in ((1, "L"), (-1, "R")):
        p.cone((s * 0.21, 0, 1.40), (s * 0.35, 0.0, 1.32), 0.095, 0.025, 6, (0.36, 0.34, 0.42), bone=f"Arm{side}")
        p.cone((s * 0.23, 0, 1.38), (s * 0.26, 0, 1.12), 0.035, 0.03, 6, bone_c, bone=f"Arm{side}")
        p.cone((s * 0.26, 0, 1.12), (s * 0.26, -0.03, 0.85), 0.03, 0.028, 6, bone_c, bone=f"Forearm{side}")
        p.sphere((s * 0.26, -0.04, 0.83), (0.045, 0.045, 0.045), bone_c, sub=1, bone=f"Forearm{side}")
        p.cone((s * 0.11, 0, 0.80), (s * 0.12, 0, 0.42), 0.04, 0.032, 6, bone_c, bone=f"Leg{side}")
        p.sphere((s * 0.12, -0.035, 0.42), (0.048, 0.042, 0.048), bone_c, sub=1, bone=f"Shin{side}")
        p.cone((s * 0.12, 0, 0.42), (s * 0.12, 0.01, 0.06), 0.032, 0.028, 6, bone_c, bone=f"Shin{side}")
        p.box((s * 0.12, -0.06, 0.03), (0.08, 0.18, 0.05), bone_c, bone=f"Shin{side}")
    p.cone((-0.26, 0.04, 0.83), (-0.26, -0.14, 0.83), 0.024, 0.026, 6, (0.58, 0.48, 0.30), bone="ForearmR")
    p.box((-0.26, -0.15, 0.83), (0.09, 0.03, 0.15), (0.68, 0.56, 0.32), bone="ForearmR")
    p.fan_panel([(-0.26, -0.16, 0.80), (-0.26, -0.52, 0.82), (-0.26, -0.82, 0.94), (-0.26, -0.94, 1.02), (-0.26, -0.74, 0.86), (-0.26, -0.46, 0.76), (-0.26, -0.16, 0.75)], 0.022, blade_c, bone="ForearmR")

    bones = [
        ("Hips", (0, 0, 0.82), (0, 0, 0.96), None),
        ("Spine", (0, 0, 0.96), (0, 0, 1.14), "Hips"),
        ("Chest", (0, 0, 1.14), (0, 0, 1.42), "Spine"),
        ("Cloak", (0, 0.17, 1.38), (0, 0.22, 0.72), "Chest"),
        ("Head", (0, 0, 1.42), (0, 0, 1.76), "Chest"),
        ("ArmL", (0.23, 0, 1.38), (0.26, 0, 1.12), "Chest"),
        ("ForearmL", (0.26, 0, 1.12), (0.26, -0.04, 0.83), "ArmL"),
        ("ArmR", (-0.23, 0, 1.38), (-0.26, 0, 1.12), "Chest"),
        ("ForearmR", (-0.26, 0, 1.12), (-0.26, -0.04, 0.83), "ArmR"),
        ("LegL", (0.11, 0, 0.80), (0.12, 0, 0.42), "Hips"),
        ("ShinL", (0.12, 0, 0.42), (0.12, 0, 0.04), "LegL"),
        ("LegR", (-0.11, 0, 0.80), (-0.12, 0, 0.42), "Hips"),
        ("ShinR", (-0.12, 0, 0.42), (-0.12, 0, 0.04), "LegR"),
    ]
    ob, forced = p.build_mesh_object("Skeleton", mat)
    arm = create_armature("Skeleton", bones)
    skin_mesh_to_armature(ob, arm, bones, forced, 0.05)

    def anim_idle(t):
        s = math.sin(t * math.tau)
        return {
            "Spine": (4.0 + s * 2.5, 0, s * 4.0),
            "Head": (s * 4.0, 0, math.cos(t * math.tau) * 8.0),
            "ArmL": (-14.0, 0, 0),
            "ArmR": (-24.0, 0, 0),
            "ForearmR": (-35.0, 0, 0),
            "Cloak": (8.0 + s * 4.0, 0, 0),
        }, (0, 0, s * 0.015), None

    def anim_stride(t, amp, lean):
        ang = t * math.tau
        s = math.sin(ang)
        c = math.cos(ang)
        return {
            "Hips": (lean * 0.3, 0, s * 5.0),
            "Spine": (lean, 0, -s * 6.0),
            "ArmL": (s * amp - 10.0, 0, 0),
            "ForearmL": (-28.0, 0, 0),
            "ArmR": (-s * amp - 20.0, 0, 0),
            "ForearmR": (-36.0, 0, 0),
            "LegL": (-s * amp, 0, 0),
            "ShinL": (max(0.0, -c) * amp * 1.2, 0, 0),
            "LegR": (s * amp, 0, 0),
            "ShinR": (max(0.0, c) * amp * 1.2, 0, 0),
            "Cloak": (16.0 + lean * 0.5, 0, -s * 6.0),
        }, (0, 0, abs(c) * 0.03), None

    def anim_attack(t):
        k = math.sin(t * math.pi)
        return {
            "Spine": (14.0 * k, 0, -25.0 + 55.0 * t),
            "ArmR": (-110.0 * k - 15.0, 0, -25.0 + 60.0 * t),
            "ForearmR": (-24.0, 0, 0),
            "Cloak": (28.0 * k, 0, 0),
        }, (0, 0, 0), None

    def anim_hurt(t):
        k = math.sin(t * math.pi)
        return {"Spine": (-22.0 * k, 0, 0), "Head": (-18.0 * k, 0, 0)}, (0, 0.1 * k, 0), None

    def anim_die(t):
        k = min(1.0, t * 1.15)
        return {"Hips": (-88.0 * k, 0, -10.0 * k), "ArmL": (-40.0 * k, 0, 0), "ArmR": (-30.0 * k, 0, 0)}, (0, 0, -0.76 * k), None

    return arm, [ob], [
        ("Idle", 40, anim_idle),
        ("Walk", 28, lambda t: anim_stride(t, 26.0, 8.0)),
        ("Run", 20, lambda t: anim_stride(t, 38.0, 18.0)),
        ("Attack", 16, anim_attack),
        ("Hurt", 12, anim_hurt),
        ("Die", 24, anim_die),
    ]


def build_rabbit(mat):
    p = MeshPart("Rabbit")
    fur = (0.94, 0.91, 0.88)
    pink = (1.0, 0.72, 0.78)
    eye = (0.45, 0.12, 0.18)

    p.sphere((0, 0.04, 0.24), (0.20, 0.26, 0.19), fur, sub=2, bone="Body")
    p.sphere((0, 0.30, 0.26), (0.09, 0.09, 0.09), (1.0, 1.0, 1.0), sub=1, bone="Tail")
    p.sphere((0, -0.22, 0.42), (0.15, 0.16, 0.14), fur, sub=2, bone="Head")
    p.sphere((0, -0.37, 0.39), (0.035, 0.03, 0.03), pink, sub=1, bone="Head")
    p.eyes((0, -0.34, 0.44), 0.075, 0.038, eye, angry=False, bone="Head")

    for s, side in ((1, "L"), (-1, "R")):
        p.sphere((s * 0.065, -0.18, 0.68), (0.045, 0.025, 0.17), fur, sub=1, rot=Euler((math.radians(-10), math.radians(s * 12), 0)), bone=f"Ear{side}")
        p.sphere((s * 0.065, -0.195, 0.67), (0.026, 0.015, 0.12), pink, sub=1, rot=Euler((math.radians(-10), math.radians(s * 12), 0)), bone=f"Ear{side}")
        p.sphere((s * 0.13, 0.12, 0.11), (0.07, 0.13, 0.07), fur, sub=1, bone=f"Hind{side}")
        p.cone((s * 0.09, -0.16, 0.16), (s * 0.09, -0.18, 0.03), 0.035, 0.028, 6, fur, bone=f"Front{side}")

    bones = [
        ("Root", (0, 0, 0.20), (0, -0.05, 0.20), None),
        ("Body", (0, 0.04, 0.22), (0, -0.14, 0.34), "Root"),
        ("Head", (0, -0.16, 0.34), (0, -0.26, 0.48), "Body"),
        ("EarL", (0.06, -0.16, 0.52), (0.08, -0.18, 0.80), "Head"),
        ("EarR", (-0.06, -0.16, 0.52), (-0.08, -0.18, 0.80), "Head"),
        ("Tail", (0, 0.26, 0.25), (0, 0.38, 0.28), "Body"),
        ("HindL", (0.13, 0.12, 0.15), (0.13, -0.02, 0.05), "Root"),
        ("HindR", (-0.13, 0.12, 0.15), (-0.13, -0.02, 0.05), "Root"),
        ("FrontL", (0.09, -0.16, 0.16), (0.09, -0.18, 0.03), "Body"),
        ("FrontR", (-0.09, -0.16, 0.16), (-0.09, -0.18, 0.03), "Body"),
    ]
    ob, forced = p.build_mesh_object("Rabbit", mat)
    arm = create_armature("Rabbit", bones)
    skin_mesh_to_armature(ob, arm, bones, forced, 0.04)

    def anim_idle(t):
        s = math.sin(t * math.tau)
        return {"EarL": (s * 8, 0, 0), "EarR": (-s * 8, 0, 0), "Head": (s * 4, 0, math.cos(t * math.tau) * 5)}, (0, 0, 0), None

    def anim_hop(t, hop):
        s = max(0.0, math.sin(t * math.tau))
        c = math.cos(t * math.tau)
        return {
            "Body": (-c * 16.0, 0, 0),
            "EarL": (s * 18.0, 0, 0),
            "EarR": (s * 18.0, 0, 0),
            "HindL": (c * 35.0, 0, 0),
            "HindR": (c * 35.0, 0, 0),
            "FrontL": (-c * 35.0, 0, 0),
            "FrontR": (-c * 35.0, 0, 0),
        }, (0, 0, s * hop), None

    def anim_hurt(t):
        k = math.sin(t * math.pi)
        return {"EarL": (40 * k, 0, 0), "EarR": (40 * k, 0, 0), "Body": (-15 * k, 0, 0)}, (0, 0.08 * k, 0), None

    def anim_die(t):
        k = min(1.0, t * 1.2)
        return {"Root": (0, 86.0 * k, 0)}, (0, 0, -0.10 * k), None

    return arm, [ob], [
        ("Idle", 30, anim_idle),
        ("Walk", 18, lambda t: anim_hop(t, 0.14)),
        ("Run", 14, lambda t: anim_hop(t, 0.28)),
        ("Attack", 14, lambda t: anim_hop(t, 0.24)),
        ("Hurt", 12, anim_hurt),
        ("Die", 18, anim_die),
    ]


def build_ancient_dragon(mat):
    p = MeshPart("AncientDragon")
    obsidian = (0.16, 0.14, 0.22)
    scale2 = (0.28, 0.22, 0.36)
    ember = (0.95, 0.36, 0.12)
    belly = (0.42, 0.34, 0.30)
    wing_mem = (0.34, 0.12, 0.18)
    horn = (0.82, 0.72, 0.56)

    # Massive draconic body, armored chest, magma core ribs & crest spines
    p.sphere((0, 0.2, 1.55), (0.65, 1.15, 0.58), obsidian, sub=2, bone="Spine")
    p.sphere((0, -0.55, 1.72), (0.74, 0.66, 0.66), obsidian, sub=2, bone="Chest")
    p.sphere((0, 0.0, 1.20), (0.50, 0.98, 0.26), belly, sub=2, bone="Spine")
    p.sphere((0, -1.16, 1.62), (0.22, 0.14, 0.24), ember, sub=1, bone="Chest")
    for k in range(5):
        p.cone((0, -0.6 + k * 0.42, 2.15), (0, -0.45 + k * 0.42, 2.48), 0.08, 0.01, 5, ember, bone="Spine")

    # Neck (2 segments) -> Horned Head + Cheek Horns + Ember Nostrils + Jaw + Glowing Eyes
    p.cone((0, -1.05, 1.85), (0, -1.45, 2.45), 0.36, 0.28, 10, obsidian, bone="Neck_1")
    p.cone((0, -1.45, 2.45), (0, -1.78, 2.95), 0.28, 0.22, 10, obsidian, bone="Neck_2")
    p.sphere((0, -2.05, 3.05), (0.32, 0.42, 0.26), obsidian, sub=2, bone="Head")
    p.sphere((0, -2.42, 3.02), (0.18, 0.24, 0.14), scale2, sub=1, bone="Head")
    p.box((0, -2.25, 2.88), (0.24, 0.44, 0.09), belly, bone="Jaw")
    p.eyes((0, -2.14, 3.12), 0.21, 0.105, (1.0, 0.72, 0.15), angry=True, bone="Head")
    for s in (-1, 1):
        p.cone((s * 0.18, -1.92, 3.22), (s * 0.42, -1.32, 3.74), 0.095, 0.015, 7, horn, bone="Head")
        p.cone((s * 0.24, -1.96, 3.02), (s * 0.48, -1.58, 3.18), 0.055, 0.010, 6, horn, bone="Head")
        p.sphere((s * 0.075, -2.58, 3.06), (0.032, 0.025, 0.025), ember, sub=0, bone="Head")

    # Sweeping Articulated Tail (3 segments + dorsal fin + forked ember halberd tip)
    p.cone((0, 1.25, 1.50), (0, 2.20, 1.25), 0.34, 0.22, 8, obsidian, bone="Tail_1")
    p.cone((0, 2.20, 1.25), (0, 3.15, 1.05), 0.22, 0.12, 8, obsidian, bone="Tail_2")
    p.cone((0, 3.15, 1.05), (0, 3.95, 1.15), 0.12, 0.03, 6, ember, bone="Tail_3")
    for tk, ty, tz in ((0, 1.72, 1.58), (1, 2.68, 1.32)):
        p.cone((0, ty, tz), (0, ty + 0.14, tz + 0.28), 0.06, 0.008, 4, ember, bone=f"Tail_{tk + 1}")
    p.fan_panel([(0.0, 3.65, 1.12), (0.36, 4.02, 1.16), (0.0, 4.35, 1.20), (-0.36, 4.02, 1.16)], 0.04, ember, bone="Tail_3")

    # Giant Swept Dragon Wing Spars, Wrist Claws, Finger Struts & Tapered Membranes
    for s, side in ((1, "L"), (-1, "R")):
        sh = (s * 0.52, -0.55, 2.05)
        el = (s * 1.95, -0.25, 3.10)
        tip = (s * 3.45, 0.35, 2.65)
        flank = (s * 0.46, 0.55, 1.72)
        mid_trail = (s * 1.78, 0.85, 2.02)
        tip_trail = (s * 3.05, 1.15, 2.05)
        p.cone(sh, el, 0.13, 0.08, 7, scale2, bone=f"Wing{side}_1")
        p.cone(el, tip, 0.08, 0.025, 6, scale2, bone=f"Wing{side}_2")
        p.cone(el, mid_trail, 0.045, 0.015, 5, scale2, bone=f"Wing{side}_1")
        p.cone((s * 2.55, 0.0, 2.90), tip_trail, 0.035, 0.012, 5, scale2, bone=f"Wing{side}_2")
        p.cone(el, (s * 2.02, -0.58, 3.36), 0.045, 0.008, 5, horn, bone=f"Wing{side}_1")
        p.fan_panel([sh, el, mid_trail, flank], 0.045, wing_mem, bone=f"Wing{side}_1")
        p.fan_panel([el, tip, tip_trail, (s * 1.72, 0.88, 2.02)], 0.04, wing_mem, bone=f"Wing{side}_2")

    # 4 Articulated Heavy Clawed Legs (Thigh -> Knee/Hock -> Shin -> 3 Horn Talons)
    for lname, side, ly in (("FL", 1, -0.70), ("FR", -1, -0.70), ("BL", 1, 0.78), ("BR", -1, 0.78)):
        lx = side * 0.48
        is_back = ly > 0
        ky = ly + (0.18 if is_back else -0.06)
        kz = 0.68
        p.sphere((lx, ly, 1.24), (0.30, 0.34, 0.32), obsidian, sub=1, bone=f"Leg{lname}_U")
        p.cone((lx, ly, 1.28), (lx, ky, kz), 0.25, 0.17, 8, obsidian, bone=f"Leg{lname}_U")
        p.sphere((lx, ky, kz), (0.16, 0.18, 0.16), scale2, sub=1, bone=f"Leg{lname}_L")
        p.cone((lx, ky, kz), (lx, ly, 0.15), 0.17, 0.14, 8, obsidian, bone=f"Leg{lname}_L")
        p.sphere((lx, ly - 0.10, 0.12), (0.19, 0.25, 0.11), scale2, sub=1, bone=f"Leg{lname}_L")
        for tc in (-0.11, 0.0, 0.11):
            p.cone((lx + tc, ly - 0.28, 0.10), (lx + tc * 1.25, ly - 0.50, 0.03), 0.045, 0.008, 5, horn, bone=f"Leg{lname}_L")

    bones = [
        ("Root", (0, 0, 1.50), (0, -0.2, 1.50), None),
        ("Spine", (0, 0.2, 1.55), (0, 1.2, 1.50), "Root"),
        ("Chest", (0, 0.0, 1.55), (0, -1.0, 1.85), "Root"),
        ("Neck_1", (0, -1.05, 1.85), (0, -1.45, 2.45), "Chest"),
        ("Neck_2", (0, -1.45, 2.45), (0, -1.78, 2.95), "Neck_1"),
        ("Head", (0, -1.78, 2.95), (0, -2.35, 3.05), "Neck_2"),
        ("Jaw", (0, -1.95, 2.86), (0, -2.42, 2.86), "Head"),
        ("Tail_1", (0, 1.25, 1.50), (0, 2.20, 1.25), "Spine"),
        ("Tail_2", (0, 2.20, 1.25), (0, 3.15, 1.05), "Tail_1"),
        ("Tail_3", (0, 3.15, 1.05), (0, 3.95, 1.15), "Tail_2"),
        ("WingL_1", (0.52, -0.55, 2.05), (1.95, -0.25, 3.10), "Chest"),
        ("WingL_2", (1.95, -0.25, 3.10), (3.45, 0.35, 2.65), "WingL_1"),
        ("WingR_1", (-0.52, -0.55, 2.05), (-1.95, -0.25, 3.10), "Chest"),
        ("WingR_2", (-1.95, -0.25, 3.10), (-3.45, 0.35, 2.65), "WingR_1"),
    ]
    for lname, side, ly in (("FL", 1, -0.70), ("FR", -1, -0.70), ("BL", 1, 0.78), ("BR", -1, 0.78)):
        lx = side * 0.48
        ky = ly + (0.18 if ly > 0 else -0.06)
        par = "Chest" if ly < 0 else "Spine"
        bones.append((f"Leg{lname}_U", (lx, ly, 1.28), (lx, ky, 0.68), par))
        bones.append((f"Leg{lname}_L", (lx, ky, 0.68), (lx, ly, 0.12), f"Leg{lname}_U"))
    ob, forced = p.build_mesh_object("AncientDragon", mat)
    arm = create_armature("AncientDragon", bones)
    skin_mesh_to_armature(ob, arm, bones, forced, 0.16)

    def anim_idle(t):
        s = math.sin(t * math.tau)
        c = math.cos(t * math.tau)
        return {
            "Chest": (s * 3.0, 0, 0),
            "Neck_1": (s * 4.0, 0, 0),
            "Head": (-s * 5.0, 0, c * 4.0),
            "Jaw": (6.0 + max(0.0, s) * 8.0, 0, 0),
            "WingL_1": (0, -s * 14.0, 0),
            "WingL_2": (0, -c * 10.0, 0),
            "WingR_1": (0, s * 14.0, 0),
            "WingR_2": (0, c * 10.0, 0),
            "Tail_1": (s * 4.0, 0, c * 10.0),
            "Tail_2": (0, 0, math.cos(t * math.tau - 0.8) * 12.0),
        }, (0, 0, s * 0.04), None

    def anim_move(t, amp):
        ang = t * math.tau
        s = math.sin(ang)
        c = math.cos(ang)
        return {
            "Root": (c * 3.0, 0, 0),
            "LegFL_U": (-s * amp, 0, 0),
            "LegFL_L": (max(0.0, s) * amp * 0.7, 0, 0),
            "LegFR_U": (s * amp, 0, 0),
            "LegFR_L": (max(0.0, -s) * amp * 0.7, 0, 0),
            "LegBL_U": (s * amp, 0, 0),
            "LegBL_L": (max(0.0, -s) * amp * 0.7, 0, 0),
            "LegBR_U": (-s * amp, 0, 0),
            "LegBR_L": (max(0.0, s) * amp * 0.7, 0, 0),
            "WingL_1": (0, -s * 18.0, 0),
            "WingR_1": (0, s * 18.0, 0),
            "Tail_1": (0, 0, s * 12.0),
            "Tail_2": (0, 0, -s * 14.0),
        }, (0, 0, abs(c) * 0.08), None

    def anim_attack(t):
        k = math.sin(t * math.pi)
        return {
            "Chest": (-18.0 * k, 0, 0),
            "Neck_1": (20.0 * k, 0, 0),
            "Neck_2": (18.0 * k, 0, 0),
            "Head": (-14.0 * k, 0, 0),
            "Jaw": (42.0 * k, 0, 0),
            "WingL_1": (0, -32.0 * k, 18.0 * k),
            "WingR_1": (0, 32.0 * k, -18.0 * k),
            "LegFL_U": (-35.0 * k, 0, 0),
            "LegFL_L": (45.0 * k, 0, 0),
            "LegFR_U": (-35.0 * k, 0, 0),
            "LegFR_L": (45.0 * k, 0, 0),
        }, (0, -0.25 * k, 0.25 * k), None

    def anim_hurt(t):
        k = math.sin(t * math.pi)
        return {"Neck_1": (-22.0 * k, 0, 0), "Jaw": (25.0 * k, 0, 0)}, (0, 0.2 * k, 0), None

    def anim_die(t):
        k = min(1.0, t * 1.1)
        return {"Root": (0, 82.0 * k, 0), "WingL_1": (0, 35.0 * k, 0), "Neck_1": (30.0 * k, 0, 0)}, (0, 0, -1.05 * k), None

    return arm, [ob], [
        ("Idle", 44, anim_idle),
        ("Walk", 32, lambda t: anim_move(t, 24.0)),
        ("Run", 22, lambda t: anim_move(t, 36.0)),
        ("Attack", 20, anim_attack),
        ("Hurt", 14, anim_hurt),
        ("Die", 28, anim_die),
    ]


def build_mount_horse(mat):
    p = MeshPart("Mount_Horse")
    coat = (0.58, 0.32, 0.18)
    coat2 = (0.42, 0.22, 0.12)
    mane = (0.18, 0.11, 0.09)
    blaze = (0.95, 0.92, 0.86)
    saddle_c = (0.28, 0.16, 0.09)
    cloth_c = (0.18, 0.44, 0.56)
    gold = (0.90, 0.72, 0.28)
    hoof = (0.14, 0.12, 0.12)

    # Strong equine barrel torso, haunches & armored royal saddlecloth
    p.sphere((0, 0.08, 1.02), (0.31, 0.64, 0.31), coat, sub=2, bone="Spine")
    p.sphere((0, -0.34, 1.08), (0.32, 0.34, 0.34), coat, sub=2, bone="Chest")
    p.sphere((0, 0.46, 1.06), (0.29, 0.28, 0.29), coat2, sub=2, bone="Spine")
    p.fan_panel([(-0.34, -0.22, 1.26), (0.34, -0.22, 1.26), (0.36, 0.28, 0.78), (-0.36, 0.28, 0.78)], 0.04, cloth_c, bone="Spine")
    p.box((0, 0.02, 1.32), (0.46, 0.44, 0.11), saddle_c, bone="Spine")
    p.sphere((0, 0.22, 1.38), (0.19, 0.09, 0.08), saddle_c, sub=1, bone="Spine")
    p.sphere((0, -0.16, 1.39), (0.18, 0.08, 0.09), gold, sub=1, bone="Spine")
    for s in (-1, 1):
        p.cone((s * 0.26, 0.02, 1.26), (s * 0.34, 0.02, 0.88), 0.018, 0.015, 5, gold, bone="Spine")
        p.box((s * 0.34, 0.02, 0.85), (0.04, 0.09, 0.04), gold, bone="Spine")

    # Arched Neck, Sculpted Head, Blaze Stripe, Ears, Flowing Mane & Bridle
    p.cone((0, -0.42, 1.15), (0, -0.78, 1.68), 0.22, 0.15, 10, coat, bone="Neck")
    p.fan_panel([
        (0.0, -0.34, 1.22), (0.0, -0.70, 1.78),
        (0.0, -0.58, 1.88), (0.0, -0.22, 1.32),
    ], 0.075, mane, bone="Neck")
    p.sphere((0, -0.86, 1.72), (0.16, 0.21, 0.18), coat, sub=2, bone="Head")
    p.cone((0, -0.92, 1.68), (0, -1.22, 1.48), 0.13, 0.085, 8, coat, bone="Head")
    p.sphere((0, -1.22, 1.48), (0.085, 0.09, 0.075), coat2, sub=1, bone="Head")
    p.cone((0, -0.95, 1.78), (0, -1.20, 1.54), 0.036, 0.020, 5, blaze, bone="Head")
    p.cone((0, -1.04, 1.60), (0, -1.08, 1.56), 0.125, 0.120, 10, gold, bone="Head")
    for s in (-1, 1):
        p.sphere((s * 0.115, -1.07, 1.56), (0.028, 0.028, 0.028), gold, sub=0, bone="Head")
        p.cone((s * 0.115, -1.07, 1.56), (s * 0.15, -0.66, 1.36), 0.014, 0.012, 4, saddle_c, bone="Neck")
    p.eyes((0, -0.98, 1.72), 0.125, 0.048, (0.88, 0.56, 0.14), angry=False, bone="Head")
    p.cone((0, -0.82, 1.88), (0, -1.02, 1.92), 0.06, 0.015, 6, mane, bone="Head")
    for s in (-1, 1):
        p.cone((s * 0.10, -0.80, 1.84), (s * 0.14, -0.78, 2.04), 0.048, 0.010, 6, coat, bone="Head")

    # Flowing 2-segment Horse Tail
    p.cone((0, 0.68, 1.12), (0, 0.92, 0.78), 0.075, 0.09, 8, mane, bone="Tail_1")
    p.cone((0, 0.92, 0.78), (0, 1.04, 0.34), 0.09, 0.025, 8, mane, bone="Tail_2")

    # 4 Articulated Long Horse Legs with sculpted thighs, fetlock feathers & hooves
    leg_defs = [
        ("FL", -1, -0.40),
        ("FR", 1, -0.40),
        ("BL", -1, 0.44),
        ("BR", 1, 0.44),
    ]
    knee_z = 0.50
    for lname, side, ly in leg_defs:
        lx = side * 0.19
        is_back = ly > 0
        ky = ly + (0.09 if is_back else -0.02)
        p.sphere((lx, ly, 0.98), (0.11, 0.17 if is_back else 0.13, 0.16), coat, sub=1, bone=f"Leg{lname}_U")
        p.cone((lx, ly, 0.96), (lx, ky, knee_z), 0.095 if is_back else 0.078, 0.056, 8, coat, bone=f"Leg{lname}_U")
        p.sphere((lx, ky, knee_z), (0.056, 0.058, 0.056), coat2, sub=1, bone=f"Leg{lname}_L")
        p.cone((lx, ky, knee_z), (lx, ly, 0.08), 0.054, 0.044, 8, coat2 if not is_back else coat, bone=f"Leg{lname}_L")
        p.sphere((lx, ly, 0.10), (0.058, 0.068, 0.055), blaze, sub=1, bone=f"Leg{lname}_L")
        p.cone((lx, ly, 0.07), (lx, ly - 0.02, 0.0), 0.056, 0.064, 8, hoof, bone=f"Leg{lname}_L")

    bones = [
        ("Root", (0, 0, 1.04), (0, -0.1, 1.04), None),
        ("Spine", (0, 0.08, 1.04), (0, 0.62, 1.08), "Root"),
        ("Chest", (0, 0.0, 1.04), (0, -0.44, 1.12), "Root"),
        ("Neck", (0, -0.42, 1.15), (0, -0.78, 1.68), "Chest"),
        ("Head", (0, -0.78, 1.68), (0, -1.16, 1.54), "Neck"),
        ("Tail_1", (0, 0.68, 1.12), (0, 0.92, 0.78), "Spine"),
        ("Tail_2", (0, 0.92, 0.78), (0, 1.04, 0.36), "Tail_1"),
    ]
    for lname, side, ly in leg_defs:
        lx = side * 0.19
        ky = ly + (0.09 if ly > 0 else -0.02)
        par = "Chest" if ly < 0 else "Spine"
        bones.append((f"Leg{lname}_U", (lx, ly, 0.96), (lx, ky, knee_z), par))
        bones.append((f"Leg{lname}_L", (lx, ky, knee_z), (lx, ly, 0.04), f"Leg{lname}_U"))

    ob, forced = p.build_mesh_object("Mount_Horse", mat)
    arm = create_armature("Mount_Horse", bones)
    skin_mesh_to_armature(ob, arm, bones, forced, 0.06)

    def anim_idle(t):
        s = math.sin(t * math.tau)
        return {
            "Neck": (-s * 3.5, 0, s * 2.5),
            "Head": (s * 4.5, 0, math.cos(t * math.tau * 0.5) * 4.0),
            "Tail_1": (8.0 + s * 6.0, 0, math.cos(t * math.tau) * 14.0),
            "Tail_2": (6.0, 0, math.cos(t * math.tau - 0.7) * 18.0),
        }, (0, 0, s * 0.012), None

    def anim_gait(t, amp, bob, gallop=False):
        ang = t * math.tau
        s = math.sin(ang)
        c = math.cos(ang)
        if gallop:
            fl, fr, bl, br = math.sin(ang), math.sin(ang + 0.45), -math.sin(ang), -math.sin(ang + 0.45)
        else:
            fl, fr, bl, br = s, -s, -s, s
        return {
            "Root": (c * (7.0 if gallop else 2.0), 0, 0),
            "Spine": (-c * (9.0 if gallop else 2.0), 0, s * 2.5),
            "Neck": (c * 7.0 + (8.0 if gallop else 0.0), 0, 0),
            "Head": (-c * 5.0, 0, 0),
            "Tail_1": (18.0 - s * 10.0, 0, s * 8.0),
            "Tail_2": (12.0, 0, -s * 12.0),
            "LegFL_U": (-fl * amp, 0, 0),
            "LegFL_L": (max(0.0, fl) * amp * 0.95, 0, 0),
            "LegFR_U": (-fr * amp, 0, 0),
            "LegFR_L": (max(0.0, fr) * amp * 0.95, 0, 0),
            "LegBL_U": (-bl * amp, 0, 0),
            "LegBL_L": (max(0.0, bl) * amp * 0.95, 0, 0),
            "LegBR_U": (-br * amp, 0, 0),
            "LegBR_L": (max(0.0, br) * amp * 0.95, 0, 0),
        }, (0, 0, abs(c) * bob), None

    def anim_jump(t):
        arc = math.sin(t * math.pi)
        return {
            "Root": (-16.0 * arc, 0, 0),
            "Neck": (14.0 * arc, 0, 0),
            "Head": (-10.0 * arc, 0, 0),
            "LegFL_U": (-44.0 * arc, 0, 0),
            "LegFL_L": (65.0 * arc, 0, 0),
            "LegFR_U": (-40.0 * arc, 0, 0),
            "LegFR_L": (60.0 * arc, 0, 0),
            "LegBL_U": (38.0 * arc, 0, 0),
            "LegBR_U": (38.0 * arc, 0, 0),
            "Tail_1": (26.0 * arc, 0, 0),
        }, (0, 0, 0.42 * arc), None

    return arm, [ob], [
        ("Idle", 40, anim_idle),
        ("Walk", 28, lambda t: anim_gait(t, 24.0, 0.025, False)),
        ("Run", 18, lambda t: anim_gait(t, 44.0, 0.075, True)),
        ("Jump", 20, anim_jump),
    ]


def export_creature_fbx(name, builder_fn, preview_dir="/tmp/ovion_blender_previews/creatures", out_dir=OUT_DIR):
    clear_scene()
    mat = get_vc_preview_material()
    arm, meshes, clips = builder_fn(mat)

    scn = bpy.context.scene
    scn.render.fps = FPS
    for cname, length, fn in clips:
        add_action(arm, cname, length, fn, root_bone="Root" if "Root" in arm.pose.bones else "Hips")
    arm.animation_data.action = bpy.data.actions[f"{arm.name}_Idle"]
    scn.frame_set(1)

    # Preview render Idle & Attack before 180-deg Unity export rotation
    previews = []
    if preview_dir:
        os.makedirs(preview_dir, exist_ok=True)
        scn.render.engine = "BLENDER_EEVEE"
        scn.render.resolution_x, scn.render.resolution_y = 480, 480
        if scn.world is None:
            scn.world = bpy.data.worlds.new("W")
        scn.world.use_nodes = True
        scn.world.node_tree.nodes["Background"].inputs[0].default_value = (0.16, 0.20, 0.26, 1.0)
        scn.world.node_tree.nodes["Background"].inputs[1].default_value = 0.85

        sun_d = bpy.data.lights.new("_CSun", "SUN")
        sun_d.energy = 3.5
        sun = bpy.data.objects.new("_CSun", sun_d)
        sun.rotation_euler = (math.radians(52), 0, math.radians(-30))
        scn.collection.objects.link(sun)

        dist = 7.5 if name == "AncientDragon" else (3.6 if name == "Mount_Horse" else (2.0 if name in ("Slime", "Rabbit") else 3.0))
        aim_z = 1.65 if name == "AncientDragon" else (1.05 if name == "Mount_Horse" else (0.35 if name in ("Slime", "Rabbit") else 0.78))
        cam_d = bpy.data.cameras.new("_CCam")
        cam_d.lens = 42
        cam = bpy.data.objects.new("_CCam", cam_d)
        cam.location = V((dist * 0.65, -dist, aim_z + dist * 0.22))
        cam.rotation_euler = (V((0, 0, aim_z)) - cam.location).to_track_quat("-Z", "Y").to_euler()
        scn.collection.objects.link(cam)
        scn.camera = cam

        shots = [("Idle", 1), ("Attack", 9)]
        if name == "Mount_Horse":
            shots = [("Idle", 1), ("Run", 5), ("Jump", 10)]
        for cname, frame in shots:
            act = bpy.data.actions.get(f"{arm.name}_{cname}")
            if act:
                arm.animation_data.action = act
                scn.frame_set(frame)
                bpy.context.view_layer.update()
                out_png = os.path.join(preview_dir, f"{name}_{cname}.png")
                scn.render.filepath = out_png
                bpy.ops.render.render(write_still=True)
                previews.append(out_png)

        arm.animation_data.action = bpy.data.actions[f"{arm.name}_Idle"]
        scn.frame_set(1)
        bpy.data.objects.remove(cam, do_unlink=True)
        bpy.data.objects.remove(sun, do_unlink=True)
        bpy.data.cameras.remove(cam_d)
        bpy.data.lights.remove(sun_d)

    # Rotate +180 deg around Z and bake rotation for Unity (+Z forward) matching Bahrom.fbx
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.object.select_all(action="SELECT")
    bpy.context.view_layer.objects.active = arm
    arm.rotation_euler = (0.0, 0.0, math.pi)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False, properties=False)

    fbx_path = os.path.join(out_dir, f"{name}.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx_path,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        colors_type="SRGB",
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        armature_nodetype="NULL",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.25,
        path_mode="STRIP",
    )

    tris = sum(len(o.data.polygons) for o in meshes)
    return {
        "name": name,
        "fbx": fbx_path,
        "bytes": os.path.getsize(fbx_path),
        "polys": tris,
        "clips": [c[0] for c in clips],
        "previews": previews,
    }


CREATURE_BUILDERS = [
    ("Slime", build_slime),
    ("Wolf", lambda m: build_quadruped("Wolf", ((0.42, 0.45, 0.54), (0.82, 0.84, 0.90), (0.72, 0.74, 0.80), (0.95, 0.65, 0.12), (0.3, 0.3, 0.3)), m, antlers=False, bone_scale=1.0)),
    ("Deer", lambda m: build_quadruped("Deer", ((0.70, 0.48, 0.30), (0.58, 0.38, 0.22), (0.95, 0.91, 0.84), (0.28, 0.16, 0.08), (0.86, 0.80, 0.65)), m, antlers=True, bone_scale=1.18)),
    ("Goblin", build_goblin),
    ("Skeleton", build_skeleton),
    ("Rabbit", build_rabbit),
    ("AncientDragon", build_ancient_dragon),
]


def run_all(render_preview=True):
    results = []
    preview_dir = "/tmp/ovion_blender_previews/creatures" if render_preview else None
    for name, fn in CREATURE_BUILDERS:
        results.append(export_creature_fbx(name, fn, preview_dir, out_dir=OUT_DIR))
    results.append(export_creature_fbx("Mount_Horse", build_mount_horse, preview_dir, out_dir=MOUNTS_OUT_DIR))

    # Build a showcase .blend containing all 7 creatures + Mount_Horse lined up side-by-side for editing
    clear_scene()
    mat = get_vc_preview_material()
    showcase = CREATURE_BUILDERS + [("Mount_Horse", build_mount_horse)]
    offsets = [-9.0, -6.5, -4.0, -1.8, 0.4, 2.2, 7.2, 12.2]
    for (name, fn), x in zip(showcase, offsets):
        arm, _, clips = fn(mat)
        for cname, length, cfn in clips:
            add_action(arm, cname, length, cfn, root_bone="Root" if "Root" in arm.pose.bones else "Hips")
        arm.animation_data.action = bpy.data.actions[f"{arm.name}_Idle"]
        arm.location = (x, 0.0, 0.0)
    bpy.context.scene.frame_set(1)
    saved_blend = BLEND_OUT
    try:
        bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    except RuntimeError:
        saved_blend = os.path.join(HERE, "Creatures_Showcase.blend")
        bpy.ops.wm.save_as_mainfile(filepath=saved_blend)
    return {"blend": saved_blend, "creatures": results}


if __name__ == "__main__":
    if "--factory" in sys.argv:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    print(run_all(render_preview="--preview" in sys.argv))
