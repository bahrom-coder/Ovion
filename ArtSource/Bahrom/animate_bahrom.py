"""
Generates rigged humanoid Actions for Bahrom (ArtSource/Bahrom/Bahrom.blend) and exports
Assets/OVION/Resources/OVION/Characters/Bahrom/Animations/Bahrom_Anims.fbx.

Can be executed either:
  - inside a live Blender MCP session (call `run_in_live_blender()` without factory reset), or
  - headless via CLI: blender -b --factory-startup -P ArtSource/Bahrom/animate_bahrom.py
"""
import math
import os
import sys
import bpy
from mathutils import Euler, Matrix, Quaternion, Vector

sys.path.append(os.path.expanduser("~/.cache/ovion-blender-pylib"))

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.abspath(os.path.join(HERE, "..", ".."))
BLEND_PATH = os.path.join(HERE, "Bahrom.blend")
SAVE_BLEND_PATH = os.path.join(HERE, "Bahrom_Animated.blend")
ANIM_DIR = os.path.join(PROJECT, "Assets", "OVION", "Resources", "OVION", "Characters", "Bahrom", "Animations")
FBX_OUT = os.path.join(ANIM_DIR, "Bahrom_Anims.fbx")
FPS = 30


def arm_rot(pb, rx_deg=0.0, ry_deg=0.0, rz_deg=0.0):
    """
    Convert an armature-space rotation (deg) to the pose bone's local quaternion.
    Blender Bahrom character-space convention:
      forward = -Y, backward = +Y, left = +X, right = -X, up = +Z.
      rx > 0: torso leans forward (-Y), hanging limbs swing backward (+Y)
      rz > 0: twists toward character left (+X)
      ry > 0: drops left arm toward torso / rolls clockwise around +Y
    """
    # Apply Roll/Drop around Y first, then Pitch around X, then Yaw around Z explicitly.
    r_arm = (
        Matrix.Rotation(math.radians(rz_deg), 3, "Z")
        @ Matrix.Rotation(math.radians(rx_deg), 3, "X")
        @ Matrix.Rotation(math.radians(ry_deg), 3, "Y")
    )
    m = pb.bone.matrix_local.to_3x3()
    r_local = m.inverted() @ r_arm @ m
    return r_local.to_quaternion()


def arm_loc(pb, dx=0.0, dy=0.0, dz=0.0):
    """Convert an armature-space translation offset into Hips local translation."""
    m = pb.bone.matrix_local.to_3x3()
    return m.inverted() @ Vector((dx, dy, dz))


def reset_pose(arm):
    for pb in arm.pose.bones:
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = Quaternion((1.0, 0.0, 0.0, 0.0))
        pb.location = Vector((0.0, 0.0, 0.0))
        pb.scale = Vector((1.0, 1.0, 1.0))


def set_bones(arm, frame, rot_map, hips_dz=0.0):
    reset_pose(arm)
    for bname, angles in rot_map.items():
        pb = arm.pose.bones.get(bname)
        if pb is None:
            continue
        rx, ry, rz = angles
        pb.rotation_quaternion = arm_rot(pb, rx, ry, rz)
        pb.keyframe_insert("rotation_quaternion", frame=frame)
    hips = arm.pose.bones.get("Hips")
    if hips is not None:
        hips.location = arm_loc(hips, 0.0, 0.0, hips_dz)
        hips.keyframe_insert("location", frame=frame)
        if "Hips" not in rot_map:
            hips.keyframe_insert("rotation_quaternion", frame=frame)


def build_clip(arm, name, frames_total, eval_pose_fn, step=1):
    """Sample a procedural pose evaluator across [1..frames_total] into a clean Action."""
    old = bpy.data.actions.get(name)
    if old is not None:
        bpy.data.actions.remove(old)
    act = bpy.data.actions.new(name)
    arm.animation_data_create()
    arm.animation_data.action = act

    for f in range(1, frames_total + 1, step):
        t = 0.0 if frames_total <= 1 else (f - 1) / float(frames_total - 1)
        rot_map, dz = eval_pose_fn(t)
        set_bones(arm, f, rot_map, dz)
    if frames_total > 1 and (frames_total - 1) % step != 0:
        rot_map, dz = eval_pose_fn(1.0)
        set_bones(arm, frames_total, rot_map, dz)
    return act


def neutral_arms(rx_l=4.0, rx_r=4.0, drop=40.0, bend_l=-16.0, bend_r=-16.0):
    return {
        "LeftShoulder": (0.0, 2.0, 0.0),
        "RightShoulder": (0.0, -2.0, 0.0),
        "LeftUpperArm": (rx_l, drop, 3.5),
        "RightUpperArm": (rx_r, -drop, -3.5),
        "LeftLowerArm": (bend_l, 0.0, -5.0),
        "RightLowerArm": (bend_r, 0.0, 5.0),
        "LeftHand": (0.0, 10.0, -2.0),
        "RightHand": (0.0, -10.0, 2.0),
    }


def merge(base, overrides):
    d = dict(base)
    d.update(overrides)
    return d


# ==================================================================== Evaluators
def eval_idle(t):
    ang = t * math.tau
    s = math.sin(ang)
    c = math.cos(ang)
    s2 = math.sin(ang + 0.45)
    b = neutral_arms(rx_l=3.5 + s * 1.4, rx_r=1.5 - s2 * 1.4, drop=41.0 + s * 0.9, bend_l=-14.0 + s * 1.5, bend_r=-19.0 - s2 * 1.5)
    b.update({
        "Hips": (0.5, 0.0, 3.2 + s * 1.0),
        "Spine": (2.2 + s * 1.2, 0.0, -1.8),
        "Chest": (s * 1.6, 0.0, -0.6),
        "UpperChest": (-s2 * 1.1, 0.0, -1.0),
        "Neck": (-0.6 - s2 * 0.8, 0.0, 0.4),
        "Head": (-1.5 + c * 1.0, 0.5 * s, 1.8 + math.sin(ang * 0.5) * 1.2),
        "LeftUpperLeg": (-6.0, 0.0, 2.4),
        "RightUpperLeg": (3.2, 0.0, -2.0),
        "LeftLowerLeg": (9.0, 0.0, 0.0),
        "RightLowerLeg": (4.5, 0.0, 0.0),
        "LeftFoot": (-3.5, 0.0, 0.0),
        "RightFoot": (-1.5, 0.0, 0.0),
        "Cloak_01": (4.0 + s * 2.0, 0.0, s2 * 1.2),
        "Cloak_02": (3.5 + s2 * 2.5, 0.0, -s * 1.5),
        "Cloak_03": (3.0 - c * 2.8, 0.0, s2 * 2.0),
    })
    return b, s * 0.0045


def stride_pose(t, arm_amp, leg_amp, knee_amp, forward_lean, bob_amp, cloak_lift):
    ang = t * math.tau
    s = math.sin(ang)
    c = math.cos(ang)
    leg_l = s * leg_amp
    leg_r = -s * leg_amp
    knee_l = max(0.0, -c) * knee_amp + max(0.0, -s) * (knee_amp * 0.28)
    knee_r = max(0.0, c) * knee_amp + max(0.0, s) * (knee_amp * 0.28)
    # Counter-swing with subtle elbow lag & relaxed shoulder drop
    b = neutral_arms(
        rx_l=s * arm_amp + forward_lean * 0.18,
        rx_r=-s * arm_amp + forward_lean * 0.18,
        drop=39.0,
        bend_l=-20.0 - max(0.0, -s) * (arm_amp * 0.68),
        bend_r=-20.0 - max(0.0, s) * (arm_amp * 0.68),
    )
    b.update({
        "Hips": (forward_lean * 0.25, -c * 1.8, s * 4.2),
        "Spine": (forward_lean * 0.45, c * 1.4, -s * 5.8),
        "Chest": (forward_lean * 0.30, 0.0, -s * 3.2),
        "Neck": (-forward_lean * 0.35, 0.0, 0.0),
        "Head": (-forward_lean * 0.35, 0.0, s * 2.4),
        "LeftUpperLeg": (-leg_l, 0.0, 1.2),
        "RightUpperLeg": (-leg_r, 0.0, -1.2),
        "LeftLowerLeg": (knee_l, 0.0, 0.0),
        "RightLowerLeg": (knee_r, 0.0, 0.0),
        "LeftFoot": (-knee_l * 0.38 + c * 11.0, 0.0, 0.0),
        "RightFoot": (-knee_r * 0.38 - c * 11.0, 0.0, 0.0),
        "Cloak_01": (cloak_lift + math.sin(ang * 0.5) * 3.5, 0.0, s * 2.0),
        "Cloak_02": (cloak_lift * 0.65 + c * 4.5, 0.0, -s * 2.8),
        "Cloak_03": (cloak_lift * 0.45 - s * 5.5, 0.0, s * 3.6),
    })
    return b, abs(c) * bob_amp


def eval_walk(t):
    return stride_pose(t, arm_amp=22.0, leg_amp=26.0, knee_amp=38.0, forward_lean=4.0, bob_amp=0.025, cloak_lift=10.0)


def eval_run(t):
    return stride_pose(t, arm_amp=40.0, leg_amp=40.0, knee_amp=62.0, forward_lean=14.0, bob_amp=0.048, cloak_lift=26.0)


def eval_sprint(t):
    return stride_pose(t, arm_amp=54.0, leg_amp=50.0, knee_amp=78.0, forward_lean=22.0, bob_amp=0.062, cloak_lift=40.0)


def eval_jump(t):
    e = math.sin(t * math.pi * 0.5)
    b = neutral_arms(rx_l=-48.0 * e, rx_r=-34.0 * e, drop=36.0 - 16.0 * e, bend_l=-40.0 * e, bend_r=-30.0 * e)
    b.update({
        "Hips": (4.0 * e, 0.0, 0.0),
        "Spine": (8.0 * e, 0.0, 0.0),
        "Head": (-8.0 * e, 0.0, 0.0),
        "LeftUpperLeg": (-46.0 * e, 0.0, 2.0),
        "RightUpperLeg": (-18.0 * e, 0.0, -2.0),
        "LeftLowerLeg": (68.0 * e, 0.0, 0.0),
        "RightLowerLeg": (28.0 * e, 0.0, 0.0),
        "LeftFoot": (16.0 * e, 0.0, 0.0),
        "RightFoot": (22.0 * e, 0.0, 0.0),
        "Cloak_01": (26.0 * e, 0.0, 0.0),
        "Cloak_02": (16.0 * e, 0.0, 0.0),
        "Cloak_03": (12.0 * e, 0.0, 0.0),
    })
    return b, 0.06 * e


def eval_fall(t):
    wob = math.sin(t * math.tau)
    b = neutral_arms(rx_l=-32.0 + wob * 4.0, rx_r=-28.0 - wob * 4.0, drop=18.0, bend_l=-30.0, bend_r=-30.0)
    b.update({
        "Hips": (6.0, 0.0, 0.0),
        "Spine": (8.0, 0.0, 0.0),
        "Head": (-6.0, 0.0, 0.0),
        "LeftUpperLeg": (-28.0 + wob * 5.0, 0.0, 4.0),
        "RightUpperLeg": (-14.0 - wob * 5.0, 0.0, -4.0),
        "LeftLowerLeg": (42.0, 0.0, 0.0),
        "RightLowerLeg": (26.0, 0.0, 0.0),
        "Cloak_01": (30.0 + wob * 4.0, 0.0, 0.0),
        "Cloak_02": (22.0 - wob * 5.0, 0.0, 0.0),
        "Cloak_03": (16.0 + wob * 6.0, 0.0, 0.0),
    })
    return b, 0.02


def eval_land(t):
    squash = math.sin(t * math.pi)
    b = neutral_arms(rx_l=18.0 * squash, rx_r=18.0 * squash, drop=28.0, bend_l=-35.0 * squash, bend_r=-35.0 * squash)
    b.update({
        "Hips": (12.0 * squash, 0.0, 0.0),
        "Spine": (18.0 * squash, 0.0, 0.0),
        "Head": (-14.0 * squash, 0.0, 0.0),
        "LeftUpperLeg": (-52.0 * squash, 0.0, 4.0),
        "RightUpperLeg": (-52.0 * squash, 0.0, -4.0),
        "LeftLowerLeg": (86.0 * squash, 0.0, 0.0),
        "RightLowerLeg": (86.0 * squash, 0.0, 0.0),
        "LeftFoot": (-30.0 * squash, 0.0, 0.0),
        "RightFoot": (-30.0 * squash, 0.0, 0.0),
        "Cloak_01": (12.0 + 18.0 * squash, 0.0, 0.0),
        "Cloak_02": (10.0 + 14.0 * squash, 0.0, 0.0),
    })
    return b, -0.22 * squash


def eval_crouch_idle(t):
    s = math.sin(t * math.tau)
    b = neutral_arms(rx_l=-12.0, rx_r=-12.0, drop=30.0, bend_l=-38.0, bend_r=-38.0)
    b.update({
        "Hips": (10.0, 0.0, 0.0),
        "Spine": (16.0 + s * 1.5, 0.0, 0.0),
        "Chest": (8.0, 0.0, 0.0),
        "Head": (-22.0, 0.0, 0.0),
        "LeftUpperLeg": (-54.0, 0.0, 5.0),
        "RightUpperLeg": (-46.0, 0.0, -5.0),
        "LeftLowerLeg": (92.0, 0.0, 0.0),
        "RightLowerLeg": (84.0, 0.0, 0.0),
        "LeftFoot": (-36.0, 0.0, 0.0),
        "RightFoot": (-36.0, 0.0, 0.0),
        "Cloak_01": (18.0 + s * 2.0, 0.0, 0.0),
        "Cloak_02": (12.0, 0.0, 0.0),
    })
    return b, -0.30 + s * 0.008


def eval_crouch_walk(t):
    ang = t * math.tau
    s = math.sin(ang)
    c = math.cos(ang)
    b = neutral_arms(rx_l=-12.0 + s * 18.0, rx_r=-12.0 - s * 18.0, drop=30.0, bend_l=-42.0, bend_r=-42.0)
    b.update({
        "Hips": (10.0, 0.0, s * 6.0),
        "Spine": (18.0, 0.0, -s * 6.0),
        "Head": (-24.0, 0.0, 0.0),
        "LeftUpperLeg": (-54.0 - s * 20.0, 0.0, 4.0),
        "RightUpperLeg": (-54.0 + s * 20.0, 0.0, -4.0),
        "LeftLowerLeg": (86.0 + max(0.0, -c) * 24.0, 0.0, 0.0),
        "RightLowerLeg": (86.0 + max(0.0, c) * 24.0, 0.0, 0.0),
        "LeftFoot": (-32.0, 0.0, 0.0),
        "RightFoot": (-32.0, 0.0, 0.0),
        "Cloak_01": (20.0, 0.0, 0.0),
        "Cloak_02": (14.0, 0.0, 0.0),
    })
    return b, -0.29 + abs(c) * 0.02


def eval_dodge(t):
    arch = math.sin(t * math.pi)
    b = neutral_arms(rx_l=-38.0 * arch, rx_r=-38.0 * arch, drop=28.0, bend_l=-55.0 * arch, bend_r=-55.0 * arch)
    b.update({
        "Hips": (-16.0 * arch, 0.0, 0.0),
        "Spine": (-10.0 * arch, 0.0, 0.0),
        "Head": (18.0 * arch, 0.0, 0.0),
        "LeftUpperLeg": (-22.0 * arch, 0.0, 3.0),
        "RightUpperLeg": (18.0 * arch, 0.0, -3.0),
        "LeftLowerLeg": (34.0 * arch, 0.0, 0.0),
        "RightLowerLeg": (28.0 * arch, 0.0, 0.0),
        "Cloak_01": (-8.0 * arch, 0.0, 0.0),
    })
    return b, 0.04 * arch - 0.06 * (1.0 - arch)


def eval_roll(t):
    tuck = math.sin(t * math.pi)
    spin = t * 360.0
    b = neutral_arms(rx_l=-48.0 * tuck, rx_r=-48.0 * tuck, drop=28.0, bend_l=-78.0 * tuck, bend_r=-78.0 * tuck)
    b.update({
        "Hips": (spin, 0.0, 0.0),
        "Spine": (28.0 * tuck, 0.0, 0.0),
        "Chest": (22.0 * tuck, 0.0, 0.0),
        "Head": (28.0 * tuck, 0.0, 0.0),
        "LeftUpperLeg": (-62.0 * tuck, 0.0, 3.0),
        "RightUpperLeg": (-62.0 * tuck, 0.0, -3.0),
        "LeftLowerLeg": (105.0 * tuck, 0.0, 0.0),
        "RightLowerLeg": (105.0 * tuck, 0.0, 0.0),
        "Cloak_01": (30.0 * tuck, 0.0, 0.0),
        "Cloak_02": (24.0 * tuck, 0.0, 0.0),
    })
    return b, -0.34 * tuck


def eval_swim(t):
    ang = t * math.tau
    s = math.sin(ang)
    c = math.cos(ang)
    b = neutral_arms(rx_l=-105.0 + s * 45.0, rx_r=-105.0 - s * 45.0, drop=10.0, bend_l=-24.0 - max(0.0, c) * 30.0, bend_r=-24.0 - max(0.0, -c) * 30.0)
    b.update({
        "Hips": (68.0, 0.0, s * 8.0),
        "Spine": (-8.0, 0.0, -s * 6.0),
        "Head": (-52.0, 0.0, 0.0),
        "LeftUpperLeg": (s * 24.0, 0.0, 2.0),
        "RightUpperLeg": (-s * 24.0, 0.0, -2.0),
        "LeftLowerLeg": (max(0.0, -s) * 28.0 + 10.0, 0.0, 0.0),
        "RightLowerLeg": (max(0.0, s) * 28.0 + 10.0, 0.0, 0.0),
        "Cloak_01": (16.0, 0.0, 0.0),
    })
    return b, -0.05


def eval_climb(t):
    ang = t * math.tau
    s = math.sin(ang)
    reach_l = max(0.0, s)
    reach_r = max(0.0, -s)
    b = neutral_arms(
        rx_l=-95.0 - reach_l * 52.0 + reach_r * 35.0,
        rx_r=-95.0 - reach_r * 52.0 + reach_l * 35.0,
        drop=42.0,
        bend_l=-55.0 + reach_l * 30.0,
        bend_r=-55.0 + reach_r * 30.0,
    )
    b["LeftUpperArm"] = (b["LeftUpperArm"][0], 42.0, -8.0)
    b["RightUpperArm"] = (b["RightUpperArm"][0], -42.0, 8.0)
    b.update({
        "Hips": (6.0, 0.0, s * 5.0),
        "Spine": (8.0, 0.0, -s * 6.0),
        "Head": (-22.0, 0.0, 0.0),
        "LeftUpperLeg": (-22.0 - reach_r * 36.0, 0.0, 5.0),
        "RightUpperLeg": (-22.0 - reach_l * 36.0, 0.0, -5.0),
        "LeftLowerLeg": (34.0 + reach_r * 45.0, 0.0, 0.0),
        "RightLowerLeg": (34.0 + reach_l * 45.0, 0.0, 0.0),
        "Cloak_01": (14.0, 0.0, 0.0),
    })
    return b, 0.0


def eval_attack1(t):
    # Right-to-left horizontal slash across torso
    p = min(1.0, t / 0.6)
    swing = math.sin(p * math.pi) if t < 0.6 else 0.0
    across = -1.0 + p * 2.0
    b = neutral_arms(rx_l=-32.0 * swing, rx_r=-86.0 * swing - 22.0, drop=42.0, bend_l=-52.0, bend_r=-28.0)
    b["RightUpperArm"] = (-86.0 * swing - 22.0, -42.0, 26.0 * across * swing)
    b.update({
        "Hips": (8.0 * swing, 0.0, 22.0 * across * swing),
        "Spine": (12.0 * swing, 0.0, 26.0 * across * swing),
        "UpperChest": (6.0 * swing, 0.0, 20.0 * across * swing),
        "Head": (-8.0, 0.0, -18.0 * across * swing),
        "LeftUpperLeg": (-22.0 * swing, 0.0, 4.0),
        "RightUpperLeg": (16.0 * swing, 0.0, -4.0),
        "LeftLowerLeg": (34.0 * swing, 0.0, 0.0),
        "RightLowerLeg": (18.0 * swing, 0.0, 0.0),
        "Cloak_01": (16.0 + 20.0 * swing, 0.0, -22.0 * across * swing),
    })
    return b, -0.05 * swing


def eval_attack2(t):
    # Reverse left-to-right rising slash
    p = min(1.0, t / 0.6)
    swing = math.sin(p * math.pi) if t < 0.6 else 0.0
    across = 1.0 - p * 2.0
    b = neutral_arms(rx_l=-36.0 * swing, rx_r=-96.0 * swing - 20.0, drop=42.0, bend_l=-44.0, bend_r=-24.0)
    b["RightUpperArm"] = (-96.0 * swing - 20.0, -42.0, 24.0 * across * swing)
    b.update({
        "Hips": (8.0 * swing, 0.0, 24.0 * across * swing),
        "Spine": (12.0 * swing, 0.0, 26.0 * across * swing),
        "UpperChest": (0.0, 0.0, 22.0 * across * swing),
        "Head": (-8.0, 0.0, -18.0 * across * swing),
        "LeftUpperLeg": (16.0 * swing, 0.0, 4.0),
        "RightUpperLeg": (-24.0 * swing, 0.0, -4.0),
        "LeftLowerLeg": (18.0 * swing, 0.0, 0.0),
        "RightLowerLeg": (36.0 * swing, 0.0, 0.0),
        "Cloak_01": (20.0 + 20.0 * swing, 0.0, -24.0 * across * swing),
    })
    return b, -0.05 * swing


def eval_attack3(t):
    # Heavy overhead cleave finisher
    wind = math.sin(min(1.0, t / 0.35) * math.pi * 0.5) if t < 0.35 else max(0.0, 1.0 - (t - 0.35) / 0.2)
    cleave = 0.0 if t < 0.30 else math.sin(min(1.0, (t - 0.30) / 0.35) * math.pi * 0.5)
    if t > 0.70:
        cleave *= 1.0 - (t - 0.70) / 0.30
    rx_r = -155.0 * wind - 68.0 * cleave - 20.0
    rx_l = -130.0 * wind - 45.0 * cleave - 15.0
    b = neutral_arms(rx_l=rx_l, rx_r=rx_r, drop=42.0, bend_l=-24.0, bend_r=-20.0)
    b["LeftUpperArm"] = (rx_l, 42.0, -10.0 * wind)
    b["RightUpperArm"] = (rx_r, -42.0, 10.0 * wind)
    b.update({
        "Hips": (16.0 * cleave - 6.0 * wind, 0.0, 0.0),
        "Spine": (24.0 * cleave - 12.0 * wind, 0.0, -10.0 * cleave),
        "Head": (-14.0 * cleave + 8.0 * wind, 0.0, 0.0),
        "LeftUpperLeg": (-32.0 * cleave, 0.0, 4.0),
        "RightUpperLeg": (22.0 * cleave, 0.0, -4.0),
        "LeftLowerLeg": (50.0 * cleave, 0.0, 0.0),
        "RightLowerLeg": (28.0 * cleave, 0.0, 0.0),
        "Cloak_01": (22.0 + 26.0 * cleave, 0.0, 0.0),
        "Cloak_02": (18.0 * cleave, 0.0, 0.0),
    })
    return b, 0.08 * wind - 0.14 * cleave


def eval_cast(t):
    # Gather arcane energy at chest, then thrust both palms forward
    thrust = math.sin(min(1.0, t / 0.55) * math.pi) if t < 0.6 else max(0.0, 1.0 - (t - 0.6) / 0.4) * 0.4
    b = neutral_arms(rx_l=-94.0 * thrust - 18.0, rx_r=-96.0 * thrust - 18.0, drop=44.0, bend_l=-38.0 + 24.0 * thrust, bend_r=-38.0 + 24.0 * thrust)
    b["LeftUpperArm"] = (-94.0 * thrust - 18.0, 44.0, -16.0 * thrust)
    b["RightUpperArm"] = (-96.0 * thrust - 18.0, -44.0, 16.0 * thrust)
    b.update({
        "Hips": (-4.0 * thrust, 0.0, 0.0),
        "Spine": (8.0 * thrust, 0.0, -8.0 * thrust),
        "Head": (-6.0 * thrust, 0.0, 0.0),
        "LeftUpperLeg": (-12.0 * thrust, 0.0, 4.0),
        "RightUpperLeg": (12.0 * thrust, 0.0, -4.0),
        "LeftLowerLeg": (20.0 * thrust, 0.0, 0.0),
        "RightLowerLeg": (16.0 * thrust, 0.0, 0.0),
        "Cloak_01": (24.0 * thrust + 8.0, 0.0, 0.0),
    })
    return b, -0.04 * thrust


def eval_gather(t):
    # Windup overhead -> crisp downward tool chop / harvest crouch
    wind = math.sin(min(1.0, t / 0.32) * math.pi * 0.5) if t < 0.32 else max(0.0, 1.0 - (t - 0.32) / 0.16)
    chop = 0.0 if t < 0.25 else math.sin(min(1.0, (t - 0.25) / 0.44) * math.pi)
    if t > 0.69:
        chop = max(0.0, 1.0 - (t - 0.69) / 0.31) * 0.25
    rx_r = -148.0 * wind - 68.0 * chop - 14.0
    rx_l = -45.0 * wind - 54.0 * chop - 12.0
    b = neutral_arms(rx_l=rx_l, rx_r=rx_r, drop=42.0, bend_l=-48.0 - 10.0 * chop, bend_r=-28.0 - 22.0 * chop)
    b["LeftUpperArm"] = (rx_l, 42.0, -8.0 * chop)
    b["RightUpperArm"] = (rx_r, -42.0, 14.0 * chop)
    b.update({
        "Hips": (16.0 * chop - 4.0 * wind, 0.0, 0.0),
        "Spine": (26.0 * chop - 10.0 * wind, 0.0, 10.0 * chop),
        "Head": (-14.0 * chop + 6.0 * wind, 0.0, 0.0),
        "LeftUpperLeg": (-34.0 * chop, 0.0, 4.0),
        "RightUpperLeg": (22.0 * chop, 0.0, -4.0),
        "LeftLowerLeg": (50.0 * chop, 0.0, 0.0),
        "RightLowerLeg": (32.0 * chop, 0.0, 0.0),
        "Cloak_01": (16.0 + 24.0 * chop, 0.0, 0.0),
    })
    return b, 0.03 * wind - 0.14 * chop


def eval_block(t):
    # Defensive guard / shield brace
    s = math.sin(t * math.tau)
    b = neutral_arms(rx_l=-68.0, rx_r=-42.0, drop=42.0, bend_l=-62.0, bend_r=-52.0)
    b["LeftUpperArm"] = (-68.0, 42.0, -24.0)
    b["RightUpperArm"] = (-42.0, -42.0, 12.0)
    b.update({
        "Hips": (8.0, 0.0, -14.0),
        "Spine": (10.0 + s * 1.5, 0.0, 8.0),
        "Head": (-8.0, 0.0, 6.0),
        "LeftUpperLeg": (-22.0, 0.0, 4.0),
        "RightUpperLeg": (18.0, 0.0, -4.0),
        "LeftLowerLeg": (34.0, 0.0, 0.0),
        "RightLowerLeg": (24.0, 0.0, 0.0),
        "Cloak_01": (12.0 + s * 2.5, 0.0, 0.0),
    })
    return b, -0.07


def eval_combat_move(t):
    # Alert combat-ready advance with weapon poised
    ang = t * math.tau
    s = math.sin(ang)
    c = math.cos(ang)
    b = neutral_arms(rx_l=-38.0 + s * 12.0, rx_r=-52.0 - s * 10.0, drop=40.0, bend_l=-54.0, bend_r=-48.0)
    b["LeftUpperArm"] = (b["LeftUpperArm"][0], 40.0, -12.0)
    b["RightUpperArm"] = (b["RightUpperArm"][0], -40.0, 14.0)
    b.update({
        "Hips": (8.0, 0.0, -8.0 + s * 4.0),
        "Spine": (10.0, 0.0, 6.0 - s * 5.0),
        "Head": (-10.0, 0.0, 2.0),
        "LeftUpperLeg": (-s * 24.0 - 12.0, 0.0, 3.0),
        "RightUpperLeg": (s * 24.0 - 8.0, 0.0, -3.0),
        "LeftLowerLeg": (18.0 + max(0.0, -c) * 34.0, 0.0, 0.0),
        "RightLowerLeg": (18.0 + max(0.0, c) * 34.0, 0.0, 0.0),
        "Cloak_01": (18.0 + s * 3.0, 0.0, 0.0),
    })
    return b, -0.05 + abs(c) * 0.025


def eval_die(t):
    k = min(1.0, t * 1.15)
    k_ease = k * k * (3.0 - 2.0 * k)
    b = neutral_arms(rx_l=-15.0 * k_ease, rx_r=-22.0 * k_ease, drop=26.0, bend_l=-20.0, bend_r=-20.0)
    b.update({
        "Hips": (-84.0 * k_ease, 0.0, 8.0 * k_ease),
        "Spine": (-8.0 * k_ease, 0.0, 0.0),
        "Head": (18.0 * k_ease, 0.0, 12.0 * k_ease),
        "LeftUpperLeg": (-10.0 * k_ease, 0.0, 10.0 * k_ease),
        "RightUpperLeg": (-14.0 * k_ease, 0.0, -10.0 * k_ease),
        "LeftLowerLeg": (12.0 * k_ease, 0.0, 0.0),
        "RightLowerLeg": (18.0 * k_ease, 0.0, 0.0),
        "Cloak_01": (-16.0 * k_ease, 0.0, 0.0),
    })
    return b, -0.78 * k_ease


CLIPS = [
    ("Idle", 90, eval_idle, 3),
    ("Walk", 30, eval_walk, 3),
    ("Run", 22, eval_run, 2),
    ("Sprint", 18, eval_sprint, 2),
    ("Jump", 16, eval_jump, 2),
    ("Fall", 24, eval_fall, 3),
    ("Land", 12, eval_land, 2),
    ("Crouch_Idle", 42, eval_crouch_idle, 4),
    ("Crouch_Walk", 32, eval_crouch_walk, 3),
    ("Dodge", 14, eval_dodge, 2),
    ("Roll", 18, eval_roll, 2),
    ("Swim", 30, eval_swim, 3),
    ("Climb", 28, eval_climb, 3),
    ("Attack1", 16, eval_attack1, 2),
    ("Attack2", 16, eval_attack2, 2),
    ("Attack3", 22, eval_attack3, 2),
    ("Cast", 18, eval_cast, 2),
    ("Gather", 18, eval_gather, 2),
    ("Block", 30, eval_block, 3),
    ("Combat_Move", 24, eval_combat_move, 2),
    ("Die", 28, eval_die, 3),
]


def load_bahrom_into_scene():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act, do_unlink=True)
    for col in (bpy.data.meshes, bpy.data.materials, bpy.data.armatures, bpy.data.actions, bpy.data.cameras, bpy.data.lights, bpy.data.images):
        for db in list(col):
            if db.users == 0:
                col.remove(db)
    try:
        bpy.data.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)
    except TypeError:
        bpy.data.orphans_purge()

    with bpy.data.libraries.load(BLEND_PATH, link=False) as (data_from, data_to):
        data_to.objects = list(data_from.objects)
    scn = bpy.context.scene
    for ob in data_to.objects:
        if ob is not None:
            scn.collection.objects.link(ob)
    return bpy.data.objects["Bahrom"]


def build_all_clips(arm):
    scn = bpy.context.scene
    scn.render.fps = FPS
    created = []
    for name, length, fn, step in CLIPS:
        build_clip(arm, name, length, fn, step)
        created.append({"name": name, "frames": length})
    arm.animation_data.action = bpy.data.actions["Idle"]
    scn.frame_set(1)
    return created


def export_anims_fbx(arm):
    os.makedirs(ANIM_DIR, exist_ok=True)
    if bpy.context.active_object is not None and bpy.context.active_object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    bpy.context.view_layer.objects.active = arm

    # Save editable source Bahrom_Animated.blend with all Actions preserved (-Y forward convention)
    arm.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(1)
    try:
        bpy.ops.wm.save_as_mainfile(filepath=SAVE_BLEND_PATH)
    except RuntimeError:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Bahrom_Animated_Latest.blend"))

    # Reset arm_copy to exact bind A-pose before FBX export so Unity Humanoid avatar matches Bahrom.fbx
    orig_name = arm.name
    arm.name = "_BahromOrig"
    arm_copy = arm.copy()
    arm_copy.data = arm.data.copy()
    arm_copy.name = orig_name
    if arm_copy.animation_data is None:
        arm_copy.animation_data_create()
    arm_copy.animation_data.action = None
    reset_pose(arm_copy)
    bpy.context.scene.collection.objects.link(arm_copy)
    bpy.ops.object.select_all(action="DESELECT")
    arm_copy.select_set(True)
    bpy.context.view_layer.objects.active = arm_copy
    bpy.context.view_layer.update()
    arm_copy.rotation_euler = (0.0, 0.0, math.pi)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False, properties=False)

    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=True,
        object_types={"ARMATURE"},
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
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
    )

    arm_data_tmp = arm_copy.data
    bpy.data.objects.remove(arm_copy, do_unlink=True)
    bpy.data.armatures.remove(arm_data_tmp)
    arm.name = orig_name

    bpy.context.view_layer.objects.active = arm
    arm.animation_data.action = bpy.data.actions["Idle"]
    bpy.context.scene.frame_set(1)
    return FBX_OUT


def render_pose_previews(arm, out_dir="/tmp/ovion_blender_previews/bahrom"):
    os.makedirs(out_dir, exist_ok=True)
    scn = bpy.context.scene
    scn.render.engine = "BLENDER_EEVEE"
    scn.render.resolution_x = 512
    scn.render.resolution_y = 640
    if scn.world is None:
        w = bpy.data.worlds.new("PreviewWorld")
        scn.world = w
    scn.world.use_nodes = True
    bg = scn.world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.14, 0.17, 0.24, 1.0)
        bg.inputs[1].default_value = 0.7

    # Temporary studio sun + camera
    sun_d = bpy.data.lights.new("_PrevSun", "SUN")
    sun_d.energy = 3.2
    sun = bpy.data.objects.new("_PrevSun", sun_d)
    sun.rotation_euler = (math.radians(52), 0.0, math.radians(-35))
    scn.collection.objects.link(sun)

    cam_d = bpy.data.cameras.new("_PrevCam")
    cam_d.lens = 45
    cam = bpy.data.objects.new("_PrevCam", cam_d)
    cam.location = Vector((1.7, -2.7, 1.25))
    cam.rotation_euler = (Vector((0.0, 0.0, 0.92)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    scn.collection.objects.link(cam)
    scn.camera = cam

    shots = [
        ("Idle", 1),
        ("Run", 6),
        ("Attack1", 5),
        ("Attack3", 10),
        ("Cast", 5),
        ("Gather", 9),
        ("Block", 10),
        ("Combat_Move", 6),
        ("Climb", 7),
        ("Swim", 8),
        ("Roll", 9),
        ("Die", 26),
    ]
    paths = []
    for clip_name, frame in shots:
        arm.animation_data.action = bpy.data.actions[clip_name]
        scn.frame_set(frame)
        bpy.context.view_layer.update()
        p = os.path.join(out_dir, f"bahrom_{clip_name.lower()}.png")
        scn.render.filepath = p
        bpy.ops.render.render(write_still=True)
        paths.append(p)

    # Restore pose & cleanup temporary lights/cam
    arm.animation_data.action = bpy.data.actions["Idle"]
    scn.frame_set(1)
    bpy.data.objects.remove(cam, do_unlink=True)
    bpy.data.objects.remove(sun, do_unlink=True)
    bpy.data.cameras.remove(cam_d)
    bpy.data.lights.remove(sun_d)
    return paths


def run_in_live_blender(render_preview=True):
    # Always reload Bahrom.blend cleanly so updated model geometry/textures are used
    arm = load_bahrom_into_scene()
    clips = build_all_clips(arm)
    out = export_anims_fbx(arm)
    previews = render_pose_previews(arm) if render_preview else []
    return {"clips": clips, "fbx": out, "fbx_bytes": os.path.getsize(out), "previews": previews}


if __name__ == "__main__":
    if "--factory" in sys.argv:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    arm = load_bahrom_into_scene()
    res = {"clips": build_all_clips(arm), "fbx": export_anims_fbx(arm)}
    if "--preview" in sys.argv:
        res["previews"] = render_pose_previews(arm)
    print("[animate_bahrom]", res)
