import bpy,bmesh,math
from mathutils import Vector
bpy.ops.wm.read_factory_settings(use_empty=True)
W=0.19; D=0.27; H0=0.016; DOME=0.006; CT=0.004
mats={n:bpy.data.materials.new(n) for n in ('Cover','Paper')}
def mk(name,verts_fn,mat_for_face):
    pass
def block(side):
    bm=bmesh.new()
    bmesh.ops.create_cube(bm,size=1.0)
    bmesh.ops.scale(bm,vec=(W,D,1.0),verts=bm.verts)
    bmesh.ops.translate(bm,vec=(side*W/2+side*0.002,0,0.5),verts=bm.verts)
    bmesh.ops.subdivide_edges(bm,edges=[e for e in bm.edges if abs(e.verts[0].co.x-e.verts[1].co.x)>0.1],cuts=15,use_grid_fill=True)
    for v in bm.verts:
        t=min(1.0,abs(v.co.x)/W)
        if v.co.z>0.4: v.co.z=CT+H0+DOME*(1-t)**2
        else: v.co.z=CT
    # slight rounding of the outer page edge
    me=bpy.data.meshes.new('Pages'+str(side)); bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth=False
    me.materials.append(mats['Paper'])
    o=bpy.data.objects.new('Pages'+('L' if side<0 else 'R'),me); bpy.context.collection.objects.link(o); return o
def cover(side):
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1.0)
    bmesh.ops.scale(bm,vec=(W+0.012,D+0.012,CT),verts=bm.verts)
    bmesh.ops.translate(bm,vec=(side*((W+0.012)/2),0,CT/2),verts=bm.verts)
    me=bpy.data.meshes.new('Cover'); bm.to_mesh(me); bm.free(); me.materials.append(mats['Cover'])
    o=bpy.data.objects.new('Cover'+('L' if side<0 else 'R'),me); bpy.context.collection.objects.link(o); return o
def spine():
    bm=bmesh.new(); bmesh.ops.create_cube(bm,size=1.0)
    bmesh.ops.scale(bm,vec=(0.012,D+0.012,H0+DOME+CT+0.002),verts=bm.verts)
    bmesh.ops.translate(bm,vec=(0,0,(H0+DOME+CT+0.002)/2-0.001),verts=bm.verts)
    me=bpy.data.meshes.new('Spine'); bm.to_mesh(me); bm.free(); me.materials.append(mats['Cover'])
    o=bpy.data.objects.new('Spine',me); bpy.context.collection.objects.link(o); return o
objs=[block(-1),block(1),cover(-1),cover(1),spine()]
# UVs: project by cube, scaled to metres so leather tiles ~ per 0.2 m
for o in objs:
    bpy.context.view_layer.objects.active=o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.cube_project(cube_size=0.3); bpy.ops.object.mode_set(mode='OBJECT')
def empty(n,loc):
    e=bpy.data.objects.new(n,None); e.location=loc; bpy.context.collection.objects.link(e); objs.append(e)
ztop=CT+H0+DOME+0.0006
empty('PageCenter',(0,0,ztop)); empty('PageRight',(0.1,0,ztop)); empty('PageUp',(0,0.1,ztop)); empty('PageOut',(0,0,ztop+0.1))
bpy.ops.object.select_all(action='DESELECT')
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath='/tmp/arm/out/open_book.fbx',use_selection=True,object_types={'MESH','EMPTY'},mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,axis_forward='-Z',axis_up='Y')
