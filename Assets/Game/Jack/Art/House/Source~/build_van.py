"""
Builds the unmarked panel van that comes up the track in 07_JackWakes (Car Visit). Generic Transit-style shape, no badge, no lettering.
Run:  python build_van.py -- <output folder>        (needs only the `bpy` pip package, or Blender)

Blender is Z up with the front at -Y; export is Y up, 1 unit = 1 m (same as build_house_props.py). Origin: ground level, centre of the van.
About 4.0 m long, 1.75 m wide, 1.85 m tall (Kangoo-sized, tall short-nosed panel van). Material slot names are mapped to URP materials by JackBasementHouseBuilder.Van.cs:
  interior_dark, van_paint, van_glass, trim_black, trim_grey, bumper_grey, fold_mark, chrome, steel, tire, arch_dark, headlamp_lens, headlamp_housing, indicator, taillight, plate_blank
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


objs = []


def add(p):
    o = p.build()
    objs.append(o)
    return o


# ---------------------------------------------------------------- body: side silhouette extruded, bevelled, wheel arches cut
# Small tall panel van (Kangoo-sized: about 4.0 m x 1.75 m x 1.85 m): short rounded nose, steep windscreen, tall box body.
W = 0.87
BR = 0.07   # nose corner radius (matches the body bevel)
FRONT, REAR = -2.0, 2.0
side = [(-1.93, 0.30), (FRONT, 0.45), (FRONT, 1.09), (-1.93, 1.13), (-1.55, 1.13), (-1.10, 1.12), (-0.35, 1.80), (-0.20, 1.84),
        (1.80, 1.84), (1.95, 1.75), (REAR, 1.60), (REAR, 0.50), (1.92, 0.30)]
body = Part("Body", "van_paint").poly_x(side, -W, W).bevel(0.07, 3)
body_obj = add(body)

AXLE = 1.30
WHEELS = [(-AXLE, 1), (-AXLE, -1), (AXLE, 1), (AXLE, -1)]   # (y, side)
RAD = 0.31
for y, s in WHEELS:
    bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=0.40, depth=0.5, location=(s * 0.85, y, RAD), rotation=(0, math.pi / 2, 0))
    cutter = bpy.context.active_object
    m = body_obj.modifiers.new("arch", 'BOOLEAN')
    m.operation = 'DIFFERENCE'; m.object = cutter; m.solver = 'EXACT'
    bpy.context.view_layer.objects.active = body_obj
    bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.data.objects.remove(cutter)
bm = bmesh.new(); bm.from_mesh(body_obj.data)
for f in bm.faces: f.smooth = True
for e in bm.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(35)
bm.to_mesh(body_obj.data); bm.free()

liner = Part("ArchLiners", "arch_dark")
for y, s in WHEELS:
    liner.cyl(0.40, 0.02, (s * 0.61, y, RAD), axis='X', segs=32)
add(liner)

# ---------------------------------------------------------------- openable doors: two cab doors and two rear (barn) doors
# Each door is its own object whose origin sits ON ITS HINGE LINE (vertical axis = Blender Z = Unity Y), so Unity can just rotate it.
# The body keeps a dark recess where the door was. Names: Door_Cab_XPos / Door_Cab_XNeg, Door_Rear_XPos / Door_Rear_XNeg
# (XPos = the side at +X in Blender; their hinges are the front edge of the cab door and the outer rear edge of each barn door).
GAP = 0.004


def prism(name, pts_yz, x0, x1):
    return Part(name, "interior_dark").poly_x(pts_yz, x0, x1).build()


def box_cutter(name, x0, x1, y0, y1, z0, z1):
    return Part(name, "interior_dark").box((x1 - x0, y1 - y0, z1 - z0), ((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)).build()


def boolean(target, cutter, op):
    m = target.modifiers.new("b", 'BOOLEAN')
    m.operation = op; m.object = cutter; m.solver = 'EXACT'
    if hasattr(m, "material_mode"): m.material_mode = 'TRANSFER'
    bpy.context.view_layer.objects.active = target
    bpy.ops.object.modifier_apply(modifier=m.name)


def carve_door(name, outer, inner, pivot):
    d = body_obj.copy(); d.data = body_obj.data.copy(); d.name = name; d.data.name = name
    bpy.context.scene.collection.objects.link(d)
    boolean(d, inner, 'INTERSECT')
    boolean(body_obj, outer, 'DIFFERENCE')
    d.data.transform(Matrix.Translation(-Vector(pivot)))
    d.location = pivot
    for c in (outer, inner): bpy.data.objects.remove(c)
    for o_ in (d,):
        bm_ = bmesh.new(); bm_.from_mesh(o_.data)
        for f in bm_.faces: f.smooth = True
        for e in bm_.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(35)
        bm_.to_mesh(o_.data); bm_.free()
    objs.append(d)
    return d


def cab_outline(g):
    return [(-0.98 + g, 0.42 + g), (-0.98 + g, 1.12), (-0.42 + g, 1.74 - g), (0.10 - g, 1.74 - g), (0.10 - g, 0.42 + g)]


DOORS = {}
for s, tag in ((1, "XPos"), (-1, "XNeg")):
    xa, xb = (W - 0.08, W + 0.4) if s > 0 else (-W - 0.4, -W + 0.08)
    DOORS["cab" + tag] = carve_door("Door_Cab_" + tag, prism("o", cab_outline(0.0), xa, xb), prism("i", cab_outline(GAP), xa, xb), (s * W, -0.98, 0.0))
    xo = (0.0, W + 0.4) if s > 0 else (-W - 0.4, 0.0)
    xi = (GAP, W + 0.4) if s > 0 else (-W - 0.4, -GAP)
    DOORS["rear" + tag] = carve_door("Door_Rear_" + tag,
        box_cutter("o", xo[0], xo[1], REAR - 0.08, REAR + 0.4, 0.52, 1.58),
        box_cutter("i", xi[0], xi[1], REAR - 0.08, REAR + 0.4, 0.52 + GAP, 1.58 - GAP), (s * W, REAR, 0.0))
bmb = bmesh.new(); bmb.from_mesh(body_obj.data)
for f in bmb.faces: f.smooth = True
for e in bmb.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(35)
bmb.to_mesh(body_obj.data); bmb.free()


def add_child(p, parent):
    """Builds a Part (modelled in van coordinates) and parents it to a door without moving it."""
    o = p.build()
    o.parent = parent
    o.matrix_parent_inverse = parent.matrix_world.inverted()
    objs.append(o)
    return o


# ---------------------------------------------------------------- glass
glass = Part("Glass", "van_glass")
p0, p1 = Vector((-1.10, 1.12)), Vector((-0.35, 1.80))
a_, b_ = p0.lerp(p1, 0.07), p0.lerp(p1, 0.95)
quad = [(-0.74, a_.x, a_.y), (0.74, a_.x, a_.y), (0.74, b_.x, b_.y), (-0.74, b_.x, b_.y)]
nrm = (Vector(quad[1]) - Vector(quad[0])).cross(Vector(quad[3]) - Vector(quad[0]))
glass.slab(quad if nrm.y < 0 else quad[::-1], 0.012)
for s in (-1, 1):
    x = s * (W + 0.002)
    quad = [(x, 1.38, 1.40), (x, 1.80, 1.40), (x, 1.74, 1.70), (x, 1.38, 1.70)]           # small rear quarter window
    glass.slab(quad if s > 0 else quad[::-1], 0.008 * s)
add(glass)
for s, tag in ((1, "XPos"), (-1, "XNeg")):
    dg = Part("DoorGlass_" + tag, "van_glass")
    x = s * (W + 0.002)
    quad = [(x, -0.94, 1.17), (x, -0.03, 1.17), (x, -0.03, 1.70), (x, -0.47, 1.70)]       # cab door window, raked front pillar
    dg.slab(quad if s > 0 else quad[::-1], 0.008 * s)
    add_child(dg, DOORS["cab" + tag])

# ---------------------------------------------------------------- dark trim, grey mouldings, bumpers, mirrors, wipers
trim = Part("Trim", "trim_black")
grey = Part("Mouldings", "trim_grey")
bumper = Part("Bumpers", "bumper_grey")
bumper.box((1.76, 0.14, 0.44), (0, FRONT, 0.56), bevel=(0.05, 3))       # wide front bumper
bumper.box((1.76, 0.14, 0.40), (0, REAR, 0.56), bevel=(0.05, 3))        # rear bumper
trim.box((0.95, 0.02, 0.12), (0, FRONT - 0.07, 0.40))                          # lower grille opening
trim.box((0.16, 0.02, 0.10), (-0.66, FRONT - 0.07, 0.44))                      # fog-lamp recesses (unlit)
trim.box((0.16, 0.02, 0.10), (0.66, FRONT - 0.07, 0.44))
trim.box((0.30, 0.012, 0.06), (0, FRONT - 0.002, 0.97))                          # slim upper grille between the lamps
trim.box((1.0, 0.02, 0.022), (0.05, -1.08, 1.07)); trim.box((0.7, 0.02, 0.022), (-0.55, -1.09, 1.08))   # wiper blades
for s in (-1, 1):
    grey.box((0.016, 1.10, 0.18), (s * (W + 0.008), 0.72, 0.72), bevel=(0.01, 2))    # slider cladding strip
    grey.box((0.016, 0.55, 0.16), (s * (W + 0.008), 1.62, 0.70), bevel=(0.01, 2))    # rear quarter cladding
    trim.box((0.012, 0.012, 0.95), (s * (W + 0.001), 1.22, 1.12))                  # slider / rear quarter seam
    trim.box((0.012, 0.012, 0.012), (s * (W + 0.001), 0, 0)) if False else None
    trim.box((0.02, 1.0, 0.012), (s * (W + 0.001), 0.67, 1.55)) if False else None
    grey.box((0.03, 0.14, 0.025), (s * (W + 0.014), 0.30, 1.10))                   # slider handle
trim.box((0.5, 0.025, 0.03), (0.72, -0.45, 1.86)) if False else None
add(trim); add(grey); add(bumper)
for s, tag in ((1, "XPos"), (-1, "XNeg")):
    dc = Part("DoorFittings_" + tag, "trim_grey")
    dc.box((0.016, 0.98, 0.18), (s * (W + 0.008), -0.45, 0.72), bevel=(0.01, 2))             # door cladding
    dc.box((0.03, 0.14, 0.025), (s * (W + 0.014), -0.03, 1.10))                                # handle
    add_child(dc, DOORS["cab" + tag])
    dm = Part("Mirror_" + tag, "trim_black")
    dm.box((0.16, 0.035, 0.035), (s * (W + 0.08), -0.92, 1.30))
    dm.box((0.07, 0.13, 0.20), (s * (W + 0.17), -0.92, 1.30), bevel=(0.02, 2))
    add_child(dm, DOORS["cab" + tag])
rear_trim = Part("RearHandle", "trim_grey")
for s, tag in ((1, "XPos"), (-1, "XNeg")):
    rh = Part("RearHandle_" + tag, "trim_grey").box((0.03, 0.025, 0.14), (s * 0.06, REAR + 0.012, 1.05))
    add_child(rh, DOORS["rear" + tag])

mast = Part("Aerial", "trim_black").cyl(0.006, 0.45, (0.55, -0.40, 2.05), segs=6, r2=0.003)
add(mast)

# ---------------------------------------------------------------- lamps
# Each headlamp is a real recess in the nose: a dark pocket cut into the body, a chrome reflector bowl with a bulb and an amber indicator inside,
# and a clear domed cover (slot headlamp_cover, transparent in Unity) closing it flush with the body.
refl = Part("HeadlampReflectors", "chrome")
bulbs = Part("HeadlampBulbs", "headlamp_lens")
ind = Part("Indicators", "indicator")
cover = Part("HeadlampCovers", "headlamp_cover")
LAMP = [(0.17, 0.925), (0.27, 0.975), (0.45, 1.010), (0.66, 1.012), (0.78, 0.990), (0.80, 0.925), (0.76, 0.850),
        (0.60, 0.822), (0.38, 0.826), (0.24, 0.855)]


def lamp_pts(sx, grow=0.0):
    cx = sum(p[0] for p in LAMP) / len(LAMP); cz = sum(p[1] for p in LAMP) / len(LAMP)
    pts = [(sx * (cx + (x - cx) * (1 + grow)), cz + (z - cz) * (1 + grow * 1.6)) for x, z in LAMP]
    return pts if sx > 0 else pts[::-1]


for s in (-1, 1):
    pocket = Part("lampPocket", "interior_dark")
    vs = [pocket.bm.verts.new((x, FRONT + 0.14, z)) for x, z in lamp_pts(s)]
    f = pocket.bm.faces.new(vs)
    r_ = bmesh.ops.extrude_face_region(pocket.bm, geom=[f])
    bmesh.ops.translate(pocket.bm, vec=Vector((0, -0.30, 0)), verts=[v for v in r_["geom"] if isinstance(v, bmesh.types.BMVert)])
    po = pocket.build()
    boolean(body_obj, po, 'DIFFERENCE')
    bpy.data.objects.remove(po)
    ax, az = s * 0.52, 0.92                       # main reflector
    refl.lathe([(0.0, -0.06), (0.05, -0.055), (0.09, -0.035), (0.115, -0.005), (0.125, 0.0), (0.13, 0.0), (0.13, -0.03), (0.10, -0.07), (0.0, -0.09)],
               (ax, FRONT + 0.075, az), axis='Y', segs=28)
    bulbs.cyl(0.028, 0.05, (ax, FRONT + 0.055, az), axis='Y', segs=12)
    refl.lathe([(0.0, -0.04), (0.03, -0.035), (0.05, -0.012), (0.055, 0.0), (0.06, 0.0), (0.06, -0.02), (0.0, -0.05)],
               (s * 0.72, FRONT + 0.085, 0.915), axis='Y', segs=20)
    ind.cyl(0.03, 0.03, (s * 0.72, FRONT + 0.06, 0.915), axis='Y', segs=12)
    cover.dome_xz(lamp_pts(s, -0.02), FRONT + 0.05, FRONT - 0.004, rings=0)
add(refl); add(bulbs); add(ind); add(cover)

tail = Part("Taillights", "taillight")
for s in (-1, 1):
    tail.box((0.09, 0.08, 0.52), (s * 0.78, REAR + 0.004, 1.20), bevel=(0.02, 2))
add(tail)

plate = Part("Plates", "plate_blank")
plate.box((0.52, 0.01, 0.11), (0, FRONT - 0.075, 0.62))
plate.box((0.52, 0.01, 0.11), (0, REAR + 0.075, 0.62))
add(plate)

# ---------------------------------------------------------------- the Fold's hand-painted mark on both sides of the sliding door (logo only, no lettering)
def mark_panel(side):
    x = side * (W + 0.004)
    y0, y1, z0, z1 = 0.36, 1.00, 0.86, 1.50
    me = bpy.data.meshes.new("FoldMark")
    vs = [(x, y0, z0), (x, y1, z0), (x, y1, z1), (x, y0, z1)]
    me.from_pydata(vs, [], [(0, 1, 2, 3)] if side > 0 else [(3, 2, 1, 0)])
    me.update()
    uv = me.uv_layers.new(name="UVMap")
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
under = Part("Underbody", "trim_black").box((1.45, 3.5, 0.20), (0, 0, 0.30))
add(under)

# ---------------------------------------------------------------- wheels
tire = Part("Tires", "tire")
rim = Part("Rims", "steel")
for y, s in WHEELS:
    x = s * 0.70
    tp = [(0.17, -0.10), (0.27, -0.10), (0.295, -0.075), (0.307, -0.04), (0.31, 0.0), (0.307, 0.04), (0.295, 0.075), (0.27, 0.10), (0.17, 0.10)]
    tire.lathe(tp, (x, y, RAD), axis='X')
    rp = [(0.0, 0.07), (0.10, 0.07), (0.13, 0.085), (0.175, 0.085), (0.175, 0.03), (0.165, -0.09), (0.04, -0.09), (0.0, -0.09)]
    rim.lathe(rp, (x, y, RAD), axis='X')
    for i in range(5):
        a = i * 2 * math.pi / 5
        rim.cyl(0.012, 0.03, (x + s * 0.09, y + 0.07 * math.cos(a), RAD + 0.07 * math.sin(a)), axis='X', segs=8)
add(tire); add(rim)

# ---------------------------------------------------------------- headlamp markers (empties, exported as nodes)
markers = []
for s, n in ((-1, "Headlamp_L"), (1, "Headlamp_R")):
    e = bpy.data.objects.new(n, None)
    e.location = (s * 0.52, FRONT - 0.04, 0.92)
    bpy.context.scene.collection.objects.link(e)
    markers.append(e)

# ---------------------------------------------------------------- cargo area: hollowed out and dressed as a captor's workshop (seen through the rear doors)
CAV = box_cutter("cavity", -0.74, 0.74, 0.56, REAR + 0.2, 0.55, 1.66)
boolean(body_obj, CAV, 'DIFFERENCE'); bpy.data.objects.remove(CAV)
bmc = bmesh.new(); bmc.from_mesh(body_obj.data)
for f in bmc.faces: f.smooth = True
for e in bmc.edges: e.smooth = len(e.link_faces) == 2 and e.calc_face_angle(0) < math.radians(35)
bmc.to_mesh(body_obj.data); bmc.free()

metal = Part("CargoMetal", "metal_dark")
strap = Part("CargoStraps", "strap")
sheet = Part("CargoSheeting", "plastic_sheet")
stain = Part("CargoStains", "stain")
rope = Part("CargoRope", "rope")
floor = Part("CargoFloor", "cargo_floor")
bulb = Part("CargoLamp", "bulb")
floor.box((1.48, 1.40, 0.02), (0, 1.28, 0.555))                                            # ply floor
for i in range(14):
    metal.box((1.48, 0.012, 0.008), (0, 0.60 + i * 0.10, 0.567))                          # ribs / battens
# bulkhead behind the seats, with a small grille in it
metal.box((1.48, 0.03, 1.10), (0, 0.575, 1.10))
metal.box((0.30, 0.01, 0.14), (0, 0.595, 1.35))
# plastic sheeting stapled over the walls and part of the roof, slightly loose and wrinkled
for sx in (-1, 1):
    sheet.box((0.012, 1.30, 1.00), (sx * 0.735, 1.30, 1.10))
    sheet.box((0.012, 0.50, 0.70), (sx * 0.728, 1.80, 1.00))
sheet.box((1.20, 1.30, 0.010), (0, 1.30, 1.655))
sheet.box((1.30, 0.70, 0.010), (0, 1.55, 0.568))                                          # sheet on the floor under the chair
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
    add(p_)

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
