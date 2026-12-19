"""
Builds the hand-made props for Jack's room and hallway in 07_JackWakes (no free CC0 model fitted these):
  HangingCoat.fbx  - a coat hanging from a hook, folds and sleeves, wool material slot "coat_wool"
  WaterBottle.fbx  - a sealed 1.5 l bottle of water: "bottle_plastic", "bottle_label", "bottle_cap"
  OldMattress.fbx  - a stained, sagging mattress with a flat pillow and a thrown-back blanket (cloth sim):
                     "mattress", "blanket"
  Phone_Base.fbx / Phone_Handset.fbx - an old corded push-button landline: "phone_plastic", "phone_keys", "phone_cord"
plus the generated textures they use (stained mattress ticking, bottle label).

Needs only the `bpy` pip package (or Blender):  python build_jack_props.py -- <output folder>
Blender is Z up; export is Y up, 1 unit = 1 m. Each model rests on its origin's floor (z = 0) unless noted.
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/jackprops"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(11)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mat(name, colour=(0.8, 0.8, 0.8)):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*colour, 1)
    return m


def finish(o, material, smooth=True, subsurf=0):
    o.data.materials.clear(); o.data.materials.append(material)
    if smooth:
        for p in o.data.polygons: p.use_smooth = True
    if subsurf:
        mod = o.modifiers.new("sub", 'SUBSURF'); mod.levels = subsurf; mod.render_levels = subsurf
    return o


def apply_mods(o):
    bpy.context.view_layer.objects.active = o
    for m in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)


def uv_project(o, kind="smart"):
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    if kind == "cube": bpy.ops.uv.cube_project(cube_size=1.0, scale_to_bounds=False)
    elif kind == "cyl": bpy.ops.uv.cylinder_project(direction='ALIGN_TO_OBJECT', scale_to_bounds=True)
    else: bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.01)
    bpy.ops.object.mode_set(mode='OBJECT')


def export(name, objects):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
    print("exported", name)


def loft(name, rings, closed_bottom=False, closed_top=False):
    """rings: list of lists of (x, y, z) with the same count; bridges them into a tube."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    vs = [[bm.verts.new(p) for p in ring] for ring in rings]
    n = len(rings[0])
    for a, b in zip(vs, vs[1:]):
        for i in range(n):
            bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    if closed_bottom:
        bm.faces.new(vs[-1])
    if closed_top:
        bm.faces.new(vs[0][::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.normal_update(); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    return o


def ellipse(cx, cy, z, rx, ry, n=28, flat_back=0.0):
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        x, y = cx + rx * math.cos(a), cy + ry * math.sin(a)
        if flat_back and y > cy: y = cy + (y - cy) * (1 - flat_back)          # the side against the wall is flatter
        pts.append((x, y, z))
    return pts


def save_tex(name, arr):
    from PIL import Image
    Image.fromarray(np.clip(arr * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name))


def smooth_noise(h, w, cell, seed):
    r = np.random.default_rng(seed)
    g = r.random((h // cell + 2, w // cell + 2)).astype(np.float32)
    from PIL import Image
    return np.asarray(Image.fromarray((g * 255).astype(np.uint8)).resize((w + 2 * cell, h + 2 * cell), Image.BICUBIC),
                      np.float32)[cell:cell + h, cell:cell + w] / 255


# ============================================================================= coat
def coat():
    reset()
    # Hanging from a hook at z = 0: hood/collar at the top, shoulders drop to 18 cm below, hem at -1.02.
    rings = []
    profile = [(-0.02, 0.07, 0.05), (-0.07, 0.12, 0.07), (-0.13, 0.2, 0.08), (-0.19, 0.22, 0.085), (-0.35, 0.225, 0.09),
               (-0.55, 0.23, 0.085), (-0.75, 0.24, 0.08), (-0.92, 0.25, 0.075), (-1.02, 0.255, 0.07)]
    for z, rx, ry in profile:
        rings.append(ellipse(0, 0, z, rx, ry, flat_back=0.45))
    body = loft("Coat", rings)
    # Folds: vertical waves that grow towards the hem, and a front opening seam.
    for v in body.data.vertices:
        x, y, z = v.co
        depth = min(1.0, -z / 0.6)
        wave = sum(math.sin(x * k + ph) * a for k, ph, a in ((38, 0.4, 0.010), (71, 1.9, 0.005), (19, 2.6, 0.008)))
        n = Vector((x, y * 2.2, 0)).normalized() if (x or y) else Vector((0, -1, 0))
        v.co += n * wave * depth
        if y < 0 and abs(x) < 0.012 and z < -0.12: v.co.y += 0.006                     # opening down the front
    finish(body, mat("coat_wool", (0.25, 0.27, 0.2)), subsurf=1)
    sol = body.modifiers.new("thick", 'SOLIDIFY'); sol.thickness = 0.012
    parts = [body]
    # Sleeves: hang from the shoulders down the front edges, cuffs a little forward.
    for s in (-1, 1):
        rs = []
        for t in np.linspace(0, 1, 9):
            z = -0.17 - t * 0.6
            x = s * (0.215 - t * 0.035)
            y = -0.03 - t * 0.045
            r = 0.058 - t * 0.01
            rs.append(ellipse(x, y, z, r, r * 0.92, n=20))
        sl = loft(f"Sleeve_{'L' if s < 0 else 'R'}", rs, closed_bottom=True)
        finish(sl, mat("coat_wool"), subsurf=1); parts.append(sl)
    # Hood bunched up behind the collar.
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20, ring_count=12, radius=1, location=(0, 0.035, -0.06))
    hood = bpy.context.active_object; hood.name = "Hood"; hood.scale = (0.15, 0.07, 0.11)
    bpy.ops.object.transform_apply(scale=True)
    for v in hood.data.vertices: v.co.z += 0.015 * math.sin(v.co.x * 40)
    finish(hood, mat("coat_wool")); parts.append(hood)
    # A loop of the hanger tape over the hook.
    bpy.ops.mesh.primitive_torus_add(major_radius=0.02, minor_radius=0.004, location=(0, 0.04, 0.0), rotation=(0, math.radians(90), 0))
    loop = bpy.context.active_object; loop.name = "Loop"; finish(loop, mat("coat_wool")); parts.append(loop)
    for p in parts:
        apply_mods(p); uv_project(p, "cube")
    export("HangingCoat", parts)


# ============================================================================= water bottle
def bottle():
    reset()
    # Profile (radius, height) of a 1.5 l bottle, 32 cm tall, ribbed body.
    prof = [(0.0, 0.0), (0.03, 0.002), (0.042, 0.012), (0.045, 0.03)]
    for i in range(9):
        z = 0.04 + i * 0.024
        prof += [(0.045, z), (0.0425, z + 0.006), (0.045, z + 0.012)]
    prof += [(0.045, 0.255), (0.04, 0.27), (0.028, 0.288), (0.016, 0.3), (0.0145, 0.305)]
    rings = [ellipse(0, 0, z, r, r, n=32) for r, z in prof]
    body = loft("Bottle", rings); finish(body, mat("bottle_plastic", (0.75, 0.85, 0.95)))
    label = loft("Label", [ellipse(0, 0, z, 0.0462, 0.0462, n=32) for z in (0.11, 0.2)])
    finish(label, mat("bottle_label", (1, 1, 1)))
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.0165, depth=0.022, location=(0, 0, 0.315))
    cap = bpy.context.active_object; cap.name = "Cap"; finish(cap, mat("bottle_cap", (0.1, 0.3, 0.7)), smooth=False)
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.018, depth=0.004, location=(0, 0, 0.303))
    ring = bpy.context.active_object; ring.name = "SealRing"; finish(ring, mat("bottle_cap"), smooth=False)
    # Bottom cap of the bottle.
    for p in (body, label, cap, ring): uv_project(p, "cyl" if p is label else "cube")
    export("WaterBottle", [body, label, cap, ring])
    # Label texture: a plain spring-water label (fictional brand), wraps once around the bottle.
    from PIL import Image, ImageDraw, ImageFont
    w, h = 1024, 256
    im = Image.new("RGB", (w, h), (235, 240, 245)); d = ImageDraw.Draw(im)
    d.rectangle([0, 0, w, 40], fill=(30, 90, 160)); d.rectangle([0, h - 40, w, h], fill=(30, 90, 160))
    for x0 in (60, 572):
        d.text((x0, 62), "Glenmoor", font=ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSerif-Bold.ttf", 64), fill=(25, 70, 130))
        d.text((x0 + 4, 150), "NATURAL SPRING WATER  1.5L", font=ImageFont.truetype("/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf", 24), fill=(40, 60, 90))
    im.save(os.path.join(OUT, "WaterBottle_Label.png"))


# ============================================================================= mattress
def mattress():
    reset()
    # 0.9 x 1.9 x 0.18 m, long along Y. Sagging in the middle where people have slept, lumpy, corners rounded.
    bpy.ops.mesh.primitive_cube_add(location=(0, 0, 0.09))
    m = bpy.context.active_object; m.name = "Mattress"; m.scale = (0.45, 0.95, 0.09)
    bpy.ops.object.transform_apply(scale=True)
    bev = m.modifiers.new("bevel", 'BEVEL'); bev.width = 0.035; bev.segments = 4
    apply_mods(m)
    sub = m.modifiers.new("sub", 'SUBSURF'); sub.levels = 2; sub.subdivision_type = 'SIMPLE'
    apply_mods(m)
    for v in m.data.vertices:
        x, y, z = v.co
        if z > 0.06:
            sag = 0.035 * math.exp(-((x + 0.05) ** 2) / 0.08 - (y - 0.1) ** 2 / 0.35)
            lump = 0.006 * math.sin(x * 23 + 1.3) * math.sin(y * 17)
            v.co.z -= sag - lump
        v.co.x *= 1 + 0.015 * math.sin(y * 3)
    finish(m, mat("mattress", (0.8, 0.78, 0.7)))
    uv_project(m, "cube")

    # Flat, stained pillow at the head end (+Y).
    bpy.ops.mesh.primitive_cube_add(location=(0.05, 0.72, 0.21))
    p = bpy.context.active_object; p.name = "Pillow"; p.scale = (0.3, 0.19, 0.05); bpy.ops.object.transform_apply(scale=True)
    s = p.modifiers.new("sub", 'SUBSURF'); s.levels = 3; apply_mods(p)
    for v in p.data.vertices:
        v.co.z += -0.025 * (abs(v.co.x) / 0.3) ** 2 + 0.01 * math.sin(v.co.x * 20) * (v.co.z > 0.21)
    p.rotation_euler = (0, 0, math.radians(-6)); bpy.ops.object.transform_apply(rotation=True)
    finish(p, mat("mattress")); uv_project(p, "cube")

    # Blanket: dropped on the bottom two thirds and shoved to one side (cloth simulation).
    bpy.ops.mesh.primitive_grid_add(x_subdivisions=56, y_subdivisions=56, size=1, location=(0.05, -0.5, 0.32))
    b = bpy.context.active_object; b.name = "Blanket"; b.scale = (1.0, 0.85, 1); bpy.ops.object.transform_apply(scale=True)
    b.rotation_euler = (0, 0, math.radians(8)); bpy.ops.object.transform_apply(rotation=True)
    for v in b.data.vertices: v.co.z += 0.06 * math.sin(v.co.x * 9 + 1) * math.cos(v.co.y * 7) + 0.03 * math.sin(v.co.x * 23) * math.sin(v.co.y * 19)
    floor = bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0)); fl = bpy.context.active_object
    for o in (m, p, fl):
        o.modifiers.new("col", 'COLLISION'); o.collision.thickness_outer = 0.006; o.collision.cloth_friction = 8
    cl = b.modifiers.new("cloth", 'CLOTH'); cl.settings.quality = 6; cl.settings.mass = 0.4
    cl.settings.tension_stiffness = 8; cl.settings.bending_stiffness = 0.15
    cl.collision_settings.distance_min = 0.006; cl.collision_settings.use_self_collision = False
    sc = bpy.context.scene; sc.frame_start = 1; sc.frame_end = 90
    cl.point_cache.frame_end = 90
    for f in range(1, 91): sc.frame_set(f)
    bpy.context.view_layer.objects.active = b
    bpy.ops.object.modifier_apply(modifier="cloth")
    for o in (m, p, fl):
        for md in list(o.modifiers): o.modifiers.remove(md)
    bpy.data.objects.remove(fl, do_unlink=True)
    sol = b.modifiers.new("thick", 'SOLIDIFY'); sol.thickness = 0.008; apply_mods(b)
    finish(b, mat("blanket", (0.35, 0.33, 0.3))); uv_project(b, "cube")
    export("OldMattress", [m, p, b])

    # Stained ticking: faded blue-grey stripes, yellow-brown water/sweat stains with darker rims, grime at the edges.
    H = W = 1024
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    base = np.ones((H, W, 3), np.float32) * np.array([0.82, 0.8, 0.72], np.float32)
    stripe = ((xx % 64) < 9) | (((xx + 22) % 64) < 3)
    base[stripe] = base[stripe] * 0.55 + np.array([0.35, 0.4, 0.46], np.float32) * 0.45
    weave = 0.96 + 0.04 * np.sin(xx * 2.1) * np.sin(yy * 2.3)
    base *= weave[..., None]
    for seed, cx, cy, rad, strength in ((1, 380, 520, 230, 0.55), (2, 640, 300, 150, 0.45), (3, 300, 850, 110, 0.5),
                                        (4, 760, 760, 180, 0.35), (5, 520, 150, 90, 0.4)):
        n = smooth_noise(H, W, 64, seed)
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2) / rad + (n - 0.5) * 0.9
        inside = np.clip(1 - d, 0, 1) ** 0.6
        rim = np.exp(-((d - 1.0) ** 2) / 0.004) * (d < 1.15)
        tint = np.array([0.78, 0.62, 0.38], np.float32)
        base = base * (1 - (inside * strength)[..., None] * (1 - tint)) * (1 - (rim * strength * 0.12)[..., None])
    grime = smooth_noise(H, W, 16, 9)
    base *= (0.85 + 0.15 * grime)[..., None]
    save_tex("OldMattress_BaseColor.png", base)


# ============================================================================= phone
def phone():
    reset()
    plastic, keys, cord = mat("phone_plastic", (0.78, 0.72, 0.6)), mat("phone_keys", (0.9, 0.88, 0.82)), mat("phone_cord", (0.7, 0.65, 0.55))
    # Base: 20 x 22 cm, low at the front (keypad, -Y... faces +Y here so that it faces the hallway after export), 7 cm at the back.
    me = bpy.data.meshes.new("Base"); bm = bmesh.new()
    pts = [(-0.1, 0.11, 0), (0.1, 0.11, 0), (0.1, -0.11, 0), (-0.1, -0.11, 0),
           (-0.095, 0.105, 0.035), (0.095, 0.105, 0.035), (0.095, -0.105, 0.07), (-0.095, -0.105, 0.07)]
    v = [bm.verts.new(p) for p in pts]
    for f in ((0, 1, 2, 3), (4, 7, 6, 5), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)): bm.faces.new([v[i] for i in f])
    bm.normal_update(); bm.to_mesh(me); bm.free()
    base = bpy.data.objects.new("PhoneBase", me); bpy.context.scene.collection.objects.link(base)
    bv = base.modifiers.new("bev", 'BEVEL'); bv.width = 0.008; bv.segments = 3
    finish(base, plastic, smooth=False); apply_mods(base)
    parts = [base]
    # Cradle: two forks at the back.
    for x in (-0.07, 0.07):
        bpy.ops.mesh.primitive_cube_add(location=(x, -0.06, 0.08)); c = bpy.context.active_object
        c.scale = (0.02, 0.025, 0.014); bpy.ops.object.transform_apply(scale=True)
        b2 = c.modifiers.new("bev", 'BEVEL'); b2.width = 0.005; b2.segments = 2; apply_mods(c)
        finish(c, plastic, smooth=False); parts.append(c)
    # Keypad: 4 x 3 keys on the sloped front.
    slope = math.atan2(0.035, 0.21)
    for r in range(4):
        for k in range(3):
            y = 0.075 - r * 0.022; x = (k - 1) * 0.026
            z = 0.035 + (0.105 - y) / 0.21 * 0.035 + 0.004
            bpy.ops.mesh.primitive_cube_add(location=(x, y, z), rotation=(slope, 0, 0)); kk = bpy.context.active_object
            kk.scale = (0.009, 0.0075, 0.004); bpy.ops.object.transform_apply(scale=True)
            b3 = kk.modifiers.new("bev", 'BEVEL'); b3.width = 0.002; apply_mods(kk)
            finish(kk, keys, smooth=False); parts.append(kk)
    # Coiled cord from the left side of the base, a few loops hanging over the table edge towards the handset end.
    coil = []
    for i in range(500):
        t = i / 499
        cx = -0.1 - 0.05 * math.sin(t * math.pi)
        cy = -0.02 + t * 0.02
        cz = 0.03 - 0.06 * math.sin(t * math.pi) + 0.02 * t
        a = t * 2 * math.pi * 26
        coil.append((cx + 0.0, cy + 0.006 * math.cos(a), cz + 0.006 * math.sin(a)))
    cu = bpy.data.curves.new("Cord", 'CURVE'); cu.dimensions = '3D'; cu.bevel_depth = 0.0018; cu.bevel_resolution = 2
    sp = cu.splines.new('POLY'); sp.points.add(len(coil) - 1)
    for p, c in zip(sp.points, coil): p.co = (*c, 1)
    co = bpy.data.objects.new("Cord", cu); bpy.context.scene.collection.objects.link(co)
    bpy.context.view_layer.objects.active = co; co.select_set(True); bpy.ops.object.convert(target='MESH')
    co = bpy.context.active_object; finish(co, cord, smooth=True); parts.append(co)
    for p in parts: uv_project(p, "cube")
    export("Phone_Base", parts)

    # Handset: an arched bar (wider than tall) with an earpiece and a mouthpiece cup at each end, cups facing down.
    reset()
    plastic = mat("phone_plastic", (0.78, 0.72, 0.6))
    parts = []
    rings = []
    for t in np.linspace(-1, 1, 21):
        x = t * 0.075
        z = 0.03 + 0.012 * (1 - t * t)                     # arches up in the middle
        ring = []
        for a in np.linspace(0, 2 * math.pi, 20, endpoint=False):
            c, sn = math.cos(a), math.sin(a)
            # rounded rectangle: 4.4 cm wide (Y), 2.2 cm tall (Z)
            ry = 0.022 * np.sign(c) * abs(c) ** 0.45
            rz = 0.011 * np.sign(sn) * abs(sn) ** 0.45
            ring.append((x, ry, z + rz))
        rings.append(ring)
    bar = loft("Bar", rings, closed_bottom=True, closed_top=True)
    finish(bar, plastic); parts.append(bar)
    for sx in (-1, 1):
        # cup: a short wide cylinder, axis tilted down and outwards, joined to the end of the bar
        bpy.ops.mesh.primitive_cylinder_add(vertices=28, radius=0.027, depth=0.028,
            location=(sx * 0.088, 0, 0.022), rotation=(0, math.radians(-sx * 18), 0))
        cup = bpy.context.active_object; cup.name = f"Cup_{sx}"
        bv = cup.modifiers.new("bev", 'BEVEL'); bv.width = 0.006; bv.segments = 3
        finish(cup, plastic, smooth=True); apply_mods(cup); parts.append(cup)
        # speaker / mic holes: a slightly darker disc on the underside
        bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.017, depth=0.002,
            location=(sx * 0.091, 0, 0.0075), rotation=(0, math.radians(-sx * 18), 0))
        grille = bpy.context.active_object; grille.name = f"Grille_{sx}"
        finish(grille, mat("phone_keys", (0.9, 0.88, 0.82)), smooth=False); parts.append(grille)
    for p in parts: uv_project(p, "cube")
    export("Phone_Handset", parts)



coat(); bottle(); mattress(); phone()
print("done")
