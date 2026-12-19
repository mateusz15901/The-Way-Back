"""Cut Jack's forearm + hand (skinned, with every finger bone) out of Jack.fbx and export it as a rigged FBX.
Run: python build_rigged_arms.py <l|r> <out.fbx>     (needs `pip install bpy`)
The mesh is left in the model's rest pose; the grip / relaxed poses are applied at runtime from hand_poses.json
(see Scripts/Survival/HandRig.cs and Source~/preview_pose.py, which uses the same maths).
Forearm -> +Y, back of hand -> +Z, wrist at the origin (same frame the old static arms used)."""
import bpy, bmesh, math, sys, os
from mathutils import Vector, Matrix
SRC = os.environ.get("JACK_FBX", "/home/user/the-way-back/Assets/_Project/Art/Models/Characters/Jack/Jack.fbx")

def chain(s):
    return {f: [f'{f}_0{i}_{s}' for i in (1, 2, 3)] for f in ('index', 'middle', 'ring', 'pinky', 'thumb')}

def build(s, out):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC)
    arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
    keep = {f'lowerarm_{s}', f'hand_{s}'} | {n for v in chain(s).values() for n in v}
    lower = arm.data.bones[f'lowerarm_{s}']; hand = arm.data.bones[f'hand_{s}']
    wrist = arm.matrix_world @ hand.head_local
    f = (wrist - arm.matrix_world @ lower.head_local).normalized()
    inward = Vector((1, 0, 0)) if s == 'r' else Vector((-1, 0, 0))
    palm = (inward - f * inward.dot(f)).normalized()
    u = -palm; x = f.cross(u).normalized()
    M = Matrix((x, f, u)).to_4x4() @ Matrix.Translation(-wrist)
    # 1. meshes: keep Skin + Sleeve, cut to the forearm/hand vertices, keep weights
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and o.name not in ('Jack_Body', 'Jack_male_casualsuit06'):
            bpy.data.objects.remove(o, do_unlink=True)
    meshes = []
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        if o.name != 'Jack_Body': bpy.data.objects.remove(o, do_unlink=True); continue   # the T-shirt sleeve stops above the elbow
        gn = {g.index: g.name for g in o.vertex_groups}
        sel = []
        for v in o.data.vertices:
            w = sum(g.weight for g in v.groups if gn.get(g.group) in keep)
            tot = sum(g.weight for g in v.groups) or 1
            sel.append(w / tot >= 0.5)
        bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.verts[i] for i, k in enumerate(sel) if not k], context='VERTS')
        bm.to_mesh(o.data); bm.free()
        for g in list(o.vertex_groups):
            if g.name not in keep: o.vertex_groups.remove(g)
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL', lock_active=False)
        o.name = 'Skin'
        for p in o.data.polygons: p.use_smooth = True
        meshes.append(o)
    # 2. armature: drop every bone we do not keep
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode='EDIT')
    for b in [b for b in arm.data.edit_bones if b.name not in keep]: arm.data.edit_bones.remove(b)
    bpy.ops.object.mode_set(mode='OBJECT')
    arm.name = 'Rig'
    arm.matrix_world = M @ arm.matrix_world
    bpy.context.view_layer.update()
    # 3. markers (children of the rig so they share its frame)
    objs = [arm] + meshes
    for n, loc in (('WristPt', (0, 0, 0)), ('FingerPt', (0, 0.1, 0)), ('BackPt', (0, 0, 0.1))):
        e = bpy.data.objects.new(n, None); bpy.context.collection.objects.link(e)
        e.parent = arm; e.matrix_parent_inverse = arm.matrix_world.inverted(); e.location = loc
        e.matrix_world = Matrix.Translation(loc); objs.append(e)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'ARMATURE', 'MESH', 'EMPTY'},
        mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y',
        bake_space_transform=False, use_armature_deform_only=True)
    print("EXPORTED", out, [len(o.data.vertices) for o in meshes])

build(sys.argv[-2], sys.argv[-1])
