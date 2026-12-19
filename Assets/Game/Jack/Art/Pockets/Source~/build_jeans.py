"""Cut Jack's jeans (hips to mid-calf) out of Jack.fbx for the pocket view and export a static FBX with marker empties.
Run: python build_jeans.py <out.fbx>      (needs `pip install bpy`; do NOT name any script inspect.py)
The suit mesh is one mesh holding the T-shirt and the jeans; the jeans live in the lower half of its UV sheet (v < 0.55),
so faces are selected by UV, not by height. Markers (Blender coordinates, character faces -Y, left is +X):
  Origin   centre of the pelvis        UpPt    straight above it      FrontPt   straight in front of it
  MouthR / MouthL   the front pocket openings, read off the texture's pocket stitching (see probe notes in the PR)."""
import bpy, bmesh, sys, os
from mathutils import Vector
SRC = os.environ.get("JACK_FBX", "/home/user/The-Way-Back/Assets/_Project/Art/Models/Characters/Jack/Jack.fbx")
OUT = sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
suit = bpy.data.objects['Jack_male_casualsuit06']
shoes = bpy.data.objects['Jack_shoes06']
mw = suit.matrix_world.copy(); shoes_mw = shoes.matrix_world.copy()
for o in list(bpy.data.objects):
    if o is not suit and o is not shoes: bpy.data.objects.remove(o, do_unlink=True)
shoes.parent = None
for m in list(shoes.modifiers): shoes.modifiers.remove(m)
for g in list(shoes.vertex_groups): shoes.vertex_groups.remove(g)
shoes.data.transform(shoes_mw); shoes.matrix_world = __import__('mathutils').Matrix.Identity(4); shoes.name = 'Shoes'
suit.parent = None
suit.data.transform(mw)          # bake the parent chain (armature rotation/scale) into the mesh: world coordinates, metres
suit.matrix_world = __import__('mathutils').Matrix.Identity(4)
for m in list(suit.modifiers): suit.modifiers.remove(m)
for g in list(suit.vertex_groups): suit.vertex_groups.remove(g)
bm = bmesh.new(); bm.from_mesh(suit.data); bm.faces.ensure_lookup_table()
uv = bm.loops.layers.uv.active
kill = []
for f in bm.faces:
    v = sum(l[uv].uv.y for l in f.loops) / len(f.loops)
    zmax = max(vt.co.z for vt in f.verts)
    if v >= 0.55: kill.append(f)   # whole jeans down to the ankle, so the legs reach the floor
bmesh.ops.delete(bm, geom=kill, context='FACES')
bm.to_mesh(suit.data); bm.free()
for p in suit.data.polygons: p.use_smooth = True
suit.name = 'Jeans'
print('faces kept', len(suit.data.polygons))
objs = [suit, shoes]
for n, loc in (('Origin', (0, 0, 0.95)), ('UpPt', (0, 0, 1.05)), ('FrontPt', (0, -0.1, 0.95)),
               ('MouthR', (-0.122, -0.098, 0.937)), ('MouthL', (0.110, -0.117, 0.927))):
    e = bpy.data.objects.new(n, None); bpy.context.collection.objects.link(e); e.location = loc; objs.append(e)
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'MESH', 'EMPTY'},
    mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, axis_forward='-Z', axis_up='Y', bake_space_transform=False)
print('EXPORTED', OUT)
