import bpy,math,sys
from mathutils import Vector
SIGN=float(sys.argv[-3]); OUTF=sys.argv[-2]; RENDER=sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath="/tmp/arm/out/arm_right_watch.fbx")
arm_objs=[o for o in bpy.data.objects if o.type=='MESH']
bpy.ops.import_scene.gltf(filepath="/tmp/ph/w.gltf")
w=[o for o in bpy.data.objects if o not in arm_objs and o.type=='MESH']
FLIP=float(sys.argv[-4]);R=0.0283; Y0=-0.038; ZC=0.0017   # ring radius, position along the forearm, ring centre height
for o in w:
    me=o.data; me.transform(o.matrix_world); o.parent=None; o.matrix_world=o.matrix_world.Identity(4)
    me=o.data
    for v in me.vertices:
        x,y,z=v.co
        if 'strap_a' in o.name or 'clasp' in o.name: y=0.0162+(y-0.0162)*0.78
        if 'strap_b' in o.name: y=-0.0162+(y+0.0162)*0.76
        th=SIGN*y/R
        r=R+z-0.0
        v.co=Vector((r*math.sin(th), Y0+x*FLIP, ZC+r*math.cos(th)))
    me.update()
    # flip normals handedness fix: mapping is a reflection or not; recalc
    me.flip_normals() if False else None
import bmesh
for o in w:
    bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.recalc_face_normals(bm,faces=bm.faces); bm.to_mesh(o.data); bm.free()
    for p in o.data.polygons: p.use_smooth=True
    o.name='Watch_'+o.name.replace('digital_wrist_watch','').strip('_') if o.name!='digital_wrist_watch' else 'Watch_case'
def empty(name,loc):
    e=bpy.data.objects.new(name,None); e.location=loc; e.empty_display_size=0.005; bpy.context.collection.objects.link(e)
c=Vector((0,Y0,ZC+R+0.0061))
empty('WristPt',(0,0,0)); empty('FingerPt',(0,0.1,0)); empty('BackPt',(0,0,0.1))
empty('FaceCenter',c); empty('FaceUp',c+Vector((0.02,0,0))); empty('FaceOut',c+Vector((0,0,0.02)))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=OUTF,use_selection=True,object_types={'MESH','EMPTY'},mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
if RENDER!='no':
    sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=24; sc.cycles.device='CPU'
    sc.render.resolution_x=640; sc.render.resolution_y=420
    cam=bpy.data.objects.new('cam',bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam)
    cam.location=(0.0,-0.08,0.42); cam.rotation_euler=(0,0,math.radians(-90)); bpy.context.scene.camera=cam   # looking down -Z, arm pointing screen-left? check
    cam.data.lens=60
    lt=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN')); lt.rotation_euler=(math.radians(30),0,math.radians(20)); bpy.context.collection.objects.link(lt); lt.data.energy=3
    sc.world=bpy.data.worlds.new('w'); sc.world.color=(0.5,0.5,0.5)
    # textured watch + skin
    for o in bpy.data.objects:
        if o.type!='MESH': continue
        for m in o.data.materials:
            m.use_nodes=True
    sc.render.filepath=RENDER; bpy.ops.render.render(write_still=True)
