"""Re-exports the yellow Poly Haven (CC0) torch used in the cellar as the held flashlight, with marker empties so Unity places it by anchors.
Run: python build_torch.py <out.fbx>   (needs `pip install bpy`).  Blender coords: the torch's long axis is Y, the lens glass is at -Y.
Markers: LensPt (centre of the lens), GripPt (middle of the handle, where the palm goes), UpPt (above the grip, +Z) and
         SideOut (towards the +X side where the hanging loop is)."""
import bpy, sys, os
SRC = os.environ.get("TORCH_FBX", "/home/user/The-Way-Back/Assets/Game/Shared/Art/ThirdParty/PolyHaven/Props/small_plastic_torch/small_plastic_torch.fbx")
OUT = sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
mesh = [o for o in bpy.data.objects if o.type == 'MESH'][0]
mesh.name = 'Torch'
objs = [mesh]
for n, loc in (('LensPt', (0, -0.112, 0)), ('GripPt', (0, -0.04, 0)), ('UpPt', (0, -0.04, 0.1)), ('SideOut', (0.1, -0.04, 0))):
    e = bpy.data.objects.new(n, None); bpy.context.collection.objects.link(e); e.location = loc; objs.append(e)
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH', 'EMPTY'}, mesh_smooth_type='FACE',
    add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y', bake_space_transform=False)
print('EXPORTED', OUT)
