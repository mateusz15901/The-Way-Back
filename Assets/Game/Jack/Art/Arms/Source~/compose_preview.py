"""Renders the book + arms exactly as the game places them (same maths as ArmAssets.PlaceArm / RecipeBookView), from the player's camera and from other angles.
python compose_preview.py <hand_poses.json> <out_prefix> [rig_l.fbx rig_r.fbx open_book.fbx]    (needs `pip install bpy`)"""
import bpy, math, sys, json, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import handpose
from mathutils import Vector, Matrix
POSES, GRIPS = handpose.load_all(sys.argv[1]); out = sys.argv[2]
arms = {'l': sys.argv[3], 'r': sys.argv[4]} if len(sys.argv) > 5 else {'l': '/tmp/arm/out/rig_l.fbx', 'r': '/tmp/arm/out/rig_r.fbx'}
bookf = sys.argv[5] if len(sys.argv) > 5 else '/home/user/the-way-back/Assets/Game/Jack/Resources/TheWayOut/Arms/open_book.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
def P(u): return Vector((u[0], u[2], u[1]))            # Unity camera space (x right, y up, z forward) -> Blender (x right, y forward, z up)
SHOWN = P((0, -0.01, 0.43)); OUT = P((0, 0.5, -0.87)); UP = P((0, 0.87, 0.5)); X = Vector((1, 0, 0))
def frame(f, u):
    e1 = f.normalized(); e2 = (u - e1 * u.dot(e1)).normalized(); return Matrix((e1, e2, e1.cross(e2))).transposed()
def mount_import(path):
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    m = bpy.data.objects.new('mount', None); bpy.context.collection.objects.link(m)
    for o in new:
        if o.parent is None: o.parent = m; o.matrix_parent_inverse = Matrix.Identity(4)
    bpy.context.view_layer.update()
    return m, new
def anchor(objs, name): return [o for o in objs if o.name.split('.')[0] == name][0].matrix_world.translation.copy()
def place(m, objs, a_f, a_u, pos, fwd, up):
    m.matrix_world = Matrix.Identity(4); bpy.context.view_layer.update()
    c = anchor(objs, a_f[0]); f0 = anchor(objs, a_f[1]) - c; u0 = anchor(objs, a_u) - c
    R = (frame(fwd, up) @ frame(f0, u0).inverted()).to_4x4()
    m.matrix_world = Matrix.Translation(pos) @ R @ Matrix.Translation(-c)
# book: spine (+y model) -> BookUp, page normal -> BookOut
bm, bobjs = mount_import(bookf)
c = anchor(bobjs, 'PageCenter'); u0 = anchor(bobjs, 'PageUp') - c; o0 = anchor(bobjs, 'PageOut') - c
Rb = (frame(UP, OUT) @ frame(u0, o0).inverted()).to_4x4(); bm.matrix_world = Matrix.Translation(SHOWN) @ Rb @ Matrix.Translation(-c)
bpy.context.view_layer.update()
def rel(v): return X * v[0] + UP * v[1] + OUT * v[2]
for side in ('l', 'r'):
    g = GRIPS['book_left' if side == 'l' else 'book_right']
    m, objs = mount_import(arms[side]); arm = [o for o in objs if o.type == 'ARMATURE'][0]
    handpose.apply_pose(arm, side, POSES[g['pose']])
    place(m, objs, ('WristPt', 'FingerPt'), 'BackPt', SHOWN + rel(g['wrist']), rel(g['forward']), rel(g['back']))
    bpy.context.view_layer.update()
mat = bpy.data.materials.new('sk'); mat.use_nodes = True; mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.8, 0.6, 0.5, 1)
mb = bpy.data.materials.new('bk'); mb.use_nodes = True; mb.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.1, 0.3, 0.3, 1)
mp = bpy.data.materials.new('pg'); mp.use_nodes = True; mp.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.9, 0.88, 0.8, 1)
for o in bpy.data.objects:
    if o.type == 'MESH':
        o.data.materials.clear(); o.data.materials.append(mat if o.name.startswith('Skin') else (mp if o.name.startswith('Pages') else mb))
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.device = 'CPU'
sc.render.resolution_x = 640; sc.render.resolution_y = 360
sc.world = bpy.data.worlds.new('w'); sc.world.color = (0.35, 0.35, 0.35)
lt = bpy.data.objects.new('l', bpy.data.lights.new('l', 'SUN')); lt.rotation_euler = (math.radians(60), 0, math.radians(20)); bpy.context.collection.objects.link(lt); lt.data.energy = 3
def shot(name, loc, target, fov=None, res=None):
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam)
    cam.location = loc; d = Vector(target) - Vector(loc); cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    cam.data.sensor_fit = 'VERTICAL'; cam.data.angle_y = math.radians(fov or 60); sc.camera = cam
    sc.render.filepath = f'{out}_{name}.png'; bpy.ops.render.render(write_still=True)
shot('game', (0, 0, 0), (0, 1, 0), 60)
ctr = SHOWN + rel((0, -0.05, 0))
shot('front', ctr + OUT * 0.55, ctr, 40)
shot('back', ctr - OUT * 0.55, ctr, 40)
shot('side', ctr - X * 0.6 + UP * 0.0, ctr, 30)
gl = GRIPS['book_left']; hc = SHOWN + rel(Vector(gl['wrist']) + Vector(gl['forward']).normalized() * 0.08)
shot('cornerfront', hc + OUT * 0.4 + UP * -0.1, hc, 22)
shot('cornerback', hc - OUT * 0.4, hc, 22)
shot('cornerbottom', hc - UP * 0.4 + OUT * 0.05, hc, 22)
shot('cornerside', hc - X * 0.4, hc, 22)
