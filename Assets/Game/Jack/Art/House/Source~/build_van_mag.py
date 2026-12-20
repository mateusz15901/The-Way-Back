"""
Builds the van of the car visit in 07_JackWakes from a CC-BY model, plus our own additions.

BASE MODEL: "Simple european Compact van" by MaG80 (https://sketchfab.com/MaG80), CC Attribution 4.0,
https://sketchfab.com/3d-models/simple-european-compact-van-794dd0d59d7d4eae9a15a87802546619  (original FBX: Source~/CompactVan_MaG80/YeoangV.fbx)
What we changed: scaled to 4.1 m x 1.8 m x 1.82 m, replaced its stock-photo grille texture (it carried a stock-agency watermark) with a flat dark material,
cut out four separate openable doors (two cab doors, two rear doors) with their origins on the hinge lines, closed the rear window (panel van),
added an inner lining, seats and a cargo area (our own, not from the base model) and the Fold's painted mark on both sides.

Run:  python build_van_mag.py -- <output folder> [--preview]      (needs only the `bpy` pip package, or Blender)
Blender is Z up, front at -Y; export is Y up, 1 unit = 1 m. Door nodes: Door_Cab_XPos / XNeg, Door_Rear_XPos / XNeg (rotate about local Y, outwards).
Material slot names are mapped to URP materials by JackBasementHouseBuilder.Van.cs.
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

    def box(self, size, loc, bevel=None):
        """A box; `bevel=(width, segments)` rounds only this box's own edges."""
        r = bmesh.ops.create_cube(self.bm, size=1.0)
        bmesh.ops.scale(self.bm, vec=Vector(size), verts=r["verts"])
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=r["verts"])
        if bevel:
            edges = list({e for v in r["verts"] for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=bevel[0], segments=bevel[1], affect='EDGES', profile=0.6)
        return self

    def cyl(self, r, h, loc, axis='Z', segs=24, r2=None):
        res = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r,
                                    radius2=r if r2 is None else r2, depth=h)
        m = {'Z': Matrix.Identity(3), 'X': Matrix.Rotation(math.pi / 2, 3, 'Y'), 'Y': Matrix.Rotation(math.pi / 2, 3, 'X')}[axis]
        bmesh.ops.rotate(self.bm, cent=(0, 0, 0), matrix=m, verts=res["verts"])
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=res["verts"])
        return self

    def ellipse_y(self, rx, rz, depth, loc, segs=28):
        """A flat elliptical disc facing -Y (a lamp lens set into the nose)."""
        r = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=1.0, radius2=1.0, depth=depth)
        bmesh.ops.rotate(self.bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.pi / 2, 3, 'X'), verts=r["verts"])
        for v in r["verts"]:
            v.co.x *= rx; v.co.z *= rz
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=r["verts"])
        return self

    @staticmethod
    def _out(x, y):
        """Unit vector (x, y) pointing away from the rounded nose corner at this point of the body surface."""
        cx = max(-(W - BR), min(W - BR, x))
        dx, dy = x - cx, min(y - (FRONT + BR), 0.0)
        n = math.hypot(dx, dy)
        return (dx / n, dy / n) if n > 1e-6 else (0.0, -1.0)

    def ribbon(self, path, push=0.004):
        """A thin strip hugging the nose and fender: path = [(x, y, z_bottom, z_top), ...]; pushed `push` out of the body, normals facing out."""
        rows = []
        for x, y, zb, zt in path:
            ox, oy = self._out(x, y)
            x2, y2 = x + ox * push, y + oy * push
            rows.append((self.bm.verts.new((x2, y2, zb)), self.bm.verts.new((x2, y2, zt))))
        for (a0, a1), (b0, b1) in zip(rows, rows[1:]):
            self.bm.faces.new((a0, b0, b1, a1))
        self.keep_normals = True
        return self

    def dome_xz(self, pts_xz, y_back, y_front, rings=4, shrink=0.028, push=0.009):
        """A clear lamp cover: the (x, z) outline extruded from y_back to y_front, then stepped inwards and pushed forward ring by ring into a shallow dome."""
        vs = [self.bm.verts.new((x, y_back, z)) for x, z in pts_xz]
        f = self.bm.faces.new(vs)
        res = bmesh.ops.extrude_face_region(self.bm, geom=[f])
        nv = [v for v in res["geom"] if isinstance(v, bmesh.types.BMVert)]
        bmesh.ops.translate(self.bm, vec=Vector((0, y_front - y_back, 0)), verts=nv)
        top = [g for g in res["geom"] if isinstance(g, bmesh.types.BMFace)]
        top = [t for t in top if abs(t.calc_center_median().y - y_front) < 1e-5][0]
        for k in range(rings):
            r = bmesh.ops.inset_region(self.bm, faces=[top], thickness=shrink, depth=0.0, use_even_offset=True)
            top = r["faces"][0] if r.get("faces") else top
            if not top.is_valid: break
            bmesh.ops.translate(self.bm, vec=Vector((0, -push, 0)), verts=list(top.verts))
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
        if getattr(self, "keep_normals", False):
            for f in self.bm.faces:
                c = f.calc_center_median()
                ox, oy = self._out(c.x, c.y)
                if f.normal.dot(Vector((ox, oy, 0.0))) < 0: f.normal_flip()
        else:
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



SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "CompactVan_MaG80", "YeoangV.fbx")
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
S, SX, ZOFF = 0.552, 0.86, 1.51          # unit scale; the model is stylised-wide so x is squeezed a little; z lifts the wheels' bottom to 0
FRONT, REAR, W = -2.05, 2.0, 0.9
objs = []
sc = bpy.context.scene
for o in list(bpy.data.objects):
    if o.name == "Shadow": bpy.data.objects.remove(o)

SLOT = {"CarPaint": "van_paint", "Plastic": "trim_black", "Glass": "van_glass", "LightW": "headlamp_lens", "LightR": "taillight",
        "LightO": "indicator", "Grill": "trim_black", "LightGlass": "headlamp_cover", "Plastic.001": "trim_black", "Rubber": "tire", "Rim": "steel"}
for m in bpy.data.materials:
    m.name = SLOT.get(m.name, m.name)
    if m.node_tree:
        for n in list(m.node_tree.nodes):
            if n.type == 'TEX_IMAGE': m.node_tree.nodes.remove(n)     # drops the watermarked grille photo
interior = mat("interior_dark")

body_obj = bpy.data.objects["CarBody"]
me = body_obj.data
for v in me.vertices:
    v.co.x *= S * SX; v.co.y *= S; v.co.z = (v.co.z + ZOFF) * S
me.update()
body_obj.name = "Body"; me.name = "Body"
objs.append(body_obj)
mi = {m.name: i for i, m in enumerate(me.materials)}
me.materials.append(interior); mi["interior_dark"] = len(me.materials) - 1

# wheels: the imported ones are dropped; ours have a treaded tyre, a rim with five spokes, a hub cap and a brake disc, built round the X axis with the origin
# at the axle, so a wheel node can spin about its local X and (front ones) turn about Y. Names: Wheel_FXPos, Wheel_FXNeg, Wheel_RXPos, Wheel_RXNeg
for o in list(bpy.data.objects):
    if o.name.startswith("WheelRL"): bpy.data.objects.remove(o)
WHEEL_R, WHEEL_Z = 0.326, 0.326
WHEELS = [(0.608, -1.286, "Wheel_FXPos"), (-0.608, -1.286, "Wheel_FXNeg"), (0.608, 1.336, "Wheel_RXPos"), (-0.608, 1.336, "Wheel_RXNeg")]


def build_wheel(sign):
    tyre = Part("Tyre", "tire")
    prof = [(0.19, -0.10), (0.28, -0.10), (0.305, -0.075), (0.318, -0.04), (0.326, -0.034), (0.326, -0.022), (0.317, -0.020), (0.317, -0.006), (0.326, -0.004),
            (0.326, 0.004), (0.317, 0.006), (0.317, 0.020), (0.326, 0.022), (0.326, 0.034), (0.318, 0.04), (0.305, 0.075), (0.28, 0.10), (0.19, 0.10)]
    tyre.lathe(prof, (0, 0, 0), axis='X', segs=40)
    rim = Part("Rim", "steel")
    rim.lathe([(0.17, 0.10), (0.205, 0.10), (0.215, 0.085), (0.215, 0.04), (0.20, 0.02), (0.17, 0.02), (0.17, 0.10)], (0, 0, 0), axis='X', segs=40)   # barrel + lip
    rim.lathe([(0.0, 0.04), (0.07, 0.04), (0.075, 0.075), (0.065, 0.085), (0.0, 0.085)], (0, 0, 0), axis='X', segs=20)                                 # hub cap
    for i in range(5):                                                                                                                                  # spokes
        r_ = bmesh.ops.create_cube(rim.bm, size=1.0)
        bmesh.ops.scale(rim.bm, vec=Vector((0.03, 0.05, 0.12)), verts=r_["verts"])
        bmesh.ops.translate(rim.bm, vec=Vector((0.07, 0.0, 0.12)), verts=r_["verts"])
        bmesh.ops.rotate(rim.bm, cent=(0, 0, 0), matrix=Matrix.Rotation(i * 2 * math.pi / 5, 3, 'X'), verts=r_["verts"])
    for i in range(5):                                                                                                                                  # wheel nuts
        a_ = i * 2 * math.pi / 5 + math.pi / 5
        rim.cyl(0.011, 0.02, (0.09, 0.045 * math.cos(a_), 0.045 * math.sin(a_)), axis='X', segs=6)
    disc = Part("Brake", "arch_dark").cyl(0.15, 0.015, (0.025, 0, 0), axis='X', segs=32)
    parts = []
    for p_ in (tyre, rim, disc):
        if sign < 0:                       # mirrored copy for the left-hand side
            for v in p_.bm.verts: v.co.x = -v.co.x
            bmesh.ops.reverse_faces(p_.bm, faces=p_.bm.faces)
        parts.append(p_)
    return parts


wheel_nodes = []
for x, y, name in WHEELS:
    tyre_p, rim_p, disc_p = build_wheel(1 if x > 0 else -1)
    # normals: closed shapes are recalculated by Part.build, so the mirror needs no manual flip
    node = tyre_p.build(); node.name = name; node.location = (x, y, WHEEL_Z); objs.append(node)
    for q in (rim_p, disc_p):
        c = q.build(); c.parent = node; objs.append(c)
    wheel_nodes.append(node)

wheel = bpy.data.objects.get("SteeringWheel")
if wheel:
    wheel.data.transform(Matrix.Scale(S, 4))
    wheel.location = (wheel.location.x * S * SX, wheel.location.y * S, (wheel.location.z + ZOFF) * S)
    objs.append(wheel)

def copy_faces(faces, dst):
    """Copies faces (with materials and smoothing) from their bmesh into `dst`."""
    vm = {}
    for f in faces:
        vs = []
        for v in f.verts:
            if v not in vm: vm[v] = dst.verts.new(v.co)
            vs.append(vm[v])
        try:
            nf = dst.faces.new(vs); nf.material_index = f.material_index; nf.smooth = f.smooth
        except ValueError:
            pass

# --- panel van: the rear window becomes body panel
for p in me.polygons:
    if me.materials[p.material_index].name == "van_glass" and p.normal.y > 0.5 and p.center.y > 1.5:
        p.material_index = mi["van_paint"]

# --- the white lamps at the back (reverse lights) used the glowing headlamp material: make every rear lamp plain, dull red
for p in me.polygons:
    if me.materials[p.material_index].name == "headlamp_lens" and p.center.y > 0:
        p.material_index = mi["taillight"]

# --- inner lining (a closed dark room inside the shell, so open doors and windows don't show the outside through the van)
bm = bmesh.new(); bm.from_mesh(me)
lin = bmesh.new()
keep = [f for f in bm.faces if me.materials[f.material_index].name == "van_paint" and f.calc_center_median().z > 0.3]
copy_faces(keep, lin)
bm.free()
lin_faces = list(lin.faces)
for f in lin_faces: f.material_index = mi["interior_dark"]
bmesh.ops.reverse_faces(lin, faces=lin_faces)
for v in lin.verts:
    v.co.x *= 0.93; v.co.y = v.co.y * 0.965; v.co.z = 0.9 + (v.co.z - 0.9) * 0.92
lin_me = bpy.data.meshes.new("Lining"); lin.to_mesh(lin_me); lin.free()
lin_me.materials.append(interior)
for f in lin_me.polygons: f.material_index = 0
lin_obj = bpy.data.objects.new("Lining", lin_me); sc.collection.objects.link(lin_obj); objs.append(lin_obj)

# --- cut the four doors out of the shell
CUT_Y0, CUT_Y1, SILL = -0.90, 0.10, 0.40
bm = bmesh.new(); bm.from_mesh(me)
def bisect(co, no):
    bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=co, plane_no=no, dist=1e-5)
bisect((0, CUT_Y0, 0), (0, 1, 0)); bisect((0, CUT_Y1, 0), (0, 1, 0)); bisect((0, 0, SILL), (0, 0, 1))
bisect((0, 0, 0), (1, 0, 0)); bisect((0, 0, 0.58), (0, 0, 1)); bisect((0, 1.72, 0), (0, 1, 0))
bm.faces.ensure_lookup_table()
names = [m.name for m in me.materials]
def mat_of(f): return names[f.material_index]
door_faces = {"Cab_XPos": [], "Cab_XNeg": [], "Rear_XPos": [], "Rear_XNeg": []}
for f in bm.faces:
    c, n = f.calc_center_median(), f.normal
    if mat_of(f) == "interior_dark": continue
    if CUT_Y0 < c.y < CUT_Y1 and c.z > SILL and abs(n.x) > 0.35 and abs(c.x) > 0.25 and mat_of(f) != "trim_black":
        door_faces["Cab_XPos" if c.x > 0 else "Cab_XNeg"].append(f)
    elif c.y > 1.72 and 0.60 < c.z < 1.64 and abs(c.x) < 0.64 and n.y > 0.85 and mat_of(f) == "van_paint":
        door_faces["Rear_XPos" if c.x > 0 else "Rear_XNeg"].append(f)
DOORS = {}
for key, faces in door_faces.items():
    print(key, len(faces), "faces")
    db = bmesh.new()
    copy_faces(faces, db)
    vs = list(db.verts)
    if key.startswith("Cab"):
        sx = 1 if key.endswith("XPos") else -1
        piv = Vector((sx * max(abs(v.co.x) for v in vs if v.co.y < min(w.co.y for w in vs) + 0.03), min(v.co.y for v in vs), 0.0))
    else:
        sx = 1 if key.endswith("XPos") else -1
        piv = Vector((sx * max(abs(v.co.x) for v in vs), max(v.co.y for v in vs), 0.0))
    for v in vs: v.co -= piv
    dm = bpy.data.meshes.new("Door_" + key); db.to_mesh(dm); db.free()
    for m_ in me.materials: dm.materials.append(m_)
    do = bpy.data.objects.new("Door_" + key, dm); sc.collection.objects.link(do); do.location = piv
    DOORS[key] = do; objs.append(do)
    bmesh.ops.delete(bm, geom=faces, context='FACES')
bm.to_mesh(me); bm.free()
for key, do in DOORS.items():       # give each door skin a thickness and an inside
    sol = do.modifiers.new("s", 'SOLIDIFY'); sol.thickness = 0.035; sol.offset = -1; sol.use_rim = True
    bpy.context.view_layer.objects.active = do
    bpy.ops.object.modifier_apply(modifier=sol.name)

# --- Fold mark on both sides of the sliding door panel
def mark_panel(side, N=10):
    """A flat-looking decal whose vertices are projected onto the curved side of the van so it hugs the panel."""
    y0, y1, z0, z1 = 0.30, 1.02, 0.84, 1.50
    me_ = bpy.data.meshes.new("FoldMark")
    bmk = bmesh.new()
    uvl = bmk.loops.layers.uv.new("UVMap")
    grid = []
    for j in range(N + 1):
        row = []
        for i in range(N + 1):
            y = y0 + (y1 - y0) * i / N; z = z0 + (z1 - z0) * j / N
            hit = body_obj.ray_cast(Vector((side * 3.0, y, z)), Vector((-side, 0, 0)))
            x = (hit[1].x if hit[0] else side * W) + side * 0.005
            row.append(bmk.verts.new((x, y, z)))
        grid.append(row)
    for j in range(N):
        for i in range(N):
            vs = [grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]]
            if side < 0: vs = vs[::-1]
            f = bmk.faces.new(vs)
            for l in f.loops:
                u = (l.vert.co.y - y0) / (y1 - y0); v = (l.vert.co.z - z0) / (z1 - z0)
                l[uvl].uv = (u if side > 0 else 1 - u, v)
    bmk.to_mesh(me_); bmk.free()
    o = bpy.data.objects.new("FoldMark_" + ("R" if side > 0 else "L"), me_); sc.collection.objects.link(o)
    me_.materials.append(mat("fold_mark")); objs.append(o)
for sd in (-1, 1): mark_panel(sd)

def add(p):
    o = p.build(); objs.append(o); return o

def add_child(p, parent):
    o = p.build(); o.parent = parent; o.matrix_parent_inverse = parent.matrix_world.inverted(); objs.append(o); return o

# --- door seams, handles
trim = Part("Seams", "trim_black")
grey = Part("Handles", "trim_black")
for s in (-1, 1):
    pass
for s, tag in ((1, "XPos"), (-1, "XNeg")):
    h = Part("DoorHandle_" + tag, "trim_black").box((0.035, 0.14, 0.025), (s * (W - 0.02), -0.02, 1.00))
    add_child(h, DOORS["Cab_" + tag])

metal = Part("CargoMetal", "metal_dark")
strap = Part("CargoStraps", "strap")
sheet = Part("CargoSheeting", "plastic_sheet")
stain = Part("CargoStains", "stain")
rope = Part("CargoRope", "rope")
floor = Part("CargoFloor", "cargo_floor")
bulb = Part("CargoLamp", "bulb")
floor.box((1.48, 1.30, 0.02), (0, 1.22, 0.555))                                            # ply floor
for i in range(14):
    metal.box((1.48, 0.012, 0.008), (0, 0.60 + i * 0.10, 0.567))                          # ribs / battens
# bulkhead behind the seats, with a small grille in it
metal.box((1.48, 0.03, 1.10), (0, 0.575, 1.10))
metal.box((0.30, 0.01, 0.14), (0, 0.595, 1.35))
# plastic sheeting stapled over the walls and part of the roof, slightly loose and wrinkled
for sx in (-1, 1):
    sheet.box((0.012, 1.00, 0.90), (sx * 0.735, 1.20, 1.10))
    sheet.box((0.012, 0.30, 0.60), (sx * 0.728, 1.62, 1.00))
sheet.box((1.00, 1.00, 0.010), (0, 1.20, 1.58))
sheet.box((1.30, 0.60, 0.010), (0, 1.50, 0.568))                                          # sheet on the floor under the chair
# dark stains on the floor sheet (no splatter, just the marks of use)
stain.box((0.34, 0.30, 0.004), (0.05, 1.28, 0.576)); stain.box((0.20, 0.16, 0.004), (-0.28, 1.55, 0.576)); stain.box((0.12, 0.30, 0.004), (0.42, 1.65, 0.576))
# steel chair bolted to the floor, facing the rear doors
cy = 1.35
metal.box((0.44, 0.44, 0.04), (0, cy, 0.92))                                                # seat
metal.box((0.44, 0.04, 0.55), (0, cy - 0.20, 1.20))                                         # back, facing the doors
for lx in (-0.19, 0.19):
    for ly in (-0.19, 0.19):
        metal.box((0.04, 0.04, 0.36), (lx, cy + ly, 0.74))                                    # legs
    metal.box((0.04, 0.38, 0.04), (lx, cy, 0.84))                                             # arms rails
    metal.box((0.05, 0.05, 0.14), (lx, cy + 0.19, 0.60)) if False else None
metal.box((0.50, 0.50, 0.02), (0, cy, 0.575))                                                # floor plate it is bolted to
for bx in (-0.22, 0.22):
    for by in (-0.22, 0.22):
        metal.cyl(0.015, 0.012, (bx, cy + by, 0.592), segs=6)
# straps: across the chest, wrists on the arms, ankles at the legs
strap.box((0.46, 0.02, 0.07), (0, cy - 0.17, 1.22))
for lx in (-0.19, 0.19):
    strap.box((0.06, 0.10, 0.012), (lx, cy + 0.02, 0.866))
    strap.box((0.06, 0.06, 0.012), (lx, cy + 0.20, 0.50)) if False else None
    strap.box((0.07, 0.04, 0.05), (lx, cy + 0.19, 0.64))
# chains hanging from the roof rail with a hook, and a ring bolted to the floor with a short chain
metal.box((1.20, 0.05, 0.04), (0, 1.00, 1.62))                                              # roof rail
for i in range(9):
    metal.torus(0.022, 0.006, (-0.35, 1.00, 1.58 - i * 0.038)) if False else None
for i in range(9):
    l = Part("tmp", "metal_dark")
for i in range(9):
    metal.box((0.012, 0.012, 0.046), (-0.40, 1.00 + (0.0 if i % 2 else 0.0), 1.57 - i * 0.04)) if False else None
for i in range(9):
    o_ = 0.012 if i % 2 else -0.012
    metal.cyl(0.011, 0.040, (-0.40 + o_, 1.00, 1.56 - i * 0.034), axis='Z', segs=6)           # chain links
metal.torus(0.03, 0.006, (-0.20, 1.00, 1.58)) if False else None
metal.box((0.03, 0.03, 0.10), (-0.40, 1.00, 1.20))
metal.torus(0.04, 0.007, (0.0, 1.78, 0.60)) if False else None
# workbench along the left wall with tools; bucket, jerrycan, rope
metal.box((0.30, 0.90, 0.04), (-0.58, 1.55, 0.95))                                          # bench top
for by in (1.15, 1.95 - 0.1):
    metal.box((0.04, 0.04, 0.38), (-0.70, by, 0.74))
    metal.box((0.04, 0.04, 0.38), (-0.46, by, 0.74))
metal.box((0.05, 0.28, 0.025), (-0.60, 1.30, 0.985))                                        # tools: hammer, pliers, saw blade
metal.box((0.07, 0.07, 0.03), (-0.60, 1.18, 0.985)); metal.box((0.025, 0.20, 0.012), (-0.52, 1.62, 0.975))
metal.box((0.05, 0.26, 0.02), (-0.62, 1.72, 0.985))
metal.cyl(0.11, 0.26, (0.52, 1.00, 0.70), segs=14, r2=0.095)                                 # bucket
metal.box((0.30, 0.12, 0.34), (0.52, 1.80, 0.74))                                            # jerrycan
rope.torus(0.07, 0.016, (-0.58, 1.05, 0.26)) if False else None
rope.cyl(0.08, 0.10, (0.50, 1.45, 0.62), segs=16, r2=0.08)                                   # rope coil on the floor
rope.cyl(0.035, 0.10, (0.50, 1.45, 0.62), segs=12)
# a caged work lamp on the roof lighting the chair
metal.box((0.26, 0.09, 0.03), (0, 1.30, 1.64))
bulb.cyl(0.035, 0.09, (0, 1.30, 1.60), segs=10)
for k in (-1, 1):
    metal.box((0.012, 0.012, 0.10), (k * 0.10, 1.30, 1.60))
for p_ in (floor, metal, strap, sheet, stain, rope, bulb):
    for v_ in p_.bm.verts: v_.co.x *= 0.80      # the cargo area of this van is narrower than the first one we built
    add(p_)

# --- cab seats
seat = Part("Seats", "strap")
for sx in (-0.33, 0.33):
    seat.box((0.44, 0.46, 0.14), (sx, -0.22, 0.72), bevel=(0.03, 2)); seat.box((0.44, 0.10, 0.62), (sx, 0.08, 1.02), bevel=(0.03, 2))
add(seat)

# --- headlamp markers
markers = []
for s, n in ((-1, "Headlamp_L"), (1, "Headlamp_R")):
    e = bpy.data.objects.new(n, None); e.location = (s * 0.58, -2.0, 0.98); sc.collection.objects.link(e); markers.append(e)

for o in objs:   # flat shading from the source is kept; just make sure every mesh has UVs for the mark
    pass

bpy.ops.object.select_all(action='DESELECT')
for o in objs + markers: o.select_set(True)
bpy.context.view_layer.objects.active = body_obj
print("triangles:", sum(len(o.data.polygons) for o in objs if o.type == 'MESH'))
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
            "headlamp_cover": ((0.7, 0.8, 0.9, 1), 0.05, 0.0), "metal_dark": ((0.07, 0.07, 0.07, 1), 0.4, 0.8), "strap": ((0.12, 0.12, 0.1, 1), 0.7, 0.0), "plastic_sheet": ((0.7, 0.75, 0.7, 1), 0.3, 0.0), "stain": ((0.08, 0.02, 0.015, 1), 0.3, 0.0), "rope": ((0.5, 0.4, 0.25, 1), 0.8, 0.0), "cargo_floor": ((0.22, 0.17, 0.12, 1), 0.7, 0.0), "bulb": ((1, 0.9, 0.6, 1), 0.1, 0.0), "interior_dark": ((0.02, 0.02, 0.02, 1), 0.9, 0.0), "trim_grey": ((0.12, 0.12, 0.12, 1), 0.5, 0.0), "bumper_grey": ((0.1, 0.1, 0.1, 1), 0.45, 0.0), "plate_blank": ((0.85, 0.85, 0.8, 1), 0.4, 0.0), "ground": ((0.12, 0.13, 0.1, 1), 0.9, 0.0)}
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
    for tag, loc in (("front", (-3.6, -5.6, 1.3)), ("rear", (4.0, 5.6, 1.6)), ("side", (7.0, 0.3, 1.1)), ("side_left", (-7.0, 0.3, 1.1)), ("front_low", (-1.2, -5.0, 0.7))):
        cam.location = loc
        d = Vector((0, 0, 0.95)) - Vector(loc)
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = os.path.join(OUT, f"van_{tag}.png")
        bpy.ops.render.render(write_still=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "PanelVan.blend"))
