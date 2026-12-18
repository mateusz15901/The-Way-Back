"""
Outfit details for the Chapter 1 cast, added on top of the MPFB/MakeHuman characters:

  * texture repaints driven by 3D position (scrubs, V-neck, pockets, undershirt sleeves)
  * conforming decal plates (patches, name tags, badges) with text rendered by Blender
  * reflective bands (garment faces duplicated just above the cloth)
  * small skinned props (stethoscope, lanyard + card, watch, radio, belt, tablet)

Every added object is parented to the character's rig, skinned (weights copied from the nearest
garment/body vertex, or bound to one bone) and named <Name>_Acc_<Part> so the triangle-budget pass
never decimates it. All organisations named here are fictional.
"""
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

TOWN = "ASHBY VALE"


# ============================================================================ basics
def char_name(rig):
    return rig.name


def tex_dir(rig, out_root):
    d = os.path.join(out_root, rig.name, "Textures")
    os.makedirs(d, exist_ok=True)
    return d


def kids(rig):
    return [o for o in bpy.data.objects if o.parent == rig and o.type == 'MESH']


def find_child(rig, key):
    key = key.lower()
    for o in kids(rig):
        if key in o.name.lower() and "_acc_" not in o.name.lower():
            return o
    return None


def bone_pos(rig, name, tail=False):
    b = rig.data.bones[name]
    return rig.matrix_world @ (b.tail_local if tail else b.head_local)


def world_mesh(obj):
    """Evaluated (rest pose) mesh of obj in world space: verts (N,3), tris (M,3), loops (M,3), uv (L,2)."""
    dg = bpy.context.evaluated_depsgraph_get()
    eo = obj.evaluated_get(dg)
    me = eo.to_mesh()
    me.calc_loop_triangles()
    n = len(me.loop_triangles)
    tv = np.empty(n * 3, np.int32)
    tl = np.empty(n * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", tv)
    me.loop_triangles.foreach_get("loops", tl)
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    nr = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("normal", nr)
    uv = None
    if me.uv_layers.active:
        uv = np.empty(len(me.loops) * 2, np.float32)
        me.uv_layers.active.data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
    M = np.array(obj.matrix_world, np.float32)
    co = co.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
    nr = nr.reshape(-1, 3) @ M[:3, :3].T
    nr /= np.maximum(np.linalg.norm(nr, axis=1, keepdims=True), 1e-9)
    eo.to_mesh_clear()
    return co, tv.reshape(-1, 3), tl.reshape(-1, 3), uv, nr


def make_bvh(objs):
    verts, polys, off = [], [], 0
    for o in objs:
        if o is None:
            continue
        co, tv, _, _, _ = world_mesh(o)
        verts += [Vector(v) for v in co]
        polys += [tuple(int(i) + off for i in t) for t in tv]
        off += len(co)
    return BVHTree.FromPolygons(verts, polys)


def surface(bvh, origin, direction):
    """First hit of a ray; returns (point, normal) or (None, None)."""
    hit, nrm, _, _ = bvh.ray_cast(Vector(origin), Vector(direction).normalized(), 2.0)
    return hit, nrm


# ============================================================================ materials & images
def material(name, color, rough=0.6, metal=0.0, image=None, emission=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    if m.node_tree is None:
        try:
            m.use_nodes = True
        except Exception:
            pass
    nt = m.node_tree
    bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    for n in [n for n in nt.nodes if n.type == 'TEX_IMAGE']:
        nt.nodes.remove(n)
    bsdf.inputs["Base Color"].default_value = (*color, 1)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    if emission is not None:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1)
        bsdf.inputs["Emission Strength"].default_value = 1.0
    if image is not None:
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = image
        t.location = (bsdf.location.x - 350, bsdf.location.y)
        nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
    m.diffuse_color = (*color, 1)
    return m


def save_image(name, arr, folder):
    h, w = arr.shape[:2]
    if arr.shape[2] == 3:
        arr = np.concatenate([arr, np.ones((h, w, 1), np.float32)], -1)
    old = bpy.data.images.get(name)
    if old:
        bpy.data.images.remove(old)
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.pixels.foreach_set(np.clip(arr, 0, 1).astype(np.float32).ravel())
    img.filepath_raw = os.path.join(folder, name + ".png")
    img.file_format = 'PNG'
    img.save()
    img.filepath = img.filepath_raw
    return img


def image_array(img):
    w, h = img.size
    return np.array(img.pixels[:], np.float32).reshape(h, w, 4)


def base_color_node(obj):
    for m in obj.data.materials:
        if m and m.node_tree:
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image and n.image.colorspace_settings.name != 'Non-Color' \
                        and "normal" not in n.image.name.lower() and "_ao" not in n.image.name.lower():
                    return n
    return None


def ao_image(obj):
    for m in obj.data.materials:
        if m and m.node_tree:
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image and "_ao" in n.image.name.lower():
                    return n.image
    return None


def noise(h, w, seed, scale=1.0):
    rng = np.random.default_rng(seed)
    a = rng.standard_normal((h, w)).astype(np.float32)
    F = np.fft.rfft2(a)
    fy = np.fft.fftfreq(h)[:, None] * h
    fx = np.fft.rfftfreq(w)[None, :] * w
    r = np.sqrt(fx ** 2 + fy ** 2)
    r[0, 0] = 1
    F *= np.where(r > 4 * scale, 1 / r ** 0.6, 0)
    out = np.fft.irfft2(F, s=(h, w))
    out -= out.mean()
    return out / max(out.std(), 1e-6)


# ============================================================================ texel rasteriser
def texel_map(obj, size):
    """For every texel covered by obj's UVs: world position and normal (rest pose)."""
    W, H = size
    co, tv, tl, uv, nr = world_mesh(obj)
    pos = np.zeros((H, W, 3), np.float32)
    nrm = np.zeros((H, W, 3), np.float32)
    mask = np.zeros((H, W), bool)
    T_uv = uv[tl] * np.array([W, H], np.float32)
    T_co = co[tv]
    T_n = nr[tv]
    for i in range(len(tv)):
        a, b, c = T_uv[i]
        x0 = int(max(math.floor(min(a[0], b[0], c[0])), 0))
        x1 = int(min(math.ceil(max(a[0], b[0], c[0])), W - 1))
        y0 = int(max(math.floor(min(a[1], b[1], c[1])), 0))
        y1 = int(min(math.ceil(max(a[1], b[1], c[1])), H - 1))
        if x1 < x0 or y1 < y0:
            continue
        xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-12:
            continue
        l0 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / d
        l1 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / d
        l2 = 1 - l0 - l1
        inside = (l0 >= -0.02) & (l1 >= -0.02) & (l2 >= -0.02)
        if not inside.any():
            continue
        L = np.stack([l0, l1, l2], -1)[inside]
        yy, xx = (ys[inside] - 0.5).astype(int), (xs[inside] - 0.5).astype(int)
        pos[yy, xx] = L @ T_co[i]
        nrm[yy, xx] = L @ T_n[i]
        mask[yy, xx] = True
    return mask, pos, nrm


def resample(img_arr, W, H):
    h, w = img_arr.shape[:2]
    return img_arr[(np.arange(H) * h // H)][:, (np.arange(W) * w // W)]


# ============================================================================ decal textures (Blender text)
def render_decal(path, w, h, bg, lines, border=None, circle=False, extra=None):
    """Renders a flat decal: lines = [(text, rel_height, (r,g,b), y_offset_rel)], coordinates in units of h."""
    sc = bpy.data.scenes.new("DecalTmp")
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'FLAT'
    sc.display.shading.color_type = 'OBJECT'
    sc.display.shading.show_cavity = False
    sc.display.shading.show_shadows = False
    try:
        sc.view_settings.view_transform = 'Standard'
    except Exception:
        pass
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.resolution_percentage = 100
    sc.render.film_transparent = False
    sc.render.image_settings.file_format = 'PNG'
    aspect = w / h
    made = []

    def add(name, data):
        o = bpy.data.objects.new(name, data)
        sc.collection.objects.link(o)
        made.append(o)
        return o

    def shape(name, sx, sy, z, color):
        me = bpy.data.meshes.new(name)
        if circle:
            n = 64
            vs = [(0, 0, z)] + [(sx * math.cos(2 * math.pi * i / n), sy * math.sin(2 * math.pi * i / n), z) for i in range(n)]
            fs = [(0, i + 1, (i + 1) % n + 1) for i in range(n)]
        else:
            vs = [(-sx, -sy, z), (sx, -sy, z), (sx, sy, z), (-sx, sy, z)]
            fs = [(0, 1, 2, 3)]
        me.from_pydata(vs, [], fs)
        o = add(name, me)
        o.color = (*color, 1)
    shape("Back", aspect, 1, -0.02, (0, 0, 0) if circle else (border or bg))
    if border:
        shape("Border", aspect, 1, -0.015, border)
        shape("Bg", aspect * (1 - 0.08 / aspect), 0.92, -0.01, bg)
    else:
        shape("Bg", aspect, 1, -0.01, bg)
    for text, rel, col, yo in lines:
        cu = bpy.data.curves.new("T", 'FONT')
        cu.body = text
        cu.align_x = 'CENTER'
        cu.align_y = 'CENTER'
        cu.size = rel * 2
        t = add("Txt", cu)
        t.location = (0, yo * 2, 0)
        t.color = (*col, 1)
    if extra:
        extra(sc, add)
    cam_d = bpy.data.cameras.new("DecalCam")
    cam_d.type = 'ORTHO'
    cam_d.ortho_scale = 2 * max(aspect, 1)
    cam = add("DecalCam", cam_d)
    cam.location = (0, 0, 5)
    sc.camera = cam
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True, scene=sc.name)
    for o in made:
        d = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        if isinstance(d, bpy.types.Curve):
            bpy.data.curves.remove(d)
        elif isinstance(d, bpy.types.Mesh):
            bpy.data.meshes.remove(d)
        elif isinstance(d, bpy.types.Camera):
            bpy.data.cameras.remove(d)
    bpy.data.scenes.remove(sc)
    img = bpy.data.images.load(path, check_existing=False)
    img.name = os.path.splitext(os.path.basename(path))[0]
    return img


# ============================================================================ skinning helpers
# Chest/back props must not follow the arms when the arms are posed.
TORSO = ("pelvis", "spine_", "neck_", "Head", "clavicle_")


class WeightSource:
    """Nearest-vertex weight lookup over the character's garments/body (world space, rest pose)."""

    def __init__(self, objs, allow=None):
        self.items = []
        pts = []
        for o in objs:
            if o is None:
                continue
            names = {g.index: g.name for g in o.vertex_groups}
            M = o.matrix_world
            for v in o.data.vertices:
                ws = [(names[g.group], g.weight) for g in v.groups if g.weight > 0.01 and g.group in names]
                if allow is not None:
                    ws = [(n, w) for n, w in ws if n.startswith(allow)]
                    tot = sum(w for _, w in ws)
                    ws = [(n, w / tot) for n, w in ws] if tot > 0 else []
                if ws:
                    pts.append(M @ v.co)
                    self.items.append(ws)
        self.kd = KDTree(len(pts))
        for i, p in enumerate(pts):
            self.kd.insert(p, i)
        self.kd.balance()

    def weights(self, p):
        _, i, _ = self.kd.find(Vector(p))
        return self.items[i]


def finish_object(rig, name, me, mats, weights=None, bone=None, smooth=False):
    """Links a world-space mesh as a skinned child of the rig."""
    ob = bpy.data.objects.new(f"{rig.name}_Acc_{name}", me)
    coll = rig.users_collection[0]
    coll.objects.link(ob)
    for m in mats:
        me.materials.append(m)
    ob.parent = rig
    ob.matrix_parent_inverse = rig.matrix_world.inverted()
    if bone:
        g = ob.vertex_groups.new(name=bone)
        g.add(list(range(len(me.vertices))), 1.0, 'REPLACE')
    elif weights:
        groups = {}
        for v in me.vertices:
            for gname, w in weights.weights(v.co):
                if gname not in groups:
                    groups[gname] = ob.vertex_groups.new(name=gname)
                groups[gname].add([v.index], w, 'REPLACE')
    mod = ob.modifiers.new("Armature", 'ARMATURE')
    mod.object = rig
    for p in me.polygons:
        p.use_smooth = smooth
    return ob


def mesh_from(name, verts, faces, uvs=None, mat_idx=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], [tuple(f) for f in faces])
    if uvs is not None:
        layer = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            for li, vi in zip(poly.loop_indices, poly.vertices):
                layer.data[li].uv = uvs[vi]
    if mat_idx is not None:
        for poly, mi in zip(me.polygons, mat_idx):
            poly.material_index = mi
    me.validate()
    me.update()
    return me


def box_mesh(center, axes, size, verts, faces, uvs, mi=None, mat=0):
    """Appends an oriented box; axes = (X, Y, Z) unit vectors."""
    c = Vector(center)
    X, Y, Z = [Vector(a) for a in axes]
    hx, hy, hz = [s / 2 for s in size]
    base = len(verts)
    for sx, sy, sz in ((-1, -1, -1), (1, -1, -1), (1, 1, -1), (-1, 1, -1), (-1, -1, 1), (1, -1, 1), (1, 1, 1), (-1, 1, 1)):
        verts.append(c + X * sx * hx + Y * sy * hy + Z * sz * hz)
        uvs.append((0.5 + 0.5 * sx, 0.5 + 0.5 * sz))
    for f in ((0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)):
        faces.append(tuple(base + i for i in f))
        if mi is not None:
            mi.append(mat)


def tube_mesh(points, radius, verts, faces, uvs, mi=None, mat=0, sides=8):
    pts = [Vector(p) for p in points]
    base = len(verts)
    prev = None
    for k, p in enumerate(pts):
        t = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        ref = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
        a = t.cross(ref).normalized() if prev is None else (prev - prev.dot(t) * t).normalized()
        b = t.cross(a)
        prev = a
        for s in range(sides):
            ang = 2 * math.pi * s / sides
            verts.append(p + (a * math.cos(ang) + b * math.sin(ang)) * radius)
            uvs.append((s / sides, k / max(len(pts) - 1, 1)))
    for k in range(len(pts) - 1):
        for s in range(sides):
            a0 = base + k * sides + s
            a1 = base + k * sides + (s + 1) % sides
            faces.append((a0, a1, a1 + sides, a0 + sides))
            if mi is not None:
                mi.append(mat)


def disc_mesh(center, normal, radius, verts, faces, uvs, mi=None, mat=0, n=16, thick=0.004):
    c, N = Vector(center), Vector(normal).normalized()
    ref = Vector((0, 0, 1)) if abs(N.z) < 0.9 else Vector((1, 0, 0))
    a = N.cross(ref).normalized()
    b = N.cross(a)
    for side in (0, 1):
        cc = c + N * (thick if side else 0)
        ci = len(verts)
        verts.append(cc)
        uvs.append((0.5, 0.5))
        for i in range(n):
            ang = 2 * math.pi * i / n
            verts.append(cc + (a * math.cos(ang) + b * math.sin(ang)) * radius)
            uvs.append((0.5 + 0.5 * math.cos(ang), 0.5 + 0.5 * math.sin(ang)))
        for i in range(n):
            f = (ci, ci + 1 + i, ci + 1 + (i + 1) % n)
            faces.append(f if side else tuple(reversed(f)))
            if mi is not None:
                mi.append(mat)
    o0, o1 = len(verts) - 2 * (n + 1) + 1, len(verts) - n
    for i in range(n):
        faces.append((o0 + i, o0 + (i + 1) % n, o1 + (i + 1) % n, o1 + i))
        if mi is not None:
            mi.append(mat)


# ============================================================================ decal plates on the body
def decal_plate(rig, name, bvh, weights, center, out, up, w, h, image_mat, circle=False, offset=0.004, n=8, shield=False):
    """A thin plate projected onto the surface along -out, UV 0..1 across the decal."""
    out = Vector(out).normalized()
    up = Vector(up)
    u = up.cross(out).normalized()
    v = out.cross(u).normalized()
    c = Vector(center)
    verts, faces, uvs = [], [], []
    grid = {}
    for j in range(n + 1):
        for i in range(n + 1):
            s, t = i / n, j / n
            if circle and (s - 0.5) ** 2 + (t - 0.5) ** 2 > 0.25 + 1e-6:
                # pull outside grid points onto the circle edge
                ang = math.atan2(t - 0.5, s - 0.5)
                s, t = 0.5 + 0.5 * math.cos(ang), 0.5 + 0.5 * math.sin(ang)
            if shield:
                # shield: narrows towards the bottom point
                k = 1.0 if t > 0.45 else 0.25 + 0.75 * (t / 0.45)
                s = 0.5 + (s - 0.5) * k
            p = c + u * (s - 0.5) * w + v * (t - 0.5) * h
            hit, _ = surface(bvh, p + out * 0.25, -out)
            depth = (hit - p).dot(out) if hit is not None else None
            grid[i, j] = len(verts)
            verts.append((p, depth))
            uvs.append((s, t))
    # Smooth out misses and stray hits (another surface, a gap): clamp each depth near the median.
    ds = sorted(d for _, d in verts if d is not None)
    med = ds[len(ds) // 2] if ds else 0.0
    verts = [p + out * ((d if d is not None and abs(d - med) < 0.025 else med) + offset) for p, d in verts]
    for j in range(n):
        for i in range(n):
            faces.append((grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1]))
    me = mesh_from(name, verts, faces, uvs)
    return finish_object(rig, name, me, [image_mat], weights=weights, smooth=True)


def band(rig, garment, name, select, offset, mat, cuts=()):
    """Duplicates the garment faces chosen by select(local_centroid, normal) and lifts them by offset.
    cuts: (point, normal) planes in character-local space; the copy is sliced along them first so
    the band gets straight, clean edges instead of following the garment's triangles."""
    me = garment.data.copy()
    bm = bmesh.new()
    bm.from_mesh(me)
    M = garment.matrix_world
    R = M.to_3x3()
    origin = rig.location
    Minv = M.inverted()
    for cp, cn in cuts:
        co = Minv @ (Vector(cp) + origin)
        no = (Minv.to_3x3() @ Vector(cn)).normalized()
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=co, plane_no=no)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bm.normal_update()
    dead = [f for f in bm.faces if not select(M @ f.calc_center_median() - origin, (R @ f.normal).normalized())]
    bmesh.ops.delete(bm, geom=dead, context='FACES')
    bm.normal_update()
    for vtx in bm.verts:
        vtx.co += vtx.normal * offset
    bm.to_mesh(me)
    bm.free()
    if me.shape_keys:
        pass
    ob = garment.copy()
    ob.data = me
    ob.name = f"{rig.name}_Acc_{name}"
    rig.users_collection[0].objects.link(ob)
    if ob.data.shape_keys:
        ob.shape_key_clear()
    me.materials.clear()
    me.materials.append(mat)
    for m in [m for m in ob.modifiers if m.type != 'ARMATURE']:
        ob.modifiers.remove(m)
    return ob


# ============================================================================ landmarks
class Body:
    def __init__(self, rig):
        self.rig = rig
        o = rig.location
        bp = lambda n, t=False: bone_pos(rig, n, t) - o
        self.pelvis = bp("pelvis")
        self.spine3 = bp("spine_03")
        self.neck = bp("neck_01")
        self.head = bp("Head")
        self.arm = {s: (bp(f"upperarm_{s}"), bp(f"lowerarm_{s}"), bp(f"hand_{s}")) for s in "lr"}
        self.thigh = {s: (bp(f"thigh_{s}"), bp(f"calf_{s}")) for s in "lr"}
        # +X is the character's left in Blender (it faces -Y)
        self.left_sign = 1.0 if self.arm["l"][0].x > 0 else -1.0

    def w(self, p):
        return Vector(p) + self.rig.location


def neck_ring(B, bvh, z, lift):
    """Points on the body surface around the back half of the neck (character-local), sorted by x."""
    pts = []
    for k in range(13):
        ang = math.radians(-115 + k * (230 / 12))      # 0 deg = straight back (+Y)
        d = Vector((math.sin(ang), math.cos(ang), 0))
        centre = Vector((B.neck.x, B.neck.y, z))
        hit, _ = surface(bvh, B.w(centre + d * 0.35), -d)
        p = (hit - B.rig.location) if hit is not None else centre + d * 0.07
        pts.append(p + d * lift)
    pts.sort(key=lambda p: p.x)
    return pts


def arm_param(P, a, b):
    """Projection parameter t along segment a->b and distance from it, vectorised over P (...,3)."""
    a, b = np.array(a), np.array(b)
    d = b - a
    t = ((P - a) @ d) / max(d @ d, 1e-9)
    q = a + np.clip(t, 0, 1)[..., None] * d
    return t, np.linalg.norm(P - q, axis=-1)


# ============================================================================ the outfits
def fabric_shade(H, W, seed, ao=None):
    s = 1.0 + 0.035 * noise(H, W, seed, 1.5)
    if ao is not None:
        s *= 0.55 + 0.45 * resample(ao, W, H)[..., 0]
    return s[..., None]


def rect_rule(P, N, cx, cz, w, h, front=True, side=None):
    """Mask of a rectangle on the front (or a side) of the body, plus its 4 mm stitch outline."""
    if side is None:
        facing = (N[..., 1] < -0.25) if front else (N[..., 1] > 0.25)
        dx, dz = np.abs(P[..., 0] - cx), np.abs(P[..., 2] - cz)
    else:
        facing = (N[..., 0] * side > 0.45)
        dx, dz = np.abs(P[..., 1] - cx), np.abs(P[..., 2] - cz)
    inside = facing & (dx <= w / 2) & (dz <= h / 2)
    edge = inside & ((dx > w / 2 - 0.005) | (dz > h / 2 - 0.005))
    top = inside & (P[..., 2] > cz + h / 2 - 0.012)
    return inside, edge, top


def nurse(rig, out_root, ctx):
    B = Body(rig)
    td = tex_dir(rig, out_root)
    L = B.left_sign
    garment = find_child(rig, "casualsuit")
    body = find_child(rig, "_Body")
    teal = np.array([0x2E, 0x8F, 0xA6], np.float32) / 255
    white = np.array([0.93, 0.94, 0.95], np.float32)
    zn = B.neck.z

    # --- scrubs: repaint the tee + jeans texture by 3D position
    node = base_color_node(garment)
    W, H = node.image.size
    mask, Pw, N = texel_map(garment, (W, H))
    P = Pw - np.array(rig.location)
    arr = image_array(node.image)
    shade = fabric_shade(H, W, 11, image_array(ao_image(garment)) if ao_image(garment) else None)
    col = teal[None, None, :] * shade
    # V-neck showing a white undershirt
    vd, vw = 0.15, 0.085
    vz = zn + 0.06 - vd
    inv = (P[..., 2] > vz) & (np.abs(P[..., 0]) < vw * (P[..., 2] - vz) / vd) & (P[..., 1] < B.neck.y + 0.02)
    edge = (P[..., 2] > vz - 0.012) & (np.abs(P[..., 0]) < vw * (P[..., 2] - vz + 0.012) / vd + 0.012) & \
           (P[..., 1] < B.neck.y + 0.02) & ~inv
    col[inv] = white[None, :] * shade[inv]
    col[edge] *= 0.82
    # pockets: chest (character's left), two lower patch pockets, cargo pockets on both thighs
    pockets = [rect_rule(P, N, L * 0.095, B.spine3.z + 0.0, 0.10, 0.11),
               rect_rule(P, N, 0.115, B.pelvis.z + 0.10, 0.15, 0.15),
               rect_rule(P, N, -0.115, B.pelvis.z + 0.10, 0.15, 0.15)]
    for s in "lr":
        hip, knee = B.thigh[s]
        sgn = 1 if hip.x > 0 else -1
        pockets.append(rect_rule(P, N, hip.y, (hip.z + knee.z) / 2 - 0.02, 0.15, 0.17, side=sgn))
    for inside, e, top in pockets:
        col[inside] *= 0.95
        col[top] *= 0.86
        col[e] *= 0.72
    arr[..., :3] = np.where(mask[..., None], col, arr[..., :3])
    node.image = save_image(f"{rig.name}_Scrubs_BaseColor", arr, td)

    # --- body: white long-sleeve undershirt on the arms and neckline
    bnode = base_color_node(body)
    W2, H2 = bnode.image.size
    m2, Pw2, N2 = texel_map(body, (W2, H2))
    P2 = Pw2 - np.array(rig.location)
    sk = image_array(bnode.image)
    sleeve = np.zeros(m2.shape, bool)
    for s in "lr":
        sh, el, ha = [np.array(v) for v in B.arm[s]]
        t1, d1 = arm_param(P2, sh, el)
        t2, d2 = arm_param(P2, el, ha)
        sleeve |= ((t1 > 0.1) & (t1 <= 1) & (d1 < 0.09)) | ((t2 >= 0) & (t2 < 0.93) & (d2 < 0.07))
    neckline = (P2[..., 2] > vz - 0.01) & (P2[..., 2] < zn - 0.005) & (P2[..., 1] < B.neck.y + 0.03) & \
               (np.abs(P2[..., 0]) < vw * (P2[..., 2] - vz) / vd + 0.03)
    cuff = np.zeros(m2.shape, bool)
    for s in "lr":
        el, ha = [np.array(v) for v in B.arm[s][1:]]
        t2, d2 = arm_param(P2, el, ha)
        cuff |= (t2 > 0.86) & (t2 < 0.93) & (d2 < 0.07)
    shade2 = 1.0 + 0.03 * noise(H2, W2, 12, 1.5)[..., None]
    paint = m2 & (sleeve | neckline)
    sk[..., :3] = np.where(paint[..., None], white[None, None, :] * shade2 * np.where(cuff[..., None], 0.9, 1.0), sk[..., :3])
    bnode.image = save_image(f"{rig.name}_Skin_Undershirt_BaseColor", sk, td)

    bvh = make_bvh([garment, body])
    ws = WeightSource([garment, body], allow=TORSO)
    ws_arm = WeightSource([garment, body])

    stethoscope(rig, B, bvh, ws, zn - 0.015)

    # --- smartwatch on the left wrist
    s = "l" if B.left_sign > 0 else "r"
    el, ha = B.arm[s][1], B.arm[s][2]
    axis = (ha - el).normalized()
    wp = el + (ha - el) * 0.9
    out = Vector((L, 0, 0))
    out = (out - out.dot(axis) * axis).normalized()
    side = axis.cross(out).normalized()
    verts, faces, uvs, mi = [], [], [], []
    hit, _ = surface(bvh, B.w(wp + out * 0.3), -out)
    face_c = (hit if hit is not None else B.w(wp + out * 0.03)) + out * 0.006
    box_mesh(face_c, (axis, side, out), (0.042, 0.036, 0.011), verts, faces, uvs, mi, 0)
    ring_pts = []
    for k in range(13):
        ang = 2 * math.pi * k / 12
        d = out * math.cos(ang) + side * math.sin(ang)
        h, _ = surface(bvh, B.w(wp + d * 0.3), -d)
        ring_pts.append((h if h is not None else B.w(wp + d * 0.03)) + d * 0.003)
    for k in range(12):
        a0, a1 = ring_pts[k], ring_pts[k + 1]
        base = len(verts)
        for p in (a0 - axis * 0.011, a1 - axis * 0.011, a1 + axis * 0.011, a0 + axis * 0.011):
            verts.append(p)
            uvs.append((0, 0))
        faces.append((base, base + 1, base + 2, base + 3))
        mi.append(0)
    me = mesh_from("Smartwatch", verts, faces, uvs, mi)
    finish_object(rig, "Smartwatch", me, [material("M_Watch", (0.02, 0.02, 0.022), 0.35)], bone=f"lowerarm_{s}")

    # --- hospital ID badge on a clip at the chest (right chest, opposite the pocket)
    img = render_decal(os.path.join(td, f"{rig.name}_IDBadge.png"), 256, 384, (0.95, 0.96, 0.97),
                       [(f"{TOWN}", 0.07, (0.1, 0.3, 0.45), 0.40), ("GENERAL HOSPITAL", 0.055, (0.1, 0.3, 0.45), 0.30),
                        ("S. ADEYEMI", 0.08, (0.05, 0.05, 0.06), -0.18), ("REGISTERED NURSE", 0.05, (0.2, 0.2, 0.22), -0.30),
                        ("ED  0417", 0.05, (0.6, 0.1, 0.1), -0.40)],
                       extra=lambda sc, add: _photo_block(sc, add, (0.0, 0.10), 0.42, 0.42))
    decal_plate(rig, "IDBadge", bvh, ws, Vector(B.w((-L * 0.10, B.spine3.y - 0.2, B.spine3.z + 0.03))),
                (0, -1, 0), (0, 0, 1), 0.054, 0.082, material(f"M_{rig.name}_IDBadge", (1, 1, 1), 0.4, image=img),
                offset=0.006, n=4)

    # --- tablet held in the right hand (separate object, hide it in Unity if not needed)
    s = "r" if B.left_sign > 0 else "l"
    ha = B.arm[s][2]
    verts, faces, uvs, mi = [], [], [], []
    tp = B.w(ha + Vector((0, -0.05, -0.10)))
    box_mesh(tp, (Vector((0, 1, 0)), Vector((1 if ha.x > 0 else -1, 0, 0)), Vector((0, 0, 1))), (0.17, 0.009, 0.24),
             verts, faces, uvs, mi, 0)
    box_mesh(tp + Vector((0.0055 if ha.x > 0 else -0.0055, 0, 0)), (Vector((0, 1, 0)), Vector((1 if ha.x > 0 else -1, 0, 0)), Vector((0, 0, 1))),
             (0.15, 0.002, 0.21), verts, faces, uvs, mi, 1)
    me = mesh_from("Tablet", verts, faces, uvs, mi)
    tab = finish_object(rig, "Tablet", me, [material("M_Tablet", (0.02, 0.02, 0.022), 0.6),
                                            material("M_TabletScreen", (0.01, 0.015, 0.02), 0.1, emission=(0.04, 0.07, 0.1))],
                        bone=f"hand_{s}")
    tab.name = f"{rig.name}_Prop_Tablet"


def stethoscope(rig, B, bvh, ws, zr, lift=0.014):
    """Round the back of the neck, both ends hanging down the front: tubing, chest piece, earpieces."""
    ring = neck_ring(B, bvh, zr, lift)
    ends = {}
    for side in (-1, 1):
        end = []
        for k, dz in enumerate((0.05, 0.10, 0.15, 0.20, 0.25)):
            x = side * (0.078 + 0.008 * k)
            hit, _ = surface(bvh, B.w(Vector((x, B.neck.y - 0.4, zr - dz))), Vector((0, 1, 0)))
            p = (hit - rig.location) if hit is not None else Vector((x, B.neck.y - 0.12, zr - dz))
            end.append(p + Vector((0, -0.014, 0)))
        ends[side] = end
    path = list(reversed(ends[-1])) + ring + ends[1]
    verts, faces, uvs, mi = [], [], [], []
    tube_mesh([B.w(p) for p in path], 0.0085, verts, faces, uvs, mi, 0, sides=10)
    # chest piece: chrome bell on a short stem
    c = B.w(path[0])
    stem = c + Vector((0, -0.004, -0.022))
    tube_mesh([c, stem], 0.005, verts, faces, uvs, mi, 1, sides=8)
    disc_mesh(stem + Vector((0, -0.004, -0.018)), Vector((0, -1, 0)), 0.026, verts, faces, uvs, mi, 1, thick=0.013)
    # earpieces: chrome Y with black tips
    e = B.w(path[-1])
    for sx in (-1, 1):
        a = e + Vector((0, -0.003, -0.012))
        b = e + Vector((sx * 0.016, -0.006, -0.05))
        t = e + Vector((sx * 0.022, -0.004, -0.085))
        tube_mesh([e, a, b, t], 0.0035, verts, faces, uvs, mi, 1, sides=6)
        disc_mesh(t + Vector((0, 0, -0.006)), Vector((0, 0, -1)), 0.0065, verts, faces, uvs, mi, 0, n=10, thick=0.009)
    me = mesh_from("Stethoscope", verts, faces, uvs, mi)
    return finish_object(rig, "Stethoscope", me, [material("M_Stethoscope_Tube", (0.16, 0.17, 0.19), 0.45),
                                                  material("M_Chrome", (0.85, 0.85, 0.87), 0.12, 1.0)],
                         weights=ws, smooth=True)


def id_badge(rig, B, bvh, ws, td, lines, at, colour=(0.95, 0.96, 0.97)):
    img = render_decal(os.path.join(td, f"{rig.name}_IDBadge.png"), 256, 384, colour, lines,
                       extra=lambda sc, add: _photo_block(sc, add, (0.0, 0.10), 0.42, 0.42))
    return decal_plate(rig, "IDBadge", bvh, ws, at, (0, -1, 0), (0, 0, 1), 0.054, 0.082,
                       material(f"M_{rig.name}_IDBadge", (1, 1, 1), 0.4, image=img), offset=0.006, n=4)


def _photo_block(sc, add, centre, w, h):
    me = bpy.data.meshes.new("Photo")
    x, y = centre
    me.from_pydata([(x - w / 2, y - h / 2, 0.005), (x + w / 2, y - h / 2, 0.005),
                    (x + w / 2, y + h / 2, 0.005), (x - w / 2, y + h / 2, 0.005)], [], [(0, 1, 2, 3)])
    o = add("Photo", me)
    o.color = (0.55, 0.62, 0.7, 1)


def _belt(rig, B, bvh, ws, z, name, col):
    verts, faces, uvs, mi = [], [], [], []
    top, bot = [], []
    n = 28
    for k in range(n):
        ang = 2 * math.pi * k / n
        d = Vector((math.cos(ang), math.sin(ang), 0))
        c = Vector((B.pelvis.x, B.pelvis.y, z))
        hit, _ = surface(bvh, B.w(c + d * 0.5), -d)
        p = (hit if hit is not None else B.w(c + d * 0.17)) + d * 0.006
        top.append(p + Vector((0, 0, 0.022)))
        bot.append(p - Vector((0, 0, 0.022)))
    for k in range(n):
        verts += [bot[k], top[k]]
        uvs += [(k / n, 0), (k / n, 1)]
    for k in range(n):
        a, b = 2 * k, 2 * ((k + 1) % n)
        faces.append((a, b, b + 1, a + 1))
        mi.append(0)
    # buckle and two pouches
    front = Vector((0, -1, 0))
    hb, _ = surface(bvh, B.w(Vector((B.pelvis.x, B.pelvis.y - 0.5, z))), Vector((0, 1, 0)))
    if hb is not None:
        box_mesh(hb + front * 0.01, (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (0.06, 0.012, 0.05), verts, faces, uvs, mi, 1)
    for sx in (1, -1):
        d = Vector((sx * 0.9, -0.3, 0)).normalized()
        hp, _ = surface(bvh, B.w(Vector((B.pelvis.x, B.pelvis.y, z)) + d * 0.5), -d)
        if hp is not None:
            box_mesh(hp + d * 0.022, (Vector((-d.y, d.x, 0)), d, Vector((0, 0, 1))), (0.075, 0.04, 0.085), verts, faces, uvs, mi, 0)
    me = mesh_from(name, verts, faces, uvs, mi)
    return finish_object(rig, name, me, [material("M_Belt", col, 0.55), material("M_Buckle", (0.55, 0.55, 0.57), 0.3, 1.0)], weights=ws)


def _radio(rig, B, bvh, at, name):
    verts, faces, uvs, mi = [], [], [], []
    hit, nrm = surface(bvh, B.w(at + Vector((0, -0.4, 0))), Vector((0, 1, 0)))
    c = (hit if hit is not None else B.w(at)) + Vector((0, -0.022, 0))
    box_mesh(c, (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (0.055, 0.03, 0.105), verts, faces, uvs, mi, 0)
    tube_mesh([c + Vector((0.017, 0, 0.052)), c + Vector((0.017, 0, 0.11))], 0.005, verts, faces, uvs, mi, 0, sides=6)
    box_mesh(c + Vector((0, -0.016, 0.02)), (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((0, 0, 1))), (0.04, 0.003, 0.03), verts, faces, uvs, mi, 1)
    me = mesh_from(name, verts, faces, uvs, mi)
    return finish_object(rig, name, me, [material("M_Radio", (0.03, 0.03, 0.03), 0.5),
                                         material("M_RadioScreen", (0.05, 0.12, 0.08), 0.2, emission=(0.05, 0.25, 0.1))],
                         bone="spine_03")


def _arm_patches(rig, B, bvh, ws, img_mat, name, d=0.085):
    for s in "lr":
        sh, el, _ = B.arm[s]
        axis = (el - sh).normalized()
        c = sh + (el - sh) * 0.28
        out = Vector((1 if sh.x > 0 else -1, 0, 0))
        out = (out - out.dot(axis) * axis).normalized()
        decal_plate(rig, f"{name}_{s.upper()}", bvh, ws, B.w(c), out, -axis, d, d, img_mat, circle=True, n=8)


def paramedic(rig, out_root, ctx):
    B = Body(rig)
    td = tex_dir(rig, out_root)
    L = B.left_sign
    garment = find_child(rig, "casualsuit")
    body = find_child(rig, "_Body")
    bvh = make_bvh([garment, body])
    ws = WeightSource([garment, body], allow=TORSO)
    ws_arm = WeightSource([garment, body])
    service = f"{TOWN} AMBULANCE SERVICE"

    # reflective bands: yellow with a silver centre, around both arms and the lower torso
    yellow = material("M_HiVis_Yellow", (0.85, 0.9, 0.12), 0.5, emission=(0.12, 0.13, 0.0))
    silver = material("M_Reflective_Silver", (0.8, 0.82, 0.84), 0.25, 0.6)
    arms = {s: [np.array(v) for v in B.arm[s]] for s in "lr"}

    def on_arm(p, lo, hi):
        P = np.array(p)
        for s in "lr":
            sh, el, ha = arms[s]
            t1, d1 = arm_param(P, sh, el)
            t2, d2 = arm_param(P, el, ha)
            if (lo[0] <= t1 <= lo[1] and d1 < 0.11) or (hi[0] <= t2 <= hi[1] and d2 < 0.09):
                return True
        return False

    def torso(p, z0, z1):
        P = np.array(p)
        for s in "lr":
            sh, el, _ = arms[s]
            t1, d1 = arm_param(P, sh, el)
            if 0.0 < t1 <= 1 and d1 < 0.08:
                return False
        return z0 <= p.z <= z1 and abs(p.x) < 0.3

    z0 = B.pelvis.z + 0.10
    up = Vector((0, 0, 1))

    def zc(*zs):
        return [(Vector((0, 0, z)), up) for z in zs]

    def arm_cuts(lo, hi):
        out = []
        for s in "lr":
            sh, el, ha = [Vector(v) for v in B.arm[s]]
            for a, b, ts in ((sh, el, lo), (el, ha, hi)):
                d = (b - a).normalized()
                out += [(a + (b - a) * t, d) for t in ts]
        return out

    def inside(t, rng):
        return rng[0] - 1e-3 <= t <= rng[1] + 1e-3

    band(rig, garment, "HiVis_Torso", lambda p, n: torso(p, z0, z0 + 0.05), 0.004, yellow, cuts=zc(z0, z0 + 0.05))
    band(rig, garment, "Reflective_Torso", lambda p, n: torso(p, z0 + 0.016, z0 + 0.034), 0.0065, silver,
         cuts=zc(z0 + 0.016, z0 + 0.034))
    band(rig, garment, "HiVis_Arms", lambda p, n: on_arm(p, (0.52, 0.62), (0.45, 0.55)), 0.004, yellow,
         cuts=arm_cuts((0.52, 0.62), (0.45, 0.55)))
    band(rig, garment, "Reflective_Arms", lambda p, n: on_arm(p, (0.555, 0.585), (0.485, 0.515)), 0.0065, silver,
         cuts=arm_cuts((0.555, 0.585), (0.485, 0.515)))

    green = (0.015, 0.07, 0.03)
    back = render_decal(os.path.join(td, f"{rig.name}_Patch_Back.png"), 1024, 256, green,
                        [("PARAMEDIC", 0.5, (0.95, 0.95, 0.9), 0.05)], border=(0.85, 0.9, 0.15))
    decal_plate(rig, "Patch_Back", bvh, ws, B.w(Vector((0, B.spine3.y + 0.3, B.spine3.z + 0.03))), (0, 1, 0), (0, 0, 1),
                0.30, 0.075, material(f"M_{rig.name}_PatchBack", (1, 1, 1), 0.6, image=back), n=10, offset=0.009)
    chest = render_decal(os.path.join(td, f"{rig.name}_Patch_Chest.png"), 512, 128, green,
                         [("PARAMEDIC", 0.5, (0.95, 0.95, 0.9), 0.05)], border=(0.85, 0.9, 0.15))
    decal_plate(rig, "Patch_Chest", bvh, ws, B.w(Vector((-L * 0.10, B.spine3.y - 0.3, B.spine3.z + 0.05))), (0, -1, 0), (0, 0, 1),
                0.11, 0.028, material(f"M_{rig.name}_PatchChest", (1, 1, 1), 0.6, image=chest), n=6, offset=0.007)
    tag = render_decal(os.path.join(td, f"{rig.name}_NameTag.png"), 512, 128, (0.04, 0.04, 0.05),
                       [("R. DAWSON", 0.42, (0.95, 0.95, 0.95), 0.12), ("PARAMEDIC  #3108", 0.22, (0.85, 0.9, 0.2), -0.28)])
    decal_plate(rig, "NameTag", bvh, ws, B.w(Vector((L * 0.10, B.spine3.y - 0.3, B.spine3.z + 0.05))), (0, -1, 0), (0, 0, 1),
                0.085, 0.022, material(f"M_{rig.name}_NameTag", (1, 1, 1), 0.4, image=tag), n=4)
    sh_img = render_decal(os.path.join(td, f"{rig.name}_Patch_Shoulder.png"), 256, 256, green,
                          [(TOWN, 0.13, (0.95, 0.95, 0.9), 0.30), ("+", 0.6, (0.85, 0.9, 0.15), 0.0),
                           ("AMBULANCE", 0.11, (0.95, 0.95, 0.9), -0.30)], border=(0.85, 0.9, 0.15), circle=True)
    _arm_patches(rig, B, bvh, ws_arm, material(f"M_{rig.name}_PatchShoulder", (1, 1, 1), 0.6, image=sh_img), "Patch_Shoulder")
    _radio(rig, B, bvh, Vector((L * 0.14, B.spine3.y, B.neck.z - 0.07)), "Radio")
    _belt(rig, B, bvh, ws, B.pelvis.z + 0.045, "UtilityBelt", (0.03, 0.03, 0.03))


def police(rig, out_root, ctx):
    B = Body(rig)
    td = tex_dir(rig, out_root)
    L = B.left_sign
    garment = find_child(rig, "casualsuit")
    body = find_child(rig, "_Body")
    bvh = make_bvh([garment, body])
    ws = WeightSource([garment, body], allow=TORSO)
    ws_arm = WeightSource([garment, body])
    navy = (0.012, 0.018, 0.05)
    force = f"{TOWN} POLICE"

    shield = render_decal(os.path.join(td, f"{rig.name}_ChestBadge.png"), 256, 320, (0.72, 0.72, 0.74),
                          [("POLICE", 0.09, (0.08, 0.1, 0.2), 0.22), ("*", 0.35, (0.08, 0.1, 0.2), -0.02),
                           (TOWN, 0.06, (0.08, 0.1, 0.2), -0.26)], border=(0.55, 0.55, 0.58))
    decal_plate(rig, "ChestBadge", bvh, ws, B.w(Vector((L * 0.10, B.spine3.y - 0.3, B.spine3.z + 0.06))), (0, -1, 0), (0, 0, 1),
                0.055, 0.068, material(f"M_{rig.name}_ChestBadge", (1, 1, 1), 0.25, 0.8, image=shield),
                n=6, shield=True, offset=0.006)
    ep = render_decal(os.path.join(td, f"{rig.name}_Epaulette.png"), 512, 192, navy,
                      [("AV 2417", 0.45, (0.92, 0.92, 0.92), 0.0)], border=(0.75, 0.75, 0.78))
    for s in "lr":
        sh = B.arm[s][0]
        c = Vector((sh.x, sh.y, sh.z + 0.08))
        decal_plate(rig, f"Epaulette_{s.upper()}", bvh, ws, B.w(c), (0, 0, 1), (0, -1, 0) if sh.x > 0 else (0, 1, 0),
                    0.085, 0.045, material(f"M_{rig.name}_Epaulette", (1, 1, 1), 0.5, image=ep), n=6, offset=0.007)
    patch = render_decal(os.path.join(td, f"{rig.name}_Patch_Shoulder.png"), 256, 256, navy,
                         [(TOWN, 0.13, (0.95, 0.95, 0.95), 0.30), ("*", 0.5, (0.8, 0.8, 0.82), 0.0),
                          ("POLICE", 0.15, (0.95, 0.95, 0.95), -0.30)], border=(0.8, 0.8, 0.82), circle=True)
    _arm_patches(rig, B, bvh, ws_arm, material(f"M_{rig.name}_PatchShoulder", (1, 1, 1), 0.6, image=patch), "Patch_Shoulder")
    tag = render_decal(os.path.join(td, f"{rig.name}_NameTag.png"), 512, 128, (0.92, 0.92, 0.93),
                       [("PC D. CHEN", 0.45, (0.05, 0.07, 0.15), 0.1), (force, 0.2, (0.2, 0.2, 0.25), -0.3)])
    decal_plate(rig, "NameTag", bvh, ws, B.w(Vector((-L * 0.10, B.spine3.y - 0.3, B.spine3.z + 0.06))), (0, -1, 0), (0, 0, 1),
                0.085, 0.022, material(f"M_{rig.name}_NameTag", (1, 1, 1), 0.4, image=tag), n=4)
    # reflective piping on the shirt cuffs
    silver = material("M_Reflective_Silver", (0.8, 0.82, 0.84), 0.25, 0.6)
    arms = {s: [np.array(v) for v in B.arm[s]] for s in "lr"}

    def cuff(p, n):
        P = np.array(p)
        for s in "lr":
            _, el, ha = arms[s]
            t2, d2 = arm_param(P, el, ha)
            if 0.84 <= t2 <= 0.87 and d2 < 0.08:
                return True
        return False
    band(rig, garment, "Reflective_Cuffs", cuff, 0.004, silver)
    _radio(rig, B, bvh, Vector((-L * 0.13, B.spine3.y, B.neck.z - 0.08)), "Radio")
    _belt(rig, B, bvh, ws, B.pelvis.z + 0.045, "DutyBelt", (0.02, 0.02, 0.02))


def _lanyard_card(rig, B, bvh, ws, td, lines, name, colour, card_z):
    zr = B.neck.z - 0.02
    pts = [B.w(p) for p in neck_ring(B, bvh, zr, 0.011)]
    card_top = None
    hit, _ = surface(bvh, B.w(Vector((0, B.spine3.y - 0.4, card_z + 0.05))), Vector((0, 1, 0)))
    card_top = (hit if hit is not None else B.w(Vector((0, B.spine3.y - 0.12, card_z + 0.05)))) + Vector((0, -0.01, 0))
    path = [card_top] + [pts[0].lerp(card_top, 0.5) + Vector((0, -0.01, 0))] + pts + \
           [pts[-1].lerp(card_top, 0.5) + Vector((0, -0.01, 0)), card_top]
    verts, faces, uvs, mi = [], [], [], []
    tube_mesh([p + Vector((0, -0.004, 0)) if k in (0, 1, len(path) - 2, len(path) - 1) else p for k, p in enumerate(path)],
              0.004, verts, faces, uvs, mi, 0, sides=6)
    me = mesh_from("Lanyard", verts, faces, uvs, mi)
    finish_object(rig, "Lanyard", me, [material("M_Lanyard", colour, 0.7)], weights=ws, smooth=True)
    img = render_decal(os.path.join(td, f"{rig.name}_WarrantCard.png"), 256, 384, (0.12, 0.14, 0.3), lines,
                       border=(0.75, 0.75, 0.78), extra=lambda sc, add: _photo_block(sc, add, (0.0, 0.05), 0.4, 0.4))
    decal_plate(rig, "WarrantCard", bvh, ws, card_top + Vector((0, 0, -0.045)), (0, -1, 0), (0, 0, 1), 0.058, 0.086,
                material(f"M_{rig.name}_WarrantCard", (1, 1, 1), 0.35, image=img), offset=0.008, n=4)


def detective_hale(rig, out_root, ctx):
    B = Body(rig)
    td = tex_dir(rig, out_root)
    garment = find_child(rig, "elegantsuit")
    body = find_child(rig, "_Body")
    bvh = make_bvh([garment, body])
    ws = WeightSource([garment, body], allow=TORSO)
    ws_arm = WeightSource([garment, body])
    # warrant card in a holder clipped on the belt, front left of the trousers
    img = render_decal(os.path.join(td, f"{rig.name}_WarrantCard.png"), 256, 384, (0.12, 0.14, 0.3),
                       [("POLICE", 0.09, (0.9, 0.9, 0.92), 0.40), ("DS M. HALE", 0.075, (0.95, 0.95, 0.95), -0.25),
                        ("CID  4471", 0.06, (0.8, 0.8, 0.85), -0.37)],
                       border=(0.75, 0.75, 0.78), extra=lambda sc, add: _photo_block(sc, add, (0.0, 0.05), 0.4, 0.4))
    L = B.left_sign
    decal_plate(rig, "WarrantCard_Belt", bvh, ws, B.w(Vector((L * 0.10, B.pelvis.y - 0.3, B.pelvis.z + 0.0))), (0, -1, 0), (0, 0, 1),
                0.06, 0.088, material(f"M_{rig.name}_WarrantCard", (1, 1, 1), 0.35, image=img), offset=0.012, n=4)


def detective_moreno(rig, out_root, ctx):
    B = Body(rig)
    td = tex_dir(rig, out_root)
    garment = find_child(rig, "elegantsuit")
    body = find_child(rig, "_Body")
    bvh = make_bvh([garment, body])
    ws = WeightSource([garment, body], allow=TORSO)
    ws_arm = WeightSource([garment, body])
    _lanyard_card(rig, B, bvh, ws, td,
                  [("POLICE", 0.09, (0.9, 0.9, 0.92), 0.40), ("DC L. MORENO", 0.07, (0.95, 0.95, 0.95), -0.25),
                   ("CID  5029", 0.06, (0.8, 0.8, 0.85), -0.37)], "Lanyard", (0.05, 0.08, 0.25), B.spine3.z - 0.08)


def doctor(rig, out_root, ctx):
    """Scrubs underneath, an open white lab coat to the upper thigh, stethoscope and hospital ID."""
    B = Body(rig)
    td = tex_dir(rig, out_root)
    L = B.left_sign
    garment = find_child(rig, "casualsuit")
    body = find_child(rig, "_Body")
    arms = {s: [np.array(v) for v in B.arm[s]] for s in "lr"}
    hem = B.pelvis.z - 0.16
    zv, zn = B.spine3.z - 0.10, B.neck.z - 0.03
    half = lambda z: 0.05 if z < zv else 0.05 + 0.06 * (z - zv) / max(zn - zv, 1e-3)

    def coat(p, n):
        if p.z < hem:
            return False
        P = np.array(p)
        for s in "lr":
            _, el, ha = arms[s]
            t2, d2 = arm_param(P, el, ha)
            if t2 > 0.9 and d2 < 0.08:
                return False           # leave the cuffs of the scrubs showing
        front = p.y < B.spine3.y - 0.02 and n.y < 0.2
        return not (front and abs(p.x) < half(p.z))

    cuts = [(Vector((0, 0, hem)), Vector((0, 0, 1)))]
    for sx in (-1, 1):
        cuts.append((Vector((sx * 0.05, 0, 0)), Vector((1, 0, 0))))
        a, b = Vector((sx * 0.05, 0, zv)), Vector((sx * 0.11, 0, zn))
        d = (b - a).normalized()
        cuts.append((a, Vector((d.z, 0, -d.x))))
    for s in "lr":
        el, ha = Vector(B.arm[s][1]), Vector(B.arm[s][2])
        cuts.append((el + (ha - el) * 0.9, (ha - el).normalized()))
    white = material("M_LabCoat", (0.9, 0.91, 0.92), 0.7)
    lab = band(rig, garment, "LabCoat", coat, 0.014, white, cuts=cuts)

    bvh = make_bvh([lab, garment, body])
    ws = WeightSource([garment, body], allow=TORSO)
    stethoscope(rig, B, bvh, ws, B.neck.z - 0.015, lift=0.026)
    id_badge(rig, B, bvh, ws, td,
             [(f"{TOWN}", 0.07, (0.1, 0.3, 0.45), 0.40), ("GENERAL HOSPITAL", 0.055, (0.1, 0.3, 0.45), 0.30),
              ("DR A. OKAFOR", 0.075, (0.05, 0.05, 0.06), -0.18), ("EMERGENCY MEDICINE", 0.048, (0.2, 0.2, 0.22), -0.30),
              ("ED  0102", 0.05, (0.6, 0.1, 0.1), -0.40)],
             B.w(Vector((L * 0.11, B.spine3.y - 0.3, B.spine3.z + 0.02))))
    # pen in the chest pocket
    verts, faces, uvs, mi = [], [], [], []
    hit, _ = surface(bvh, B.w(Vector((-L * 0.10, B.spine3.y - 0.4, B.spine3.z + 0.04))), Vector((0, 1, 0)))
    if hit is not None:
        tube_mesh([hit + Vector((0, -0.006, -0.03)), hit + Vector((0, -0.006, 0.025))], 0.0045, verts, faces, uvs, mi, 0, sides=6)
        me = mesh_from("Pen", verts, faces, uvs, mi)
        finish_object(rig, "Pen", me, [material("M_Pen", (0.05, 0.08, 0.25), 0.3)], weights=ws)


DETAILS = {"doctor": doctor, "nurse": nurse, "paramedic": paramedic, "police": police,
           "detective_hale": detective_hale, "detective_moreno": detective_moreno}
