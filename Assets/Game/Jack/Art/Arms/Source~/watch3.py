import bpy,bmesh,math,sys
from mathutils import Vector
OUTF=sys.argv[-2]; RENDER=sys.argv[-1]
bpy.ops.wm.read_factory_settings(use_empty=True)
import os
bpy.ops.import_scene.fbx(filepath=os.environ.get("RIG_FBX","/tmp/arm/out/rig_r.fbx"))   # the rigged right arm from build_rigged_arms.py
keep=list(bpy.data.objects)
R=0.0283; Y0=-0.038; ZC=0.0017
L=0.022; ZB=0.0185; ZT=0.0345      # case half length (lateral), underside and top above the wrist axis
def mat(n,col,met,rough):
    m=bpy.data.materials.new(n); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value=col; b.inputs['Metallic'].default_value=met; b.inputs['Roughness'].default_value=rough
    return m
M={'body':mat('Watch_body',(0.55,0.56,0.58,1),0.9,0.3),'screen':mat('Watch_screen',(0.01,0.01,0.012,1),0.0,0.05),
   'strap':mat('Watch_strap',(0.05,0.05,0.055,1),0.0,0.6),'crown':mat('Watch_crown',(0.3,0.3,0.32,1),0.9,0.35)}
def obj(name,bm,m):
    me=bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth=True
    me.materials.append(M[m]); o=bpy.data.objects.new(name,me); bpy.context.collection.objects.link(o); return o
def box(cx,cy,cz,sx,sy,sz,bevel=0.0,seg=3):
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1.0)
    bmesh.ops.scale(bm,vec=(sx,sy,sz),verts=bm.verts); bmesh.ops.translate(bm,vec=(cx,cy,cz),verts=bm.verts)
    if bevel>0: bmesh.ops.bevel(bm,geom=list(bm.verts)+list(bm.edges)+list(bm.faces),offset=bevel,segments=seg,profile=0.6,affect='EDGES')
    return bm
# case (lateral x = 12/6 axis, arm axis y), rounded
objs=[obj('Watch_body',box(0,Y0,ZC+(ZB+ZT)/2,2*L,0.038,ZT-ZB,bevel=0.005),'body')]
objs.append(obj('Watch_screen',box(0,Y0,ZC+ZT+0.0002,0.040,0.0335,0.0006,bevel=0.0004,seg=2),'screen'))
# crown on the elbow side (-y), a small cylinder
bm=bmesh.new(); bmesh.ops.create_cone(bm,cap_ends=True,segments=16,radius1=0.0035,radius2=0.0035,depth=0.005)
bmesh.ops.rotate(bm,verts=bm.verts,cent=(0,0,0),matrix=__import__('mathutils').Matrix.Rotation(math.radians(90),3,'X'))
bmesh.ops.translate(bm,vec=(0.006,Y0-0.019-0.0023,ZC+ZB+0.011),verts=bm.verts)
objs.append(obj('Watch_crown',bm,'crown'))
# straps, bent round the wrist
th0=math.asin(L/R)
def strap(name,sign,length,extra_r):
    bm=bmesh.new(); N=48; W=0.024; T=0.0013
    rows=[]
    for i in range(N+1):
        s=length*i/N
        ring=[]
        for (w,t) in ((-W/2,-T),(W/2,-T),(W/2,T),(-W/2,T)):
            th=sign*(th0+s/R); r=R+t+extra_r
            ring.append(bm.verts.new((r*math.sin(th),Y0+w,ZC+r*math.cos(th))))
        rows.append(ring)
    for i in range(N):
        a,b=rows[i],rows[i+1]
        for k in range(4):
            bm.faces.new((a[k],a[(k+1)%4],b[(k+1)%4],b[k]))
    bm.faces.new(rows[0]); bm.faces.new(rows[-1][::-1])
    bmesh.ops.recalc_face_normals(bm,faces=bm.faces)
    return obj(name,bm,'strap')
objs.append(strap('Watch_strapA',1,0.060,0.0))
objs.append(strap('Watch_strapB',-1,0.0725,0.0))
def empty(name,loc):
    e=bpy.data.objects.new(name,None); e.location=loc; e.empty_display_size=0.005; bpy.context.collection.objects.link(e); objs.append(e)
c=Vector((0,Y0,ZC+ZT+0.0006))
empty('FaceCenter',c); empty('FaceUp',c+Vector((0.02,0,0))); empty('FaceOut',c+Vector((0,0,0.02)))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath=OUTF,use_selection=True,object_types={'ARMATURE','MESH','EMPTY'},use_armature_deform_only=True,mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
if RENDER!='no':
    sc=bpy.context.scene; sc.render.engine='CYCLES'; sc.cycles.samples=32; sc.cycles.device='CPU'
    sc.render.resolution_x=720; sc.render.resolution_y=480
    cam=bpy.data.objects.new('cam',bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam)
    cam.location=(0.0,-0.04,0.30); cam.rotation_euler=(0,0,math.radians(-90)); bpy.context.scene.camera=cam; cam.data.lens=70
    lt=bpy.data.objects.new('l',bpy.data.lights.new('l','SUN')); lt.rotation_euler=(math.radians(35),0,math.radians(20)); bpy.context.collection.objects.link(lt); lt.data.energy=3
    sc.world=bpy.data.worlds.new('w'); sc.world.color=(0.4,0.4,0.4)
    for o in bpy.data.objects:
        if o.type=='MESH' and o.name in ('Skin','Sleeve'):
            m=bpy.data.materials.new('sk'); m.use_nodes=True; m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(0.75,0.55,0.45,1)
            o.data.materials.clear(); o.data.materials.append(m)
    sc.render.filepath=RENDER; bpy.ops.render.render(write_still=True)
