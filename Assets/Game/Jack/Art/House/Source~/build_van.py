"""
Builds the unmarked panel van that comes up the track in 07_JackWakes (Car Visit). Generic Transit-style shape, no badge, no lettering.
Run:  python build_van.py -- <output folder>        (needs only the `bpy` pip package, or Blender)

Blender is Z up with the front at -Y; export is Y up, 1 unit = 1 m (same as build_house_props.py). Origin: ground level, centre of the van.
About 5.5 m long, 2.0 m wide, 2.1 m tall. Material slot names are mapped to URP materials by JackBasementHouseBuilder.Van.cs:
  van_paint, van_glass, trim_black, chrome, steel, tire, arch_dark, headlamp_lens, headlamp_housing, indicator, taillight, plate_blank
Node "Headlamp_L"/"Headlamp_R" mark where the Unity spot lights go.
"""
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/van"
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
W = 1.0   # half width of the body


def mat(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


class Part:
    def __init__(self, name, slot):
        self.name, self.slot, self.bm = name, slot, bmesh.new()

    def box(self, size, loc):
        r = bmesh.ops.create_cube(self.bm, size=1.0)
        bmesh.ops.scale(self.bm, vec=Vector(size), verts=r["verts"])
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=r["verts"])
        return self

    def cyl(self, r, h, loc, axis='Z', segs=24, r2=None):
        res = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r,
                                    radius2=r if r2 is None else r2, depth=h)
        m = {'Z': Matrix.Identity(3), 'X': Matrix.Rotation(math.pi / 2, 3, 'Y'), 'Y': Matrix.Rotation(math.pi / 2, 3, 'X')}[axis]
        bmesh.ops.rotate(self.bm, cent=(0, 0, 0), matrix=m, verts=res["verts"])
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=res["verts"])
        return self

    def poly_x(self, pts_yz, x0, x1):
        """Prism: a (y,z) outline extruded from x0 to x1."""
        a = [self.bm.verts.new((x0, y, z)) for y, z in pts_yz]
        f = self.bm.faces.new(a)
        res = bmesh.ops.extrude_face_region(self.bm, geom=[f])
        vs = [v for v in res["geom"] if isinstance(v, bmesh.types.BMVert)]
        bmesh.ops.translate(self.bm, vec=Vector((x1 - x0, 0, 0)), verts=vs)
        return self

    def slab(self, quad, thick):
        """A thin panel from 4 corner points, pushed out along its normal by `thick`."""
        p = [Vector(q) for q in quad]
        n = (p[1] - p[0]).cross(p[3] - p[0]).normalized()
        a = [self.bm.verts.new(q) for q in p]
        b = [self.bm.verts.new(q + n * thick) for q in p]
        self.bm.faces.new(a[::-1])
        self.bm.faces.new(b)
        for i in range(4):
            self.bm.faces.new((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]))
        return self

    def lathe(self, profile, loc, axis='Z', segs=32):
        rings = []
        for rad, z in profile:
            rings.append([self.bm.verts.new((rad * math.cos(2 * math.pi * i / segs), rad * math.sin(2 * math.pi * i / segs), z))
                          for i in range(segs)])
        for a, b in zip(rings, rings[1:]):
            for i in range(segs):
                self.bm.faces.new((a[i], a[(i + 1) % segs], b[(i + 1) % segs], b[i]))
        vs = [v for r in rings for v in r]
        m = {'Z': Matrix.Identity(3), 'X': Matrix.Rotation(math.pi / 2, 3, 'Y'), 'Y': Matrix.Rotation(math.pi / 2, 3, 'X')}[axis]
        bmesh.ops.rotate(self.bm, cent=(0, 0, 0), matrix=m, verts=vs)
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=vs)
        return self

    def bevel(self, width, segs=3):
        bmesh.ops.bevel(self.bm, geom=list(self.bm.edges), offset=width, segments=segs, affect='EDGES', profile=0.6)
        return self

    def build(self):
        bmesh.ops.remove_doubles(self.bm, verts=self.bm.verts, dist=1e-5)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        uv = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for l in f.loops:
                p = l.vert.co
                l[uv].uv = (p.y, p.z) if ax == 0 else ((p.x, p.z) if ax == 1 else (p.x, p.y))
            f.smooth = True
        for e in self.bm.edges:      # smooth the bevels, keep real creases sharp
            e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(35)
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me); self.bm.free()
        o = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(mat(self.slot))
        return o


objs = []


def add(p):
    o = p.build()
    objs.append(o)
    return o


# ---------------------------------------------------------------- body: side silhouette extruded, bevelled, wheel arches cut
FRONT, REAR = -2.75, 2.75
side = [(FRONT + 0.05, 0.34), (FRONT, 0.45), (FRONT, 0.78), (FRONT + 0.14, 1.00), (-2.20, 1.08), (-1.55, 1.15),
        (-0.80, 1.98), (-0.62, 2.10), (REAR - 0.1, 2.12), (REAR, 2.02), (REAR, 0.50), (REAR - 0.08, 0.34)]
body = Part("Body", "van_paint").poly_x(side, -W, W).bevel(0.10, 4)
body_obj = add(body)

WHEELS = [(-1.65, 1), (-1.65, -1), (1.65, 1), (1.65, -1)]   # (y, side)
RAD = 0.35
for y, s in WHEELS:
    bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=0.47, depth=0.6, location=(s * 0.98, y, RAD), rotation=(0, math.pi / 2, 0))
    cutter = bpy.context.active_object
    m = body_obj.modifiers.new("arch", 'BOOLEAN')
    m.operation = 'DIFFERENCE'; m.object = cutter; m.solver = 'EXACT'
    bpy.context.view_layer.objects.active = body_obj
    bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.data.objects.remove(cutter)
# apply smooth/sharp again after the boolean
bm = bmesh.new(); bm.from_mesh(body_obj.data)
for f in bm.faces: f.smooth = True
for e in bm.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(35)
bm.to_mesh(body_obj.data); bm.free()

# dark arch liners inside the pockets
liner = Part("ArchLiners", "arch_dark")
for y, s in WHEELS:
    liner.cyl(0.47, 0.02, (s * 0.69, y, RAD), axis='X', segs=32)
add(liner)

# ---------------------------------------------------------------- glass
glass = Part("Glass", "van_glass")
# windscreen (follows the rake of the silhouette)
p0, p1 = Vector((-1.55, 1.15)), Vector((-0.80, 1.98))
a_, b_ = p0.lerp(p1, 0.10), p0.lerp(p1, 0.90)
quad = [(-0.86, a_.x, a_.y), (0.86, a_.x, a_.y), (0.86, b_.x, b_.y), (-0.86, b_.x, b_.y)]
nrm = (Vector(quad[1]) - Vector(quad[0])).cross(Vector(quad[3]) - Vector(quad[0]))
glass.slab(quad if nrm.y < 0 else quad[::-1], 0.012)
# cab side windows
for s in (-1, 1):
    x = s * (W + 0.003)
    quad = [(x, -1.22, 1.30), (x, -0.30, 1.30), (x, -0.30, 1.92), (x, -0.88, 1.92)]
    glass.slab(quad if s > 0 else quad[::-1], 0.008 * s)
add(glass)

# ---------------------------------------------------------------- black trim: bumpers, sills, grille, door seams, mirrors, wipers
trim = Part("Trim", "trim_black")
trim.box((1.96, 0.28, 0.30), (0, FRONT - 0.04, 0.55))                      # front bumper
trim.box((1.60, 0.05, 0.30), (0, FRONT - 0.005, 0.76))                     # grille surround
for i in range(4):
    trim.box((1.40, 0.04, 0.025), (0, FRONT - 0.035, 0.68 + i * 0.075))    # grille slats
trim.box((1.96, 0.28, 0.28), (0, REAR + 0.04, 0.55))                       # rear bumper
trim.box((0.60, 0.07, 0.10), (0, FRONT - 0.07, 0.38))                      # lower intake
for s in (-1, 1):
    trim.box((0.02, 3.2, 0.10), (s * (W + 0.005), 0.0, 0.42))            # sill
    trim.box((0.03, 0.012, 0.88), (s * (W + 0.002), -1.30, 1.55)) if False else None
    for y in (-1.30, -0.22, 1.70):                                          # door seams
        trim.box((0.012, 0.012, 1.00), (s * (W + 0.001), y, 1.28))
    trim.box((0.012, 1.95, 0.012), (s * (W + 0.001), 0.74, 1.78))           # slider rail
    trim.box((0.012, 0.012, 0.9), (s * (W + 0.001), 2.55, 1.30))            # rear corner seam
    trim.box((0.03, 0.16, 0.025), (s * (W + 0.012), -0.45, 1.27))           # cab door handle
    trim.box((0.03, 0.16, 0.025), (s * (W + 0.012), 0.95, 1.27))            # sliding door handle
    # mirror: arm + head
    trim.box((0.22, 0.04, 0.04), (s * (W + 0.11), -1.12, 1.45))
    trim.box((0.07, 0.10, 0.28), (s * (W + 0.24), -1.12, 1.42))
trim.box((1.0, 0.03, 0.02), (0.1, -1.30, 1.12))                             # wiper blades lying at the base of the screen
trim.box((0.5, 0.03, 0.02), (-0.5, -1.30, 1.13))
trim.box((1.0, 0.012, 0.012), (0, REAR + 0.001, 1.20))                       # rear door seam, horizontal at handle
trim.box((0.012, 0.012, 1.45), (0, REAR + 0.001, 1.28))                      # rear door split
add(trim)

# ---------------------------------------------------------------- lamps (front)
housing = Part("HeadlampHousing", "headlamp_housing")
lens = Part("HeadlampLens", "headlamp_lens")
ind = Part("Indicators", "indicator")
for s in (-1, 1):
    housing.box((0.50, 0.10, 0.20), (s * 0.70, FRONT + 0.01, 0.97)).bevel(0.02, 2)
    lens.box((0.40, 0.02, 0.12), (s * 0.70, FRONT - 0.045, 0.99)).bevel(0.01, 1)
    ind.box((0.16, 0.02, 0.05), (s * 0.84, FRONT - 0.045, 0.86))
add(housing); add(lens); add(ind)

tail = Part("Taillights", "taillight")
for s in (-1, 1):
    tail.box((0.07, 0.10, 0.46), (s * 0.90, REAR + 0.005, 1.15)).bevel(0.012, 1)
add(tail)

plate = Part("Plates", "plate_blank")
plate.box((0.52, 0.01, 0.12), (0, FRONT - 0.19, 0.50))
plate.box((0.52, 0.01, 0.12), (0, REAR + 0.19, 0.50))
add(plate)

chrome = Part("Chrome", "chrome")
for s in (-1, 1):
    chrome.box((0.30, 0.012, 0.012), (s * 0.70, FRONT - 0.058, 1.07))
add(chrome)

# ---------------------------------------------------------------- the Fold's hand-painted mark on both sliding doors (logo only, no lettering)
def mark_panel(side):
    x = side * (W + 0.004)
    y0, y1, z0, z1 = 0.45, 1.25, 0.95, 1.75      # 0.8 m square, centred on the slider
    me = bpy.data.meshes.new("FoldMark")
    vs = [(x, y0, z0), (x, y1, z0), (x, y1, z1), (x, y0, z1)]
    # looking at the van from outside the left side (x<0) the front (-Y) is on the left; on the right side it is on the right
    f = me.from_pydata(vs, [], [(0, 1, 2, 3)] if side > 0 else [(3, 2, 1, 0)])
    me.update()
    uv = me.uv_layers.new(name="UVMap")
    # outside view of +X side: front (-Y) on the left, so u grows with +Y; of -X side: u grows with -Y
    us = [(y - y0) / (y1 - y0) for _, y, _ in vs]
    if side < 0: us = [1 - u for u in us]
    vv = [(z - z0) / (z1 - z0) for _, _, z in vs]
    order = [0, 1, 2, 3] if side > 0 else [3, 2, 1, 0]
    for li, vi in enumerate(order):
        uv.data[li].uv = (us[vi], vv[vi])
    o = bpy.data.objects.new("FoldMark_" + ("R" if side > 0 else "L"), me)
    bpy.context.scene.collection.objects.link(o)
    me.materials.append(mat("fold_mark"))
    return o

for sd in (-1, 1):
    objs.append(mark_panel(sd))

# ---------------------------------------------------------------- underbody (so nothing sees through under the van)
under = Part("Underbody", "trim_black").box((1.70, 5.2, 0.22), (0, 0, 0.30))
add(under)

# ---------------------------------------------------------------- wheels
tire = Part("Tires", "tire")
rim = Part("Rims", "steel")
for y, s in WHEELS:
    x = s * 0.82
    tp = [(0.19, -0.11), (0.31, -0.11), (0.34, -0.085), (0.352, -0.05), (0.355, 0.0), (0.352, 0.05), (0.34, 0.085), (0.31, 0.11), (0.19, 0.11)]
    tire.lathe(tp, (x, y, RAD), axis='X')
    rp = [(0.0, 0.085), (0.12, 0.085), (0.15, 0.10), (0.20, 0.10), (0.20, 0.04), (0.19, -0.10), (0.05, -0.10), (0.0, -0.10)]
    rim.lathe(rp, (x, y, RAD), axis='X')
    for i in range(6):
        a = i * math.pi / 3
        rim.cyl(0.014, 0.03, (x + s * 0.105, y + 0.09 * math.cos(a), RAD + 0.09 * math.sin(a)), axis='X', segs=8)
add(tire); add(rim)

# ---------------------------------------------------------------- headlamp markers (empties, exported as nodes)
markers = []
for s, n in ((-1, "Headlamp_L"), (1, "Headlamp_R")):
    e = bpy.data.objects.new(n, None)
    e.location = (s * 0.70, FRONT - 0.04, 0.99)
    bpy.context.scene.collection.objects.link(e)
    markers.append(e)

# ---------------------------------------------------------------- export
bpy.ops.object.select_all(action='DESELECT')
for o in objs + markers:
    o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
print("triangles:", sum(len(o.data.polygons) for o in objs))
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "PanelVan.fbx"), use_selection=True, apply_unit_scale=True,
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
    object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True, mesh_smooth_type='EDGE', add_leaf_bones=False, bake_anim=False)

# ---------------------------------------------------------------- preview renders (Cycles on CPU, low samples; no GPU needed)
if "--preview" in sys.argv:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 20; sc.cycles.use_denoising = False
    sc.render.resolution_x, sc.render.resolution_y = 800, 500
    w = bpy.data.worlds.new("w"); w.use_nodes = True; sc.world = w
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.75, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    ground = Part("Ground", "ground").box((40, 40, 0.1), (0, 0, -0.05)); g = ground.build()
    cols = {"van_paint": ((0.55, 0.57, 0.57, 1), 0.45, 0.2), "van_glass": ((0.01, 0.015, 0.02, 1), 0.05, 0.0),
            "trim_black": ((0.025, 0.025, 0.025, 1), 0.5, 0.0), "tire": ((0.015, 0.015, 0.015, 1), 0.8, 0.0),
            "chrome": ((0.8, 0.8, 0.8, 1), 0.2, 1.0), "steel": ((0.5, 0.5, 0.5, 1), 0.4, 0.9),
            "taillight": ((0.5, 0.02, 0.02, 1), 0.2, 0.0), "indicator": ((0.9, 0.4, 0.0, 1), 0.2, 0.0),
            "headlamp_housing": ((0.08, 0.08, 0.08, 1), 0.3, 0.3), "arch_dark": ((0.01, 0.01, 0.01, 1), 0.9, 0.0),
            "plate_blank": ((0.85, 0.85, 0.8, 1), 0.4, 0.0), "ground": ((0.12, 0.13, 0.1, 1), 0.9, 0.0)}
    for name, (c, r, m_) in cols.items():
        if name in bpy.data.materials:
            m = bpy.data.materials[name]; m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
            b.inputs["Base Color"].default_value = c; b.inputs["Roughness"].default_value = r; b.inputs["Metallic"].default_value = m_
    m = bpy.data.materials["headlamp_lens"]; m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.9, 0.9, 0.8, 1); b.inputs["Roughness"].default_value = 0.05
    tex = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..", "Shared", "Art", "TheFold", "TheFold_Mark_Painted.png"))
    if "fold_mark" in bpy.data.materials:
        m = bpy.data.materials["fold_mark"]; m.use_nodes = True
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(tex)
        b = m.node_tree.nodes["Principled BSDF"]
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"]); m.node_tree.links.new(t.outputs["Alpha"], b.inputs["Alpha"])
        b.inputs["Roughness"].default_value = 0.7
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(50), 0, math.radians(35)); sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.lens = 40
    for tag, loc in (("front", (-5.5, -8.0, 1.9)), ("rear", (6.0, 8.0, 2.2)), ("side", (9.5, 0.5, 1.5)), ("side_left", (-9.5, 0.5, 1.5))):
        cam.location = loc
        d = Vector((0, 0, 1.1)) - Vector(loc)
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(OUT, f"van_{tag}.png")
        bpy.ops.render.render(write_still=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "PanelVan.blend"))
