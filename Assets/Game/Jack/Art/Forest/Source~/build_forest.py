"""
Builds game-ready spruce trees for the scene 07 forest (our own models; textures from gen_forest_tex.py).
Run:  python build_forest.py -- <output folder>        (needs only the `bpy` pip package, or Blender)

Each FBX holds two meshes, "LOD0" and "LOD1" (fewer, bigger branch cards), origin at the foot of the trunk,
Y up, 1 unit = 1 m. Material slots: "fir_bark" (trunk, stubs) and "fir_branch" (alpha-tested branch cards).
Branch cards are double-sided (back faces are real faces) and carry "canopy" normals that point out of the tree,
so the crown shades as one soft mass instead of flat planes.

  Spruce_A / _B / _C  - 10, 15 and 20 m spruces with dead lower branches
  Sapling_A / _B      - 1.3 m and 2.6 m young spruces (used as undergrowth)
  DeadSpruce          - an 11 m dead spruce, trunk and broken branch stubs only
"""
import math, os, random, sys
import bpy
from mathutils import Vector, Matrix

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "."
os.makedirs(OUT, exist_ok=True)


class MeshBuilder:
    def __init__(self):
        self.v, self.f, self.uv, self.n, self.mat = [], [], [], [], []

    def face(self, idx, uvs, normals, mat):
        self.f.append(idx); self.uv.append(uvs); self.n.append(normals); self.mat.append(mat)

    def build(self, name, materials):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.update()
        uvl = me.uv_layers.new(name="UVMap")
        loop_normals = []
        for poly, uvs, ns, m in zip(me.polygons, self.uv, self.n, self.mat):
            poly.material_index = m
            for k, li in enumerate(poly.loop_indices):
                uvl.data[li].uv = uvs[k]
        for poly, ns in zip(me.polygons, self.n):
            for k in range(len(poly.loop_indices)):
                loop_normals.append(ns[k])
        for mname in materials:
            mat = bpy.data.materials.get(mname) or bpy.data.materials.new(mname)
            me.materials.append(mat)
        me.normals_split_custom_set(loop_normals)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


BARK, BRANCH = 0, 1


def trunk(mb, h, r0, sides, rings, rng, flare=1.35, lean=(0.0, 0.0)):
    """Tapered trunk with a flared foot. Blender Z up."""
    base = len(mb.v)
    for j in range(rings + 1):
        t = j / rings
        z = h * t
        r = r0 * (1 - t) ** 0.9 + 0.012
        if t < 0.06: r *= 1 + (flare - 1) * (1 - t / 0.06)
        off = Vector((lean[0] * t * t * h, lean[1] * t * t * h, 0))
        for i in range(sides + 1):
            a = 2 * math.pi * i / sides
            mb.v.append(Vector((math.cos(a) * r, math.sin(a) * r, z)) + off)
    for j in range(rings):
        for i in range(sides):
            a, b = base + j * (sides + 1) + i, base + j * (sides + 1) + i + 1
            c, d = a + sides + 1, b + sides + 1
            u0, u1 = 2.0 * i / sides, 2.0 * (i + 1) / sides
            v0, v1 = h * j / rings / 1.6, h * (j + 1) / rings / 1.6
            def nrm(k):
                p = mb.v[k]; return Vector((p.x, p.y, 0.15)).normalized()
            mb.face([a, b, d, c], [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], [nrm(a), nrm(b), nrm(d), nrm(c)], BARK)


def trunk_axis(h, lean, z):
    t = z / h
    return Vector((lean[0] * t * t * h, lean[1] * t * t * h, z))


def stub(mb, origin, direction, length, radius):
    """A dead branch stub: a thin 4-sided cone."""
    d = direction.normalized()
    side = d.cross(Vector((0, 0, 1)))
    if side.length < 1e-3: side = Vector((1, 0, 0))
    side.normalize(); up = side.cross(d).normalized()
    base = len(mb.v)
    for k in range(4):
        a = k * math.pi / 2
        mb.v.append(origin + (side * math.cos(a) + up * math.sin(a)) * radius)
    mb.v.append(origin + d * length)
    tip = base + 4
    for k in range(4):
        a, b = base + k, base + (k + 1) % 4
        n = ((mb.v[a] + mb.v[b]) * 0.5 - origin).normalized()
        mb.face([a, b, tip], [(0, 0), (0.15, 0), (0.07, length)], [n, n, n], BARK)


def branch_card(mb, origin, yaw, length, pitch0, droop, segs, crown_centre, fold=0.45, width_ratio=0.5, upright=False):
    """One branch: a folded, drooping card along the branch, both sides. UV x along the branch (texture is 2:1)."""
    width = length * width_ratio
    dir0 = Vector((math.cos(yaw), math.sin(yaw), 0))
    side = Vector((-math.sin(yaw), math.cos(yaw), 0))
    pts = []
    p = origin.copy()
    for s in range(segs + 1):
        t = s / segs
        pitch = pitch0 - droop * t * t
        d = dir0 * math.cos(pitch) + Vector((0, 0, math.sin(pitch)))
        if s > 0: p = p + d * (length / segs)
        pts.append((p.copy(), d))
    rows = []
    for (p, d), s in zip(pts, range(segs + 1)):
        t = s / segs
        w = width * 0.5 * (0.55 + 0.45 * math.sin(math.pi * min(1.0, 0.25 + t)))
        up = side.cross(d).normalized()
        across = up if upright else side          # an upright card stands on edge along the branch, for volume from the side
        bend = side if upright else up
        left = p - across * w - bend * w * fold
        right = p + across * w - bend * w * fold
        rows.append((left, p, right))
    def canopy(q):
        n = q - crown_centre
        n.z *= 0.6
        n = n.normalized() * 0.75 + Vector((0, 0, 0.45))
        return n.normalized()
    base = len(mb.v)
    for r in rows: mb.v.extend(r)
    u0 = 18 / 1024
    for s in range(segs):
        ua, ub = u0 + (1 - u0) * s / segs, u0 + (1 - u0) * (s + 1) / segs
        for half in (0, 1):
            a = base + s * 3 + half
            b = a + 1
            c = a + 3
            d = b + 3
            va, vb = half * 0.5, half * 0.5 + 0.5
            ns = [canopy(mb.v[k]) for k in (a, b, d, c)]
            mb.face([a, b, d, c], [(ua, va), (ua, vb), (ub, vb), (ub, va)], ns, BRANCH)
            mb.face([c, d, b, a], [(ub, va), (ub, vb), (ua, vb), (ua, va)], [ns[3], ns[2], ns[1], ns[0]], BRANCH)


def spruce(name, h, seed, dead_fraction=0.3, sapling=False):
    rng = random.Random(seed)
    lean = (rng.uniform(-0.01, 0.01), rng.uniform(-0.01, 0.01))
    for lod in (0, 1):
        mb = MeshBuilder()
        r0 = 0.06 if sapling else h * 0.016
        trunk(mb, h, r0, 7 if lod == 0 else 5, 6 if lod == 0 else 3, rng, lean=lean)
        r2 = random.Random(seed * 31 + 1)        # same branch layout for both LODs
        z = h * (0.05 if sapling else 0.1)
        step = max(0.12, h * (0.019 if lod == 0 else 0.034))
        crown_bottom = h * (0.12 if sapling else dead_fraction)
        max_len = h * (0.3 if sapling else 0.2)
        while z < h * 0.97:
            t = (z - crown_bottom) / max(0.01, h - crown_bottom)
            axis = trunk_axis(h, lean, z)
            n = r2.randint(6, 8) if lod == 0 else r2.randint(4, 5)
            yaw0 = r2.uniform(0, 2 * math.pi)
            crown_centre = trunk_axis(h, lean, max(z - 0.6, 0))
            for k in range(n):
                yaw = yaw0 + 2 * math.pi * k / n + r2.uniform(-0.25, 0.25)
                if z < crown_bottom:
                    if lod == 0 and r2.random() < 0.7:
                        L = max_len * r2.uniform(0.15, 0.45)
                        d = Vector((math.cos(yaw), math.sin(yaw), r2.uniform(-0.35, 0.05)))
                        stub(mb, axis, d, L, 0.02 + 0.01 * r2.random())
                    continue
                L = max_len * (1 - t) ** 0.85 * r2.uniform(0.8, 1.1) + 0.25
                if lod == 1: L *= 1.15
                pitch0 = math.radians(r2.uniform(-5, 18) + 10 * t)
                droop = math.radians(r2.uniform(25, 45) * (1 - 0.5 * t))
                branch_card(mb, axis, yaw, L, pitch0, droop, 3 if lod == 0 else 2, crown_centre,
                            width_ratio=0.8 if lod == 0 else 0.95)
                if lod == 0 and L > 0.5:
                    branch_card(mb, axis, yaw + r2.uniform(-0.2, 0.2), L * 0.85, pitch0, droop, 2, crown_centre,
                                fold=0.1, width_ratio=0.5, upright=True)
            z += step * r2.uniform(0.85, 1.2)
        # Leader at the top: two crossed upright cards.
        top = trunk_axis(h, lean, h * 0.93)
        for yaw in (0.0, math.pi / 2):
            branch_card(mb, top, yaw, h * 0.09 + 0.2, math.radians(80), 0.0, 1, top - Vector((0, 0, 1)), fold=0.0, width_ratio=0.5)
        mb.build(f"LOD{lod}", ["fir_bark", "fir_branch"])
    export(name)


def dead_spruce(name, h, seed):
    rng = random.Random(seed)
    lean = (rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03))
    for lod in (0, 1):
        mb = MeshBuilder()
        trunk(mb, h, h * 0.017, 7 if lod == 0 else 5, 6 if lod == 0 else 3, rng, lean=lean)
        r2 = random.Random(seed + 5)
        z = h * 0.15
        while z < h * 0.92:
            axis = trunk_axis(h, lean, z)
            for k in range(r2.randint(2, 5)):
                yaw = r2.uniform(0, 2 * math.pi)
                L = (h - z) * 0.12 * r2.uniform(0.3, 1.0) + 0.1
                if lod == 0 or k == 0:
                    stub(mb, axis, Vector((math.cos(yaw), math.sin(yaw), r2.uniform(-0.5, 0.1))), L, 0.025)
            z += r2.uniform(0.3, 0.6)
        mb.build(f"LOD{lod}", ["fir_bark", "fir_branch"])
    export(name)


def export(name):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='OFF', add_leaf_bones=False, bake_anim=False)
    tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == 'MESH'}
    print("exported", name, tris, flush=True)
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    for m in list(bpy.data.meshes): bpy.data.meshes.remove(m)


bpy.ops.wm.read_factory_settings(use_empty=True)
spruce("Spruce_A", 10.0, 11)
spruce("Spruce_B", 15.0, 23)
spruce("Spruce_C", 20.0, 37, dead_fraction=0.38)
spruce("Sapling_A", 1.3, 41, sapling=True)
spruce("Sapling_B", 2.6, 53, sapling=True)
dead_spruce("DeadSpruce", 11.0, 67)
