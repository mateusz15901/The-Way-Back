"""Renders the watch hand as WristWatch.cs places it. python watch_preview.py <hand_poses.json> <pose> <arm_right_watch.fbx> <out_prefix>"""
import bpy, math, sys, os, json
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import handpose
from mathutils import Vector, Matrix
poses = handpose.load_poses(sys.argv[1]); pose = sys.argv[2]; fbx = sys.argv[3]; out = sys.argv[4]
bpy.ops.wm.read_factory_settings(use_empty=True)
def P(u): return Vector((u[0], u[2], u[1]))
def frame(f, u):
    e1 = f.normalized(); e2 = (u - e1 * u.dot(e1)).normalized(); return Matrix((e1, e2, e1.cross(e2))).transposed()
before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=fbx)
objs = [o for o in bpy.data.objects if o not in before]
m = bpy.data.objects.new('mount', None); bpy.context.collection.objects.link(m)
for o in objs:
    if o.parent is None: o.parent = m
bpy.context.view_layer.update()
arm = [o for o in objs if o.type == 'ARMATURE'][0]
handpose.apply_pose(arm, 'r', poses[pose])
def anchor(n): return [o for o in objs if o.name.split('.')[0] == n][0].matrix_world.translation.copy()
c = anchor('WristPt'); f0 = anchor('FingerPt') - c; u0 = anchor('BackPt') - c
wrist = P((-0.015, -0.06, 0.31)); fwd = P((-0.85, 0.38, 0.37)); up = P((0.1, 0.35, -0.93))
R = (frame(fwd, up) @ frame(f0, u0).inverted()).to_4x4()
m.matrix_world = Matrix.Translation(wrist) @ R @ Matrix.Translation(-c)
mats = {}
def mat(n, col):
    k = bpy.data.materials.new(n); k.use_nodes = True; k.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = col; return k
sk = mat('s', (0.8, 0.6, 0.5, 1))
for o in objs:
    if o.type == 'MESH' and o.name.startswith('Skin'): o.data.materials.clear(); o.data.materials.append(sk)
sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.device = 'CPU'
sc.render.resolution_x = 640; sc.render.resolution_y = 360
sc.world = bpy.data.worlds.new('w'); sc.world.color = (0.35, 0.35, 0.35)
lt = bpy.data.objects.new('l', bpy.data.lights.new('l', 'SUN')); lt.rotation_euler = (math.radians(60), 0, math.radians(20)); bpy.context.collection.objects.link(lt); lt.data.energy = 3
def shot(name, loc, target, fov):
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam)
    cam.location = loc; d = Vector(target) - Vector(loc); cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    cam.data.sensor_fit = 'VERTICAL'; cam.data.angle_y = math.radians(fov); sc.camera = cam
    sc.render.filepath = f'{out}_{name}.png'; bpy.ops.render.render(write_still=True)
shot('game', (0, 0, 0), (0, 1, 0), 60)
hc = wrist + fwd.normalized() * 0.08
shot('close', (0, 0, 0), hc, 30)
shot('above', hc + Vector((0, 0, 0.5)), hc, 30)
shot('side', hc + Vector((0.5, 0.0, 0.0)), hc, 30)
