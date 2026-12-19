"""
Realistic 3D items for the blanket and the rucksack: CC0 Poly Haven models (stone_01, long_life_food, hatchet, fish_knife, small_plastic_torch, medical_tape) and
textures (bark_brown_02, hessian_230, hessian_380) normalised to our item convention (long axis = +Z in Blender = up in Unity, origin on the base, metres), plus
our own rope, stone axe, splint, cloth rag, stick and water bottle built from them. Writes Items/<id>.fbx and Tex/<material>_BaseColor.jpg / _Normal.png / _MaskMS.png.
Run after build_backpack.py so the simple items it makes (key) keep working:
  python build_realistic_items.py -- <Poly Haven download folder> <Resources/TheWayOut/Backpack folder>
The download folder holds <asset>/<asset>.fbx (+ textures/) for each model and tex/<name>/<name>_{diff,nor_gl,rough}_1k.jpg for each surface (see PolyHaven API files).
Needs the `bpy`, numpy and pillow pip packages.
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix
from PIL import Image

argv = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = argv[0], argv[1]
os.makedirs(os.path.join(OUT, "Items"), exist_ok=True); os.makedirs(os.path.join(OUT, "Tex"), exist_ok=True)
rng = np.random.default_rng(3)
TEXSIZE = 1024


def reset(): bpy.ops.wm.read_factory_settings(use_empty=True)


def pixels(path):
    img = bpy.data.images.load(path); img.colorspace_settings.name = 'Non-Color'
    w, h = img.size; a = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img); return a


def to_img(a, mode="RGB"):
    a = np.clip(a, 0, 1); return Image.fromarray((a * 255 + 0.5).astype(np.uint8), mode).resize((TEXSIZE, TEXSIZE), Image.LANCZOS)


def write_texture_set(name, diff, nor, rough, metal=None):
    d = pixels(diff); to_img(d[..., :3]).save(os.path.join(OUT, "Tex", name + "_BaseColor.jpg"), quality=90)
    n = pixels(nor); to_img(n[..., :3]).save(os.path.join(OUT, "Tex", name + "_Normal.png"))
    r = pixels(rough)[..., 0]; m = pixels(metal)[..., 0] if metal else np.zeros_like(r)
    mask = np.stack([m, np.ones_like(r), np.zeros_like(r), 1.0 - r], -1)
    to_img(mask, "RGBA").save(os.path.join(OUT, "Tex", name + "_MaskMS.png"))


def ph_set(asset, name=None, mat=None):
    t = os.path.join(SRC, asset, "textures"); n = mat or asset
    f = lambda tag, ext: os.path.join(t, f"{n}_{tag}_2k.{ext}")
    metal = None
    for cand in ("metal", "metallic"):
        if os.path.exists(f(cand, "exr")): metal = f(cand, "exr")
    write_texture_set(n, f("diff", "jpg"), f("nor_gl", "exr"), f("rough", "exr"), metal)


def surface_set(name):
    t = os.path.join(SRC, "tex", name)
    write_texture_set(name, os.path.join(t, name + "_diff_1k.jpg"), os.path.join(t, name + "_nor_gl_1k.jpg"), os.path.join(t, name + "_rough_1k.jpg"))


def import_asset(asset, pick):
    bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, asset, asset + ".fbx"))
    objs = [o for o in bpy.data.objects if o.type == 'MESH' and pick(o.name)]
    for o in bpy.data.objects:
        if o not in objs: o.select_set(False)
    return objs


def bake_all(objs):
    for o in objs: o.parent = None
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def finish(objs, name, long_to_z=False, scale=1.0):
    """Join, orient (long axis up if asked), scale, put the origin on the base, drop everything else in the file."""
    for o in list(bpy.data.objects):
        if o not in objs: bpy.data.objects.remove(o)
    bake_all(objs)
    if len(objs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name
    if long_to_z:
        d = o.dimensions
        if d.x >= d.y and d.x > d.z: o.rotation_euler = (0, math.radians(-90), 0)
        elif d.y > d.x and d.y > d.z: o.rotation_euler = (math.radians(90), 0, 0)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    o.scale = (scale,) * 3; bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
    mn = Vector((min(v.x for v in bb), min(v.y for v in bb), min(v.z for v in bb))); mx = Vector((max(v.x for v in bb), max(v.y for v in bb), max(v.z for v in bb)))
    o.data.transform(Matrix.Translation(Vector((-(mn.x + mx.x) / 2, -(mn.y + mx.y) / 2, -mn.z))))
    o.location = (0, 0, 0)
    for p in o.data.polygons: p.use_smooth = True
    return o


def export(o, name):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "Items", name + ".fbx"), use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH'}, mesh_smooth_type='FACE', add_leaf_bones=False, path_mode='STRIP')
    print("exported", name, [round(v, 3) for v in o.dimensions])


# ---------------------------------------------------------------- own meshes
MATS = {}


def mat(n):
    if n not in MATS or n not in bpy.data.materials:
        MATS[n] = bpy.data.materials.get(n) or bpy.data.materials.new(n)
    return MATS[n]


def obj_from(name, bm, matname):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); me.materials.append(mat(matname))
    for p in me.polygons: p.use_smooth = True
    return o


def cube_uv(o, size):
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.cube_project(cube_size=size); bpy.ops.object.mode_set(mode='OBJECT')


def cyl_uv(o):
    bpy.context.view_layer.objects.active = o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.cylinder_project(direction='ALIGN_TO_OBJECT', scale_to_bounds=False); bpy.ops.object.mode_set(mode='OBJECT')


def tube(name, pts, radii, matname, res=10, rings_per_seg=6):
    """A smooth tube through points (a Catmull-Rom style resample), radius varying along it, UV wrapped like a cylinder."""
    P = [Vector(p) for p in pts]
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'; cu.resolution_u = res
    sp = cu.splines.new('BEZIER'); sp.bezier_points.add(len(P) - 1)
    for bp, p, r in zip(sp.bezier_points, P, radii):
        bp.co = p; bp.handle_left_type = bp.handle_right_type = 'AUTO'; bp.radius = r
    cu.bevel_depth = 1.0; cu.bevel_resolution = 5; cu.use_fill_caps = True
    o = bpy.data.objects.new(name, cu); bpy.context.collection.objects.link(o)
    me = bpy.data.meshes.new_from_object(o); bpy.data.objects.remove(o)
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); me.materials.append(mat(matname))
    for p in me.polygons: p.use_smooth = True
    return o


def stick_mesh(length=0.3, r0=0.0125, r1=0.009, bend=0.012, nub=True):
    pts = [(0, 0, 0), (bend * 0.6, 0.004, length * 0.33), (-bend * 0.4, 0.008, length * 0.66), (bend * 0.3, 0.002, length)]
    o = tube("stick", pts, [r0, r0 * 0.92, (r0 + r1) / 2, r1], "bark_brown_02")
    # roughen the surface a little so the silhouette is not a perfect pipe
    for v in o.data.vertices:
        v.co += Vector(rng.normal(0, 0.0006, 3))
    objs = [o]
    if nub:
        n = tube("nub", [(0.006, 0, length * 0.5), (0.03, 0.004, length * 0.5 + 0.022), (0.05, 0.004, length * 0.5 + 0.045)], [0.0055, 0.004, 0.0028], "bark_brown_02")
        objs.append(n)
    for q in objs: cube_uv(q, 0.12)
    return objs


def rope_coil():
    """Three twisted strands following a spiral: a loose coil of rope lying flat, with a free end."""
    objs = []
    turns, base_r, step = 3.0, 0.05, 0.0095
    path = []
    n = 160
    for i in range(n + 1):
        a = i / n * turns * 2 * math.pi
        r = base_r - step * 0.5 * (i / n) * turns
        path.append(Vector((math.cos(a) * r, math.sin(a) * r, 0.0085 + 0.0045 * (i / n) * turns)))
    # free tail leaving the outside of the coil
    end = path[0]; tail = [end + Vector((0.0, -0.0, 0.0)), end + Vector((0.035, -0.02, 0.0)), end + Vector((0.075, -0.012, -0.0015))]
    path = tail[::-1][:-1] + path
    for s in range(3):
        pts = []
        for i, c in enumerate(path):
            if i < len(path) - 1: t = (path[i + 1] - c).normalized()
            else: t = (c - path[i - 1]).normalized()
            up = Vector((0, 0, 1)); side = t.cross(up).normalized(); nrm = t.cross(side).normalized()
            ph = i * 0.55 + s * 2 * math.pi / 3
            pts.append(c + (side * math.cos(ph) + nrm * math.sin(ph)) * 0.0042)
        o = tube("strand%d" % s, [tuple(p) for p in pts[::2]], [0.0052] * len(pts[::2]), "hessian_380", res=3)
        cube_uv(o, 0.04); objs.append(o)
    return objs


def cloth_piece(w=0.11, d=0.08, folds=3, seed=1):
    r = np.random.default_rng(seed)
    bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=18, y_segments=14, size=1.0)
    for v in bm.verts:
        x, y = v.co.x, v.co.y
        h = 0.004 + 0.006 * math.sin(x * 9 + seed) * math.cos(y * 6) + 0.003 * math.sin((x + y) * 17 + seed) + r.normal(0, 0.0004)
        edge = max(abs(x), abs(y)); h *= 1 - 0.5 * max(0, edge - 0.8) / 0.2
        v.co = Vector((x * w / 2, y * d / 2, max(h, 0.001) + 0.002))
    o = obj_from("cloth", bm, "hessian_230")
    sd = o.modifiers.new("t", 'SOLIDIFY'); sd.thickness = 0.003; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier=sd.name)
    cube_uv(o, 0.12); return o


def bottle():
    def cyl(r, h, z, m, r2=None, seg=28):
        bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r if r2 is None else r2, depth=h)
        o = obj_from("c", bm, m); o.location = (0, 0, z); return o
    body = cyl(0.033, 0.135, 0.0775, "pet_clear"); shoulder = cyl(0.0155, 0.04, 0.165, "pet_clear", r2=0.033); shoulder.rotation_euler = (math.pi, 0, 0)
    neck = cyl(0.0145, 0.02, 0.195, "pet_clear"); cap = cyl(0.0165, 0.02, 0.208, "cap_blue", seg=24)
    water = cyl(0.0315, 0.12, 0.07, "water"); label = cyl(0.0336, 0.05, 0.075, "label_white")
    ribs = [cyl(0.0338, 0.003, z, "pet_clear") for z in (0.022, 0.034, 0.12, 0.132)]
    return [body, shoulder, neck, cap, water, label] + ribs


def key():
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.004, radius2=0.004, depth=0.07)
    shaft = obj_from("shaft", bm, "key_iron"); shaft.location = (0, 0, 0.045)
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.013, radius2=0.013, depth=0.005)
    bow = obj_from("bow", bm, "key_iron"); bow.location = (0, 0, 0.1); bow.rotation_euler = (math.pi / 2, 0, 0)
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * 0.014, v.co.y * 0.004, v.co.z * 0.014))
    bit = obj_from("bit", bm, "key_iron"); bit.location = (0.008, 0, 0.012)
    return [shaft, bow, bit]


def join_all(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; return objs


def run(name, build, **kw):
    reset(); MATS.clear(); objs = build(); o = finish(objs, name, **kw); export(o, name)


def ph(asset, pick, name, **kw):
    reset(); MATS.clear(); objs = import_asset(asset, pick); o = finish(objs, name, **kw); export(o, name)


def main():
    for a, m in (("stone_01", None), ("long_life_food", None), ("hatchet", None), ("fish_knife", None), ("small_plastic_torch", None), ("medical_tape", None)):
        ph_set(a)
    ph_set("small_plastic_torch", mat="small_plastic_torch") if False else None
    for s in ("bark_brown_02", "hessian_230", "hessian_380"): surface_set(s)

    ph("stone_01", lambda n: n.endswith("LOD2"), "rock", scale=0.82)
    ph("long_life_food", lambda n: n.endswith("tomatoes"), "soup_tin", scale=0.78)
    ph("long_life_food", lambda n: n.endswith("beans"), "bean_tin", scale=0.72)
    ph("hatchet", lambda n: True, "small_axe")
    ph("fish_knife", lambda n: True, "knife", long_to_z=True, scale=1.7)
    ph("small_plastic_torch", lambda n: True, "flashlight", long_to_z=True)
    ph("medical_tape", lambda n: True, "bandage", scale=1.15)
    run("stick", stick_mesh, )
    run("cloth_rag", lambda: [cloth_piece()])
    run("rope", rope_coil)
    run("water_bottle", bottle)
    run("bench_key", key)

    def stone_axe():
        objs = stick_mesh(0.3, 0.0135, 0.0105, 0.006, nub=False)
        bpy.ops.import_scene.fbx(filepath=os.path.join(SRC, "stone_01", "stone_01.fbx"))
        stone = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.endswith("LOD2")][0]
        for o in list(bpy.data.objects):
            if o.type == 'MESH' and o.name.startswith("stone_01") and o is not stone: bpy.data.objects.remove(o)
        stone.parent = None; bpy.context.view_layer.objects.active = stone; stone.select_set(True)
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        stone.scale = (0.5, 0.45, 0.62); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        stone.location = (0.028, 0, 0.255)
        lash = []
        for i in range(4):
            z = 0.24 + i * 0.0085
            bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=False, segments=18, radius1=0.0175, radius2=0.0175, depth=0.0075)
            l = obj_from("lash", bm, "hessian_380"); l.location = (0.0, 0.0, z); l.rotation_euler = (0, math.radians(8 * (i % 2 * 2 - 1)), 0)
            sd = l.modifiers.new("s", 'SOLIDIFY'); sd.thickness = 0.004; bpy.context.view_layer.objects.active = l; bpy.ops.object.modifier_apply(modifier=sd.name)
            cube_uv(l, 0.04); lash.append(l)
        return objs + [stone] + lash
    run("stone_axe", stone_axe)

    def splint():
        a = stick_mesh(0.28, 0.011, 0.009, 0.004, nub=False)[0]; a.location = (-0.014, 0, 0)
        b = stick_mesh(0.28, 0.0105, 0.0085, -0.004, nub=False)[0]; b.location = (0.014, 0.004, 0)
        wraps = []
        for z in (0.07, 0.14, 0.21):
            bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=False, segments=20, radius1=0.026, radius2=0.026, depth=0.02)
            w = obj_from("wrap", bm, "hessian_230"); w.location = (0, 0.002, z); w.scale = (1.0, 0.55, 1.0)
            sd = w.modifiers.new("s", 'SOLIDIFY'); sd.thickness = 0.003; bpy.context.view_layer.objects.active = w; bpy.ops.object.modifier_apply(modifier=sd.name)
            cube_uv(w, 0.08); wraps.append(w)
        return [a, b] + wraps
    run("splint", splint)


main()
