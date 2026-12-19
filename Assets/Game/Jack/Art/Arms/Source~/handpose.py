"""Pose maths shared with the Unity runtime (HandRig.cs). Blender side, for previews and tuning.
Pose file: Resources/TheWayOut/Arms/hand_poses.json (see load_all), degrees.
Per bone, three rotations in the bone's own rest frame about axes found from the rig:
  curl   about  back x boneDir   -> bends the bone towards the palm (sign checked numerically)
  spread about  the back-of-hand direction -> swings the bone sideways, positive = towards the thumb side
  twist  about  the bone direction -> positive rolls the palm towards the thumb side
local rotation = rest * curl * spread * twist."""
import bpy, json, math
from mathutils import Vector, Quaternion
FINGERS = ('index', 'middle', 'ring', 'pinky', 'thumb')

def _rot(q, v): return q @ v

def bone_axes(arm, side, back):
    """Per bone: (curlAxis, spreadAxis, twistAxis) in the bone's rest frame."""
    B = arm.data.bones; W = arm.matrix_world
    thumb_side = (W @ B[f'thumb_01_{side}'].head_local) - (W @ B[f'middle_01_{side}'].head_local)
    out = {}
    for f in FINGERS:
        for i in (1, 2, 3):
            n = f'{f}_0{i}_{side}'; b = B[n]
            Rw = (W @ b.matrix_local).to_quaternion()
            d = (W.to_3x3() @ (b.tail_local - b.head_local)).normalized()
            ts = (thumb_side - d * thumb_side.dot(d)).normalized()
            palm = -back
            a = back.cross(d).normalized()
            if _rot(Quaternion(a, 0.17), d).dot(palm) < d.dot(palm): a = -a
            s = back.copy()
            if _rot(Quaternion(s, 0.17), d).dot(ts) < d.dot(ts): s = -s
            t = d.copy()
            if _rot(Quaternion(t, 0.17), palm).dot(ts) < palm.dot(ts): t = -t
            inv = Rw.inverted()
            out[n] = tuple((inv @ v).normalized() for v in (a, s, t))
    return out

def apply_pose(arm, side, pose, axes=None, back=Vector((0, 0, 1))):
    axes = axes or bone_axes(arm, side, back)
    for f in FINGERS:
        for i in (1, 2, 3):
            n = f'{f}_0{i}_{side}'; pb = arm.pose.bones[n]
            c, s, t = pose.get(f, [[0, 0, 0]] * 3)[i - 1]
            a, sa, ta = axes[n]
            q = Quaternion(a, math.radians(c)) @ Quaternion(sa, math.radians(s)) @ Quaternion(ta, math.radians(t))
            pb.rotation_mode = 'QUATERNION'; pb.rotation_quaternion = q
    bpy.context.view_layer.update()

def load_all(path):
    """Reads hand_poses.json -> (poses {name: {finger: [[curl,spread,twist] x3]}}, grips {name: {pose,wrist,forward,back}})."""
    d = json.load(open(path)); poses = {}
    for p in d['poses']:
        poses[p['name']] = {f['finger']: [f['angles'][i:i + 3] for i in (0, 3, 6)] for f in p['fingers']}
    return poses, {g['name']: g for g in d.get('grips', [])}

def load_poses(path): return load_all(path)[0]
