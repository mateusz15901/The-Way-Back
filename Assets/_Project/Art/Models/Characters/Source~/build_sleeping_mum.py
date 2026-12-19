"""
Builds Blake and Jack's mum, asleep on her side under a blanket, for the living room in 02_NewsCrash.

She is made from the DetectiveMoreno model (MPFB2 / MakeHuman, CC0: a middle-aged, light-skinned woman) so that no
MPFB install is needed to rebuild her. Needs only Blender (or the `bpy` pip package):

  blender --background --python build_sleeping_mum.py

What it does:
  1. imports DetectiveMoreno.fbx, drops the police accessories and the shoes;
  2. recolours the suit texture into a soft grey knit top and greys the hair a little (new PNGs, the originals stay);
  3. poses the rig lying on her left side, knees drawn up, arms folded in front (the pose is baked into the meshes);
  4. drapes a wool throw over her from shoulders to feet (a grid shrink-wrapped onto her body);
  5. exports Characters/MumAsleep/MumAsleep.fbx + Textures/. Y up, 1 unit = 1 m, lying along Unity X with her head at -X,
     facing +Z, resting on y = 0, centred on x = 0, z = 0. Objects named "MumAsleep_Blanket" (breathes in Unity),
     "MumAsleep_Body", hair, brows, lashes, eyes and the top.

Pass --preview <folder> after "--" to also render a few preview images (slow on CPU).
"""
import bpy, bmesh, os, sys, math, shutil
import numpy as np
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(HERE)
SRC_FBX = os.path.join(ROOT, "DetectiveMoreno", "DetectiveMoreno.fbx")
SRC_TEX = os.path.join(ROOT, "DetectiveMoreno", "Textures")
OUT = os.path.join(ROOT, "MumAsleep")
NAME = "MumAsleep"
PREVIEW = None
if "--preview" in sys.argv:
    PREVIEW = sys.argv[sys.argv.index("--preview") + 1]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC_FBX)
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH']


# ----------------------------------------------------------------------------- 1. drop accessories, shoes
for o in list(meshes):
    if "_Acc_" in o.name or "shoes" in o.name:
        bpy.data.objects.remove(o, do_unlink=True)
        meshes.remove(o)


# ----------------------------------------------------------------------------- 2. recolour
def load_pixels(path):
    img = bpy.data.images.load(path, check_existing=False)
    n = len(img.pixels)
    arr = np.empty(n, dtype=np.float32)
    img.pixels.foreach_get(arr)
    return img, arr.reshape(-1, 4)


def save_recolour(src_name, dst_name, fn, size=None):
    img, px = load_pixels(os.path.join(SRC_TEX, src_name))
    if size:                                   # plain colour + grain: no need for the source's resolution
        px = np.ones((size * size, 4), dtype=np.float32)
        w = h = size
    else:
        w, h = img.size
    px = fn(px.copy())
    out = bpy.data.images.new(dst_name, w, h, alpha=True)
    out.pixels.foreach_set(px.reshape(-1))
    os.makedirs(os.path.join(OUT, "Textures"), exist_ok=True)
    out.filepath_raw = os.path.join(OUT, "Textures", dst_name)
    out.file_format = 'PNG'
    out.save()
    bpy.data.images.remove(img)
    return out


def knit_top(px):
    # The suit texture is pinstriped and dark; replace it with a plain soft grey-blue knit (fine random grain only).
    rng = np.random.default_rng(7)
    grain = 0.93 + 0.14 * rng.random(px.shape[0], dtype=np.float32)[:, None]
    px[:, :3] = np.array([0.42, 0.47, 0.53], dtype=np.float32) * grain
    return px


def greying_hair(px):
    lum = (px[:, 0] * 0.3 + px[:, 1] * 0.59 + px[:, 2] * 0.11)[:, None]
    grey = lum * np.array([0.95, 0.93, 0.9], dtype=np.float32) * 1.1
    px[:, :3] = px[:, :3] * 0.7 + grey * 0.3                       # brown with grey through it
    return px


top_tex = save_recolour("female_elegantsuit01_diffuse.png", NAME + "_top_diffuse.png", knit_top, size=1024)
hair_tex = save_recolour("bob01_diffuse.png", NAME + "_hair_diffuse.png", greying_hair)
for o in meshes:
    for m in o.data.materials:
        if m is None or not m.use_nodes:
            continue
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                if n.image.name.startswith("female_elegantsuit01_diffuse"):
                    n.image = top_tex
                elif n.image.name.startswith("bob01_diffuse"):
                    n.image = hair_tex


# ----------------------------------------------------------------------------- 3. pose (armature space, Z up, faces -Y)
def rot(bone, axis, degrees):
    """Rotates a pose bone about its head, axis given in armature space."""
    pb = rig.pose.bones[bone]
    m = pb.matrix.copy()
    head = m.translation.copy()
    r = Matrix.Rotation(math.radians(degrees), 4, Vector(axis))
    pb.matrix = Matrix.Translation(head) @ r @ Matrix.Translation(-head) @ m
    bpy.context.view_layer.update()


X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
# Hips and knees: thighs forward (-Y), calves back.
for s in ("l", "r"):
    rot(f"thigh_{s}", X, -75 if s == "l" else -68)
    rot(f"calf_{s}", X, 95 if s == "l" else 88)
    rot(f"foot_{s}", X, -25)
# Spine curls forward a little, head tucked.
for b, d in (("spine_01", 9), ("spine_02", 9), ("spine_03", 7), ("neck_01", 0)):
    rot(b, X, d)
# Arms folded in front of the chest, hands near the chin.
rot("upperarm_l", X, -45); rot("upperarm_l", Y, 38)
rot("lowerarm_l", X, -120); rot("lowerarm_l", Y, -40)
rot("upperarm_r", X, -50); rot("upperarm_r", Y, -38)
rot("lowerarm_r", X, -125); rot("lowerarm_r", Y, 40)

# Lie down on her left side, head toward +X in Blender (= -X in Unity).
if "--nolie" not in sys.argv:
    rig.rotation_euler = (0.0, math.radians(90), 0.0)
bpy.context.view_layer.update()

# Bake the pose into static meshes.
dg = bpy.context.evaluated_depsgraph_get()
baked = []
for o in meshes:
    ev = o.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(ev)
    me.transform(o.matrix_world)
    new = bpy.data.objects.new(o.name.replace("DetectiveMoreno", NAME), me)
    bpy.context.scene.collection.objects.link(new)
    new.data.name = new.name
    baked.append(new)
for o in meshes:
    bpy.data.objects.remove(o, do_unlink=True)
bpy.data.objects.remove(rig, do_unlink=True)
for o in baked:
    for vg in list(o.vertex_groups):
        o.vertex_groups.remove(vg)

# Rest her on y... on z = 0 (Blender), centred.
allv = [o.matrix_world @ v.co for o in baked for v in o.data.vertices]
mn = Vector((min(v.x for v in allv), min(v.y for v in allv), min(v.z for v in allv)))
mx = Vector((max(v.x for v in allv), max(v.y for v in allv), max(v.z for v in allv)))
shift = Vector((-(mn.x + mx.x) / 2, -(mn.y + mx.y) / 2, -mn.z))
for o in baked:
    o.data.transform(Matrix.Translation(shift))
print("body size", mx - mn)
head = next((o for o in baked if "_bob01" in o.name or "hair" in o.name.lower()), None)
body = next(o for o in baked if o.name.endswith("_Body"))


# ----------------------------------------------------------------------------- 4. blanket
def make_blanket():
    # Target: body + a ground plane at z = 0 (the sofa seat), so the throw falls onto whichever is hit first.
    tgt_bm = bmesh.new()
    for o in baked:
        if o.name.endswith(("_Body",)) or "female" in o.name:
            tgt_bm.from_mesh(o.data)
    bmesh.ops.create_grid(tgt_bm, x_segments=2, y_segments=2, size=2.0)  # lies at z = 0
    tgt_me = bpy.data.meshes.new("blanket_target")
    tgt_bm.to_mesh(tgt_me); tgt_bm.free()
    tgt = bpy.data.objects.new("blanket_target", tgt_me)
    bpy.context.scene.collection.objects.link(tgt)

    # Throw spans from her shoulders to past her feet.
    sx0, sx1 = mn.x, mx.x
    cover_from = 0.0
    xs = [v.co.x for v in body.data.vertices]
    cx = (min(xs) + max(xs)) / 2
    x_head = max(xs) if False else None
    # Her head is at +X; shoulders about 0.28 m in from the head end. Cover from there to the feet end.
    length = (mx.x - mn.x)
    x_from = (mx.x - mn.x) / 2 - 0.30       # near the shoulders
    x_to = -(mx.x - mn.x) / 2 - 0.22
    cols, rows = 150, 100
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=cols, y_segments=rows, size=0.5)
    me = bpy.data.meshes.new("blanket")
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(NAME + "_Blanket", me)
    bpy.context.scene.collection.objects.link(ob)
    ob.scale = (abs(x_from - x_to), 1.0 * (mx.y - mn.y) + 0.14, 1.0)
    ob.location = ((x_from + x_to) / 2, 0.0, mx.z + 0.4)
    bpy.context.view_layer.update()
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    m1 = ob.modifiers.new("drop", 'SHRINKWRAP')
    m1.target = tgt; m1.wrap_method = 'PROJECT'; m1.use_project_z = True
    m1.use_negative_direction = True; m1.use_positive_direction = False
    m1.offset = 0.03
    m2 = ob.modifiers.new("relax", 'SMOOTH'); m2.factor = 0.7; m2.iterations = 25
    m3 = ob.modifiers.new("settle", 'SHRINKWRAP')
    m3.target = tgt; m3.wrap_method = 'TARGET_PROJECT'; m3.offset = 0.02
    m3.wrap_mode = 'OUTSIDE_SURFACE'
    m4 = ob.modifiers.new("relax2", 'SMOOTH'); m4.factor = 0.4; m4.iterations = 8
    for m in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)

    # Trim the cells lying on the seat so the throw hugs her outline and does not z-fight with the sofa.
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.z < 0.032 for v in f.verts)], context='FACES')
    bm.to_mesh(ob.data); bm.free()
    # Thickness, smooth shading.
    sol = ob.modifiers.new("thick", 'SOLIDIFY'); sol.thickness = 0.02; sol.offset = 1
    bpy.ops.object.modifier_apply(modifier=sol.name)
    for p in ob.data.polygons:
        p.use_smooth = True
    mat = bpy.data.materials.new(NAME + ".blanket")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.20, 0.27, 0.30, 1.0)   # dusty teal wool
    bsdf.inputs["Roughness"].default_value = 0.95
    ob.data.materials.append(mat)
    bpy.data.objects.remove(tgt, do_unlink=True)
    return ob


if "--noblanket" not in sys.argv:
    baked.append(make_blanket())


# ----------------------------------------------------------------------------- 5. export
def export():
    os.makedirs(OUT, exist_ok=True)
    for o in bpy.data.objects:
        o.select_set(o in baked)
    # Copy the textures the materials use next to the FBX.
    tex_dir = os.path.join(OUT, "Textures")
    os.makedirs(tex_dir, exist_ok=True)
    used = {n.image for o in baked for m in o.data.materials if m and m.use_nodes
            for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image}
    for img in used:
        src = bpy.path.abspath(img.filepath_raw or img.filepath)
        if not src or not os.path.isfile(src):
            continue
        dst = os.path.join(tex_dir, os.path.basename(src))
        if os.path.abspath(src) != os.path.abspath(dst):
            shutil.copy(src, dst)
        img.filepath = dst
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={'MESH'},
        axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=True, mesh_smooth_type='FACE', use_mesh_modifiers=True,
        add_leaf_bones=False, bake_anim=False, path_mode='RELATIVE', embed_textures=False)
    if head:
        hv = [v.co for v in head.data.vertices]
        print("hair centre", sum((v for v in hv), Vector()) / len(hv))
    print("exported", os.path.join(OUT, NAME + ".fbx"), "tris", sum(len(o.data.polygons) for o in baked))


export()

if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.device = 'CPU'
    sc.render.resolution_x, sc.render.resolution_y = 640, 400
    sc.world = bpy.data.worlds.new("w"); sc.world.color = (0.25, 0.25, 0.28)
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sun.data.energy = 3
    sun.rotation_euler = (math.radians(50), 0, math.radians(30)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    shots = (("front", (0, -2.2, 1.3)), ("top", (0.0, -0.9, 2.4)), ("head", (1.2, -1.0, 0.9)))
    if "--nolie" in sys.argv:
        shots = (("front", (0, -3.5, 0.9)), ("side", (3.5, 0, 0.9)), ("top", (0, -0.01, 4.0)))
    for tag, loc in shots:
        cam.location = loc
        tgt = Vector((0.0, 0.0, 0.2)) if tag != "head" else Vector((0.45, 0, 0.15))
        if "--nolie" in sys.argv:
            tgt = Vector((0.0, 0.0, 0.8 if tag != "top" else 0.0))
        cam.rotation_euler = (tgt - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(PREVIEW, f"mum_{tag}.png")
        bpy.ops.render.render(write_still=True)
