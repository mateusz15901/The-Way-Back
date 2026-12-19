"""
Builds the black rucksack and the 3D items shown in it (Tab) for Jack in 07_JackWakes.
  Rucksack.fbx          - hollow black hiking rucksack. Objects: "Body", "Flap" (origin on its hinge, closed = flat on top), "FrontPocket",
                          "Straps"... plus marker empties (position only): M_Base, M_Top, M_Right, M_Front, C_Min, C_Max,
                          S_side_1/2 (bottle pockets), S_front_1/2 (front pocket mouth), S_strap_1/2 (lashing across the front).
  Items/<id>.fbx        - one model per item id, long axis = +Z in Blender (up in Unity), origin on its base, real size in metres.
  fabric_albedo.png, fabric_normal.png - woven ripstop nylon, tiling.
Material slots are named (black_fabric, steel, wood ...); BackpackView.cs gives them colours at runtime.
Needs only the `bpy` pip package:  python build_backpack.py -- <Resources/TheWayOut/Backpack folder> [preview folder]
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/backpack"
PREV = argv[1] if len(argv) > 1 else None
os.makedirs(os.path.join(OUT, "Items"), exist_ok=True)
rng = np.random.default_rng(5)


MATS = {}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True); MATS.clear()

COL = {"olive_fabric": (0.1, 0.12, 0.05), "olive_webbing": (0.075, 0.085, 0.04), "black_fabric": (0.025, 0.025, 0.027), "black_webbing": (0.015, 0.015, 0.016), "lining": (0.12, 0.12, 0.125), "zipper_metal": (0.35, 0.35, 0.37),
       "plastic_black": (0.01, 0.01, 0.011), "steel": (0.6, 0.62, 0.65), "wood": (0.33, 0.2, 0.1), "rubber": (0.02, 0.02, 0.02),
       "rock": (0.38, 0.37, 0.35), "bottle_plastic": (0.75, 0.88, 0.95), "cap_blue": (0.1, 0.35, 0.75), "label_white": (0.9, 0.9, 0.88),
       "torch_yellow": (0.9, 0.7, 0.05), "lens": (0.8, 0.85, 0.9), "tin_metal": (0.65, 0.66, 0.68), "tin_red": (0.6, 0.05, 0.04), "tin_orange": (0.8, 0.35, 0.05),
       "bark": (0.22, 0.14, 0.08), "rope_tan": (0.6, 0.5, 0.3), "cloth": (0.62, 0.58, 0.5), "bandage_white": (0.85, 0.84, 0.8), "iron": (0.12, 0.11, 0.1), "micarta": (0.04, 0.035, 0.03)}


def mat(n):
    if n not in MATS:
        m = bpy.data.materials.new(n); m.diffuse_color = (*COL[n], 1); MATS[n] = m
    return MATS[n]


def apply_mods(o):
    bpy.context.view_layer.objects.active = o
    for m in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)


def obj_from(name, bm, matname, smooth=True):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o)
    me.materials.append(mat(matname))
    for p in me.polygons: p.use_smooth = smooth
    return o


def box(name, size, loc, matname, bevel=0.0, seg=3, smooth=True):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    o = obj_from(name, bm, matname, smooth); o.location = loc
    if bevel:
        b = o.modifiers.new("b", 'BEVEL'); b.width = bevel; b.segments = seg; b.limit_method = 'ANGLE'
        apply_mods(o)
    return o


def cyl(name, r, h, loc, matname, seg=24, r2=None, bevel=0.0, axis='Z'):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=(r if r2 is None else r2), depth=h)
    o = obj_from(name, bm, matname); o.location = loc
    if axis == 'X': o.rotation_euler = (0, math.pi / 2, 0)
    if axis == 'Y': o.rotation_euler = (math.pi / 2, 0, 0)
    if bevel:
        b = o.modifiers.new("b", 'BEVEL'); b.width = bevel; b.segments = 2; b.limit_method = 'ANGLE'; apply_mods(o)
    return o


def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    for o in objs:   # bake transforms
        pass
    bpy.ops.object.join(); r = bpy.context.view_layer.objects.active; r.name = name; return r


def bake(o):
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)


def uv(o, proj="cube", size=0.35):
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.cube_project(cube_size=size)
    bpy.ops.object.mode_set(mode='OBJECT')


def empty(name, loc):
    e = bpy.data.objects.new(name, None); e.location = loc; e.empty_display_size = 0.01
    bpy.context.collection.objects.link(e); return e


def export(path, objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', bake_space_transform=True, object_types={'MESH', 'EMPTY'},
                             mesh_smooth_type='FACE', add_leaf_bones=False, path_mode='STRIP')

# ---------------------------------------------------------------- fabric texture
def fabric():
    n = 512
    y, x = np.mgrid[0:n, 0:n]
    cell = 8
    wx = ((x % cell) / cell); wy = ((y % cell) / cell)
    weave = 0.5 + 0.5 * np.sin(wx * np.pi) * np.sin(wy * np.pi)
    rip = ((x // 64 + y // 64) % 1 == 0) & (((x % 64) < 2) | ((y % 64) < 2))   # ripstop grid: thicker threads every 8 cells
    h = weave * 0.8 + rip * 0.35 + rng.random((n, n)) * 0.08
    g = np.clip(0.55 + (h - 0.6) * 0.5, 0, 1)
    img = np.stack([g, g, g, np.ones_like(g)], -1)
    from PIL import Image
    Image.fromarray((img * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "fabric_albedo.png"))
    dx = np.roll(h, -1, 1) - np.roll(h, 1, 1); dy = np.roll(h, -1, 0) - np.roll(h, 1, 0)
    nx, ny = -dx * 2.2, -dy * 2.2; nz = np.ones_like(nx)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    nm = np.stack([(nx / l * .5 + .5), (ny / l * .5 + .5), (nz / l * .5 + .5), np.ones_like(nx)], -1)
    Image.fromarray((nm * 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "fabric_normal.png"))

# ---------------------------------------------------------------- the rucksack
W, D, H = 0.34, 0.24, 0.52


def rucksack():
    reset()
    # body: a rounded box with a hollow top (the cavity), lining material on the inside
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector((v.co.x * W, v.co.y * D, (v.co.z + 0.5) * H))
    bm.faces.ensure_lookup_table()
    top = max(bm.faces, key=lambda f: f.calc_center_median().z)
    bmesh.ops.inset_region(bm, faces=[top], thickness=0.03, depth=0.0)
    top2 = max(bm.faces, key=lambda f: f.calc_center_median().z)
    old = set(bm.faces)
    ex = bmesh.ops.extrude_face_region(bm, geom=[top2])
    verts = [g for g in ex["geom"] if isinstance(g, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, vec=(0, 0, -(H - 0.035)), verts=verts)
    new = [f for f in bm.faces if f not in old]
    floor = max(new, key=lambda f: f.normal.z)
    walls = [f for f in new if f is not floor]
    bmesh.ops.reverse_faces(bm, faces=walls)
    for f in new: f.material_index = 1
    bm.normal_update()
    body = obj_from("Body", bm, "olive_fabric", smooth=True)
    body.data.materials.append(mat("lining"))
    for i, p in enumerate(body.data.polygons): pass
    bb = body.modifiers.new("b", 'BEVEL'); bb.width = 0.03; bb.segments = 4; bb.limit_method = 'ANGLE'; bb.angle_limit = math.radians(50)
    apply_mods(body)
    for v in body.data.vertices:
        t = v.co.z / H
        v.co.x *= 1.0 - 0.06 * t; v.co.y *= 1.0 - 0.1 * t
    # lid (flap): top slab + front panel + strap + buckle, built in place, then its origin is moved to the back hinge
    yh = D * 0.5 - 0.012
    yf = -D * 0.5 * 0.9 - 0.012
    lid = [box("l1", (W * 0.98, (yh - yf) + 0.03, 0.032), (0, (yh + yf) / 2, H + 0.012), "olive_fabric", bevel=0.012),
           box("l2", (W * 0.98, 0.032, 0.12), (0, yf - 0.0, H - 0.06), "olive_fabric", bevel=0.012),
           box("l3", (0.05, 0.012, 0.14), (0, yf - 0.018, H - 0.07), "olive_webbing", bevel=0.004),
           box("l4", (0.04, 0.016, 0.045), (0, yf - 0.02, H - 0.12), "plastic_black", bevel=0.006)]
    for o in lid: bake(o)
    flap = join(lid, "Flap")
    flap.data.transform(__import__("mathutils").Matrix.Translation((0, -yh, -H)))
    flap.location = (0, yh, H)
    # accessories, in place
    fy = -D * 0.5 * 0.9
    pz0, pzh = H * 0.1, H * 0.4
    extras = [box("FrontPocket", (W * 0.8, 0.07, pzh), (0, fy - 0.03, pz0 + pzh / 2), "olive_fabric", bevel=0.025),
              box("PocketZip", (W * 0.66, 0.012, 0.012), (0, fy - 0.068, pz0 + pzh - 0.03), "zipper_metal", bevel=0.003),
              box("ZipPull", (0.012, 0.01, 0.04), (W * 0.28, fy - 0.075, pz0 + pzh - 0.05), "zipper_metal", bevel=0.003)]
    for sx in (-1, 1):
        extras.append(box("SideP", (0.075, D * 0.62, H * 0.38), (sx * (W * 0.5 + 0.015), -0.01, H * 0.2), "olive_fabric", bevel=0.025))
        extras.append(box("Strap", (0.065, 0.03, H * 0.8), (sx * 0.09, D * 0.5 + 0.012, H * 0.5), "olive_webbing", bevel=0.012))
    for z in (pz0 + pzh + 0.03, pz0 + pzh + 0.09):   # webbing across the front above the pocket for lashing things
        extras.append(box("Web", (W * 0.92, 0.014, 0.022), (0, fy + 0.0, z), "olive_webbing", bevel=0.004))
    # MOLLE grid: rows of short webbing loops on the front panel between the pocket and the lid
    for zz in (pz0 + pzh + 0.06, pz0 + pzh + 0.12):
        for xi in range(-3, 4):
            extras.append(box("Molle", (0.034, 0.014, 0.014), (xi * 0.042, fy - 0.004, zz), "olive_webbing", bevel=0.003, seg=2))
    for sx in (-1, 1):   # side compression strap and buckle on each bottle pouch
        extras.append(box("Compress", (0.012, 0.035, 0.15), (sx * (W * 0.5 + 0.0555), -0.07, H * 0.2), "olive_webbing", bevel=0.004))
        extras.append(box("Buckle", (0.016, 0.032, 0.03), (sx * (W * 0.5 + 0.058), -0.07, H * 0.2 + 0.03), "plastic_black", bevel=0.005))
    extras.append(box("Handle", (0.11, 0.02, 0.02), (0, D * 0.5 - 0.03, H + 0.0), "olive_webbing", bevel=0.006))
    for o in [body] + extras: bake(o)
    fixed = join([body] + extras, "Body")
    uv(fixed); uv(flap)
    mk = [empty("M_Base", (0, 0, 0)), empty("M_Top", (0, 0, H)), empty("M_Right", (0.2, 0, 0.0)), empty("M_Front", (0, -0.2, 0)),
          empty("C_Min", (-W / 2 + 0.04, -D / 2 + 0.035, H - 0.04)), empty("C_Max", (W / 2 - 0.04, D / 2 - 0.035, H - 0.04)),
          empty("S_side_1", (-(W * 0.5 + 0.015), -0.01, H * 0.2 + 0.0)), empty("S_side_2", ((W * 0.5 + 0.015), -0.01, H * 0.2)),
          empty("S_front_1", (-0.07, fy - 0.03, pz0 + pzh - 0.04)), empty("S_front_2", (0.07, fy - 0.03, pz0 + pzh - 0.04)),
          empty("S_strap_1", (0, fy - 0.025, pz0 + pzh + 0.03)), empty("S_strap_2", (0, fy - 0.025, pz0 + pzh + 0.09))]
    return fixed, flap, mk


def flap_fix(flap):
    pass


# ---------------------------------------------------------------- items
def finish_item(objs, name, fn=None):
    for o in objs: bake(o)
    o = join(objs, name) if len(objs) > 1 else objs[0]
    o.name = name
    return o


def item_bottle():
    body = cyl("b", 0.033, 0.14, (0, 0, 0.07), "bottle_plastic", 24, bevel=0.004)
    sh = cyl("s", 0.0155, 0.04, (0, 0, 0.16), "bottle_plastic", 24, r2=0.033, bevel=0.003); sh.rotation_euler = (math.pi, 0, 0)
    neck = cyl("n", 0.0145, 0.02, (0, 0, 0.19), "bottle_plastic", 20)
    cap = cyl("c", 0.0165, 0.018, (0, 0, 0.2), "cap_blue", 20, bevel=0.002)
    lab = cyl("l", 0.0338, 0.055, (0, 0, 0.075), "label_white", 24)
    return [body, sh, neck, cap, lab]


def item_tin(kind):
    body = cyl("t", 0.037, 0.1, (0, 0, 0.05), "tin_metal", 28, bevel=0.002)
    lab = cyl("l", 0.0375, 0.07, (0, 0, 0.05), "tin_red" if kind == "soup" else "tin_orange", 28)
    rib = [cyl("r", 0.039, 0.004, (0, 0, z), "tin_metal", 28) for z in (0.005, 0.095)]
    ring = cyl("p", 0.012, 0.004, (0.0, 0.0, 0.103), "tin_metal", 16, axis='Z')
    return [body, lab] + rib + [ring]


def item_rock():
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    for v in bm.verts:
        n = rng.normal(0, 0.12)
        k = 1 + n + 0.18 * math.sin(v.co.x * 4 + 1) * math.cos(v.co.y * 3)
        v.co = Vector((v.co.x * 0.052 * k, v.co.y * 0.043 * k, max(v.co.z * 0.03 * k, -0.002 + v.co.z * 0.03 * k)))
        if v.co.z < 0: v.co.z *= 0.35
    o = obj_from("Rock", bm, "rock", smooth=False)
    o.location = (0, 0, 0.012)
    sd = o.modifiers.new("s", 'SUBSURF'); sd.levels = 1; apply_mods(o)
    for p in o.data.polygons: p.use_smooth = True
    return [o]


def item_stick():
    pts = [(0, 0, 0), (0.008, 0.004, 0.11), (-0.004, 0.01, 0.22), (0.006, 0.002, 0.34)]
    cu = bpy.data.curves.new("st", 'CURVE'); cu.dimensions = '3D'
    sp = cu.splines.new('BEZIER'); sp.bezier_points.add(len(pts) - 1)
    for p, c in zip(sp.bezier_points, pts):
        p.co = c; p.handle_left_type = p.handle_right_type = 'AUTO'
    for i, p in enumerate(sp.bezier_points): p.radius = 1.0 - 0.35 * i / 3
    cu.bevel_depth = 0.0125; cu.bevel_resolution = 4; cu.resolution_u = 10; cu.use_fill_caps = True
    o = bpy.data.objects.new("Stick", cu); bpy.context.collection.objects.link(o)
    me = bpy.data.meshes.new_from_object(o); bpy.data.objects.remove(o)
    o = bpy.data.objects.new("Stick", me); bpy.context.collection.objects.link(o)
    me.materials.append(mat("bark"))
    for p in me.polygons: p.use_smooth = True
    nub = cyl("nub", 0.006, 0.05, (0.02, 0.0, 0.17), "bark", 8); nub.rotation_euler = (0, math.radians(55), 0)
    return [o, nub]


def item_knife():
    bm = bmesh.new()
    pts = [(0, 0, 0.0), (0.0, 0.0, 0.105), (0.0, 0.0, 0.0)]
    # blade as extruded profile in the XZ plane (edge towards -X), thickness in Y
    prof = [(-0.0145, 0.0, 0.0), (0.0145, 0.0, 0.0), (0.0145, 0.0, 0.085), (0.0, 0.0, 0.125), (-0.0145, 0.0, 0.07)]
    bm = bmesh.new()
    vs = [bm.verts.new(Vector(p) + Vector((0, -0.0017, 0))) for p in prof]
    f = bm.faces.new(vs)
    r = bmesh.ops.extrude_face_region(bm, geom=[f]); 
    for v in [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]: v.co.y += 0.0034
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    blade = obj_from("blade", bm, "steel", smooth=False); blade.location = (0, 0, 0.0)
    blade.location.z = 0.0
    guard = box("g", (0.036, 0.012, 0.008), (0, 0, -0.004), "steel", bevel=0.002)
    handle = cyl("h", 0.0145, 0.105, (0, 0, -0.0565), "micarta", 16, bevel=0.003); handle.scale = (1.0, 0.8, 1.0)
    pom = cyl("p", 0.0155, 0.01, (0, 0, -0.114), "steel", 16, bevel=0.002)
    objs = [blade, guard, handle, pom]
    for o in objs: o.location.z += 0.115    # origin at the pommel
    return objs


def item_axe():
    hl = 0.36
    handle = cyl("h", 0.014, hl, (0, 0, hl / 2), "wood", 14, r2=0.011); handle.scale = (1.0, 0.8, 1.0)
    handle.data.transform(__import__("mathutils").Matrix.Identity(4))
    # head: profile in XZ (blade towards +X), thickness Y
    prof = [(-0.025, 0, 0.0), (0.025, 0, -0.012), (0.072, 0, -0.04), (0.078, 0, 0.05), (0.025, 0, 0.034), (-0.025, 0, 0.026)]
    bm = bmesh.new(); vs = [bm.verts.new(Vector(p) + Vector((0, -0.012, 0))) for p in prof]
    f = bm.faces.new(vs); r = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]: v.co.y += 0.024
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    head = obj_from("head", bm, "steel", smooth=False); head.location = (0, 0, hl - 0.04)
    b = head.modifiers.new("b", 'BEVEL'); b.width = 0.002; b.segments = 2; apply_mods(head)
    eye = box("e", (0.05, 0.03, 0.045), (-0.0, 0, hl - 0.012), "steel", bevel=0.004)
    return [handle, head, eye]


def item_rope():
    # a loose coil: three stacked rings of twisted rope, lying flat (up = thickness), with the free end looped out
    objs = []
    for i, (r, z) in enumerate([(0.05, 0.009), (0.046, 0.025), (0.041, 0.041)]):
        bm = bmesh.new(); bmesh.ops.create_circle(bm, cap_ends=False, segments=36, radius=r)
        me = bpy.data.meshes.new("c"); bm.to_mesh(me); bm.free()
        o = bpy.data.objects.new("coil", me); bpy.context.collection.objects.link(o)
        o.location = (0, 0, z)
        sk = o.modifiers.new("s", 'SKIN'); wd = 0.0085
        bpy.context.view_layer.objects.active = o
        for v in me.skin_vertices[0].data: v.radius = (wd, wd)
        # skin needs edges: the circle already has them
        sd = o.modifiers.new("sub", 'SUBSURF'); sd.levels = 1
        apply_mods(o); me.materials.append(mat("rope_tan"))
        for p in me.polygons: p.use_smooth = True
        objs.append(o)
    tail = cyl("tail", 0.0085, 0.09, (0.07, 0.0, 0.009), "rope_tan", 10, axis='X')
    return objs + [tail]


def item_stone_axe():
    hl = 0.30
    handle = cyl("h", 0.0145, hl, (0, 0, hl / 2), "wood", 14, r2=0.011)
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    for v in bm.verts:
        n = rng.normal(0, 0.06)
        v.co = Vector((v.co.x * 0.055 * (1 + n), v.co.y * 0.022 * (1 + n), v.co.z * 0.038 * (1 + n)))
        if v.co.x > 0.02: v.co.z *= 0.55   # the cutting edge is thin
    head = obj_from("head", bm, "rock", smooth=True); head.location = (0.02, 0, hl - 0.03)
    lash = [cyl("l%d" % i, 0.0185, 0.007, (0, 0, hl - 0.03 + (i - 1) * 0.012), "rope_tan", 14) for i in range(3)]
    return [handle, head] + lash


def item_torch():
    body = cyl("b", 0.0215, 0.15, (0, 0, 0.075), "torch_yellow", 20, bevel=0.003)
    head = cyl("h", 0.032, 0.05, (0, 0, 0.165), "plastic_black", 20, bevel=0.004)
    lens = cyl("l", 0.028, 0.004, (0, 0, 0.191), "lens", 20)
    rings = [cyl("r", 0.0225, 0.006, (0, 0, z), "rubber", 20) for z in (0.03, 0.05, 0.07, 0.09)]
    return [body, head, lens] + rings


def item_cloth():
    c = box("c", (0.1, 0.075, 0.018), (0, 0, 0.009), "cloth", bevel=0.006)
    return [c]


def item_bandage():
    r = cyl("r", 0.022, 0.05, (0, 0, 0.025), "bandage_white", 24, bevel=0.002)
    h = cyl("h", 0.008, 0.052, (0, 0, 0.025), "plastic_black", 12)
    return [r, h]


def item_key():
    ring = bpy.data.objects.new("ring", None)
    bm = bmesh.new(); bmesh.ops.create_circle(bm, segments=24, radius=0.012)
    t = obj_from("ring", bm, "iron"); t.modifiers.new("s", 'SOLIDIFY').thickness = 0.003
    t.location = (0, 0, 0.09); t.rotation_euler = (math.pi / 2, 0, 0)
    shaft = cyl("s", 0.004, 0.08, (0, 0, 0.04), "iron", 10)
    bit = box("b", (0.014, 0.004, 0.016), (0.008, 0, 0.012), "iron")
    apply_mods(t)
    return [t, shaft, bit]


def build_items():
    spec = {"water_bottle": item_bottle, "soup_tin": lambda: item_tin("soup"), "bean_tin": lambda: item_tin("bean"), "rock": item_rock, "stick": item_stick,
            "knife": item_knife, "small_axe": item_axe, "flashlight": item_torch, "cloth_rag": item_cloth, "bandage": item_bandage, "bench_key": item_key, "rope": item_rope, "stone_axe": item_stone_axe}
    for name, fn in spec.items():
        reset(); objs = fn(); o = finish_item(objs, name); uv(o, size=0.2)
        export(os.path.join(OUT, "Items", name + ".fbx"), [o])


def main():
    fabric()
    body, flap, mk = rucksack()
    export(os.path.join(OUT, "Rucksack.fbx"), [body, flap] + mk)
    if PREV:
        os.makedirs(PREV, exist_ok=True); preview(PREV, flap)
    build_items()
    # blend for the future
    return


def preview(folder, flap):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.device = 'CPU'
    sc.render.resolution_x = 700; sc.render.resolution_y = 700
    for o in bpy.data.objects:
        if o.type == 'MESH':
            for s in o.material_slots:
                if s.material:
                    s.material.use_nodes = True
                    bsdf = s.material.node_tree.nodes["Principled BSDF"]
                    bsdf.inputs["Base Color"].default_value = s.material.diffuse_color
                    bsdf.inputs["Roughness"].default_value = 0.35 if s.material.name in ("steel", "zipper_metal", "tin_metal", "lens") else 0.7
                    bsdf.inputs["Metallic"].default_value = 0.9 if s.material.name in ("steel", "zipper_metal", "tin_metal") else 0.0
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.25, 0.27, 0.3, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
    ld = bpy.data.lights.new("k", 'AREA'); ld.energy = 120; ld.size = 1.2
    lo = bpy.data.objects.new("k", ld); bpy.context.collection.objects.link(lo); lo.location = (-0.6, -1.0, 1.1); lo.rotation_euler = (math.radians(60), 0, math.radians(-30))
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); bpy.context.collection.objects.link(cam); sc.camera = cam
    def shot(name, loc, tgt):
        cam.location = loc
        d = Vector(tgt) - Vector(loc); cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(folder, name); bpy.ops.render.render(write_still=True)
    shot("bag_front.png", (0.0, -1.3, 0.55), (0, 0, 0.27))
    flap.rotation_euler = (math.radians(-115), 0, 0)
    shot("bag_top.png", (0.0, -0.55, 1.1), (0, 0, 0.45))


if __name__ == "__main__":
    main()
