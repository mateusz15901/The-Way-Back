import bpy, bmesh, math, sys
from mathutils import Vector, Matrix, Euler
SRC="/home/user/the-way-back/Assets/_Project/Art/Models/Characters/Jack/Jack.fbx"
OUT="/tmp/arm/out/"

def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=SRC)
    arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
    return arm

def chain(side):
    return {
      'index':[f'index_0{i}_{side}' for i in (1,2,3)],'middle':[f'middle_0{i}_{side}' for i in (1,2,3)],
      'ring':[f'ring_0{i}_{side}' for i in (1,2,3)],'pinky':[f'pinky_0{i}_{side}' for i in (1,2,3)],
      'thumb':[f'thumb_0{i}_{side}' for i in (1,2,3)]}

def build(side, pose, outname):
    arm=load()
    s=side
    lower=arm.data.bones[f'lowerarm_{s}']; hand=arm.data.bones[f'hand_{s}']
    wrist=arm.matrix_world@hand.head_local
    f=(arm.matrix_world@hand.head_local-arm.matrix_world@lower.head_local).normalized()
    inward=Vector((1,0,0)) if s=='r' else Vector((-1,0,0))
    palm=(inward-f*inward.dot(f)).normalized()
    # finger curl
    curl={'relaxed':{'index':(18,22,14),'middle':(22,26,16),'ring':(26,28,16),'pinky':(30,30,16),'thumb':(8,10,6)},
          'hold':{'index':(8,10,6),'middle':(10,12,6),'ring':(14,14,8),'pinky':(18,16,8),'thumb':(0,0,0)},
          'flat':{k:(0,0,0) for k in ('index','middle','ring','pinky','thumb')}}[pose]
    bpy.context.view_layer.objects.active=arm
    bpy.ops.object.mode_set(mode='POSE')
    for finger,names in chain(s).items():
        for bn,ang in zip(names,curl[finger]):
            pb=arm.pose.bones[bn]
            best=None
            for ax in range(3):
                for sign in (1,-1):
                    pb.rotation_mode='XYZ'; e=[0,0,0]; e[ax]=sign*math.radians(30); pb.rotation_euler=Euler(e)
                    bpy.context.view_layer.update()
                    tail=arm.matrix_world@pb.tail; head=arm.matrix_world@pb.head
                    score=(tail-head).dot(palm)
                    if best is None or score>best[0]: best=(score,ax,sign)
            e=[0,0,0]; e[best[1]]=best[2]*math.radians(ang); pb.rotation_euler=Euler(e)
    bpy.context.view_layer.update()
    bpy.ops.object.mode_set(mode='OBJECT')
    dg=bpy.context.evaluated_depsgraph_get()
    keep_names={f'lowerarm_{s}',f'hand_{s}'}|{n for v in chain(s).values() for n in v}
    # rotation: forearm -> +Y, back of hand -> +Z
    u=-palm; x=f.cross(u).normalized()
    R=Matrix((x,f,u)).to_4x4()   # rows
    T=Matrix.Translation(-wrist)
    M=R@T
    outs=[]
    for o in list(bpy.data.objects):
        if o.type!='MESH' or o.name not in ('Jack_Body','Jack_male_casualsuit06'): continue
        ev=o.evaluated_get(dg)
        me=bpy.data.meshes.new_from_object(ev)
        ob=bpy.data.objects.new('Skin' if o.name=='Jack_Body' else 'Sleeve',me)
        bpy.context.collection.objects.link(ob)
        ob.data.transform(o.matrix_world)
        # selection from vertex groups of the ORIGINAL
        gnames={g.index:g.name for g in o.vertex_groups}
        sel=[]
        for v in o.data.vertices:
            w=sum(g.weight for g in v.groups if gnames.get(g.group) in keep_names)
            tot=sum(g.weight for g in v.groups) or 1
            sel.append(w/tot>=0.5)
        bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
        kill=[bm.verts[i] for i,k in enumerate(sel) if not k]
        bmesh.ops.delete(bm,geom=kill,context='VERTS')
        bm.to_mesh(me); bm.free()
        ob.data.transform(M)
        for mat in o.data.materials: ob.data.materials.append(mat)
        outs.append(ob)
    for o in list(bpy.data.objects):
        if o not in outs: bpy.data.objects.remove(o,do_unlink=True)
    for o in outs:
        for p in o.data.polygons: p.use_smooth=True
    for n,loc in (('WristPt',(0,0,0)),('FingerPt',(0,0.1,0)),('BackPt',(0,0,0.1))):
        e=bpy.data.objects.new(n,None); e.location=loc; bpy.context.collection.objects.link(e); outs.append(e)
    bpy.ops.object.select_all(action='DESELECT')
    for o in outs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=OUT+outname,use_selection=True,object_types={'MESH','EMPTY'},mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
    return
    # preview render
    cam=bpy.data.objects.new('cam',bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam)
    cam.location=(0.25,-0.45,0.35); cam.rotation_euler=(math.radians(70),0,math.radians(30)); bpy.context.scene.camera=cam
    lt=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN')); lt.rotation_euler=(math.radians(50),0,math.radians(30)); bpy.context.collection.objects.link(lt)
    lt.data.energy=4
    sc=bpy.context.scene; sc.render.engine='BLENDER_EEVEE'; sc.render.resolution_x=640; sc.render.resolution_y=480
    sc.render.filepath=OUT+outname.replace('.fbx','.png'); bpy.ops.render.render(write_still=True)
    print("VERTS",[len(o.data.vertices) for o in outs])

import os; os.makedirs(OUT,exist_ok=True)
build(sys.argv[-3],sys.argv[-2],sys.argv[-1])
