"""
Builds a game-ready compact hatchback CAR INTERIOR (left-hand drive) for "The Way Back".

Run modes
  GUI (watch it build):  blender --python build_car_interior.py
      Adds one part every ~1.5 s with bpy.app.timers, frames the 3D view on each part
      (Material Preview), then renders previews, saves the .blend and exports the FBX.
      The Blender window stays open.
  Headless:              blender --background --python build_car_interior.py

Conventions
  Blender: Z up, car faces -Y, origin at floor centre, 1 unit = 1 m.
  Unity (after FBX export Forward -Z / Up Y, Apply Transform): faces +Z, Y up.
  Blender +X = Unity -X, so the driver (Unity x = -0.38) sits at Blender x = +0.38.
  Layout matches the placeholder CarInterior prefab in PrefabBuilder.cs (Unity coordinates):
  seat centre x = -0.38 / +0.38, z = 0.15, cushion top 0.43, dashboard ~1.0-1.5 ahead,
  roof 1.32, steering wheel hub (-0.38, 0.92, 0.85).

Outputs (relative to this script's folder, which is CarInterior/Source~)
  ../CarInterior.fbx, ../previews/*.png, ./CarInterior.blend
  Source~ ends with "~", so Unity ignores the .blend and .py (no duplicate model import).
"""
import bpy, bmesh, math, os, sys, importlib
from mathutils import Vector, Matrix, Euler

SRC_DIR = os.path.dirname(os.path.abspath(__file__))
OUT_DIR = os.path.dirname(SRC_DIR)
PREVIEW_DIR = os.path.join(OUT_DIR, "previews")
FBX_PATH = os.path.join(OUT_DIR, "CarInterior.fbx")
BLEND_PATH = os.path.join(SRC_DIR, "CarInterior.blend")
STEP_SECONDS = 1.5
TEX_DIR = os.path.join(OUT_DIR, "Textures")
if SRC_DIR not in sys.path:
    sys.path.insert(0, SRC_DIR)
import car_textures
importlib.reload(car_textures)

FAB, PLA, MET, GLA, PNT, DSP = range(6)
MAT_DEFS = [
    # name, base colour, roughness, metallic, alpha
    ("Trim_Fabric", (0.045, 0.047, 0.05), 0.95, 0.0, 1.0),
    ("Trim_Plastic", (0.022, 0.022, 0.024), 0.55, 0.0, 1.0),
    ("Trim_Metal", (0.55, 0.56, 0.58), 0.3, 1.0, 1.0),
    ("Glass", (0.75, 0.8, 0.85), 0.03, 0.0, 0.2),
    ("Body_Paint", (0.10, 0.13, 0.17), 0.3, 0.6, 1.0),
    ("Display", (0.01, 0.012, 0.015), 0.15, 0.0, 1.0),
]
MATS = []


def rad(v):
    return [math.radians(a) for a in v]


# --------------------------------------------------------------------------- materials
def make_materials():
    MATS.clear()
    for name, col, rough, metal, alpha in MAT_DEFS:
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        if m.node_tree is None:
            try:
                m.use_nodes = True
            except Exception:
                pass
        nt = m.node_tree
        bsdf = None
        if nt:
            bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            if bsdf is None:
                bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
                out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None) or nt.nodes.new("ShaderNodeOutputMaterial")
                nt.links.new(bsdf.outputs[0], out.inputs[0])
        if bsdf:
            def setin(key, val):
                if key in bsdf.inputs:
                    bsdf.inputs[key].default_value = val
            setin("Base Color", (*col, 1.0))
            setin("Roughness", rough)
            setin("Metallic", metal)
            setin("Alpha", alpha)
            if name == "Glass":
                setin("Transmission Weight", 1.0)
            if name == "Display":
                setin("Emission Color", (0.15, 0.35, 0.6, 1.0))
                setin("Emission Strength", 0.6)
        m.diffuse_color = (*col, alpha)
        m.roughness = rough
        m.metallic = metal
        try:
            if alpha < 1.0:
                m.surface_render_method = 'BLENDED'
        except Exception:
            pass
        MATS.append(m)


# --------------------------------------------------------------------------- geometry helpers
class Part:
    def __init__(self, name, origin=(0, 0, 0)):
        self.name = name
        self.origin = Vector(origin)
        self.bm = bmesh.new()


def _faces_of(verts):
    fs = set()
    for v in verts:
        fs.update(v.link_faces)
    return fs


def _bevel(bm, edges, offset, segs):
    if offset > 0 and edges:
        bmesh.ops.bevel(bm, geom=list(edges), offset=offset, offset_type='OFFSET',
                        segments=segs, profile=0.5, affect='EDGES', clamp_overlap=True)


def box(p, center, size, mat, rot=(0, 0, 0), bevel=0.0, segs=2, pivot=None, prot=(0, 0, 0)):
    """Box of 'size' at 'center'. With pivot, center/rot are local to a frame at pivot rotated by prot."""
    bm = p.bm
    verts = bmesh.ops.create_cube(bm, size=1.0)['verts']
    M = Matrix.Translation(Vector(center)) @ Euler(rad(rot), 'XYZ').to_matrix().to_4x4() @ Matrix.Diagonal((*size, 1.0))
    if pivot is not None:
        M = Matrix.Translation(Vector(pivot)) @ Euler(rad(prot), 'XYZ').to_matrix().to_4x4() @ M
    bmesh.ops.transform(bm, matrix=M, verts=verts)
    faces = _faces_of(verts)
    for f in faces:
        f.material_index = mat
    _bevel(bm, {e for f in faces for e in f.edges}, min(bevel, 0.45 * min(size)), segs)


def pw(pivot, prot, local):
    return Vector(pivot) + Euler(rad(prot), 'XYZ').to_matrix() @ Vector(local)


def cyl(p, a, b, r1, mat, r2=None, segs=16, caps=True):
    a, b = Vector(a), Vector(b)
    d = b - a
    q = d.normalized().to_track_quat('Z', 'Y')
    M = Matrix.Translation((a + b) / 2) @ q.to_matrix().to_4x4()
    verts = bmesh.ops.create_cone(p.bm, cap_ends=caps, cap_tris=False, segments=segs, radius1=r1,
                                  radius2=r1 if r2 is None else r2, depth=d.length, matrix=M)['verts']
    for f in _faces_of(verts):
        f.material_index = mat


def sphere(p, c, r, mat, u=12, v=8):
    verts = bmesh.ops.create_uvsphere(p.bm, u_segments=u, v_segments=v, radius=r,
                                      matrix=Matrix.Translation(Vector(c)))['verts']
    for f in _faces_of(verts):
        f.material_index = mat


def beam(p, p0, p1, w, h, mat, up=(0, 0, 1), bevel=0.0, segs=2):
    """Box running from p0 to p1; w across (perpendicular to 'up'), h along 'up'."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    f = d.normalized()
    side = f.cross(Vector(up)).normalized()
    u = side.cross(f).normalized()
    R = Matrix((side, f, u)).transposed().to_4x4()
    bm = p.bm
    verts = bmesh.ops.create_cube(bm, size=1.0)['verts']
    M = Matrix.Translation((p0 + p1) / 2) @ R @ Matrix.Diagonal((w, d.length, h, 1.0))
    bmesh.ops.transform(bm, matrix=M, verts=verts)
    faces = _faces_of(verts)
    for fc in faces:
        fc.material_index = mat
    _bevel(bm, {e for fc in faces for e in fc.edges}, min(bevel, 0.45 * min(w, h)), segs)


def prism(p, prof, axis, a0, a1, mat, bevel=0.0, segs=2, cap_mats=None):
    """Extrudes a closed 2D profile along an axis ('x': profile is (y,z); 'y': (x,z); 'z': (x,y))."""
    bm = p.bm

    def P(a, s, t):
        return (a, s, t) if axis == 'x' else ((s, a, t) if axis == 'y' else (s, t, a))
    v0 = [bm.verts.new(P(a0, s, t)) for s, t in prof]
    v1 = [bm.verts.new(P(a1, s, t)) for s, t in prof]
    n = len(prof)
    faces = [bm.faces.new((v0[i], v0[(i + 1) % n], v1[(i + 1) % n], v1[i])) for i in range(n)]
    c0 = bm.faces.new(v0)
    c1 = bm.faces.new(v1)
    for f in faces + [c0, c1]:
        f.material_index = mat
    if cap_mats:
        c0.material_index, c1.material_index = cap_mats
    _bevel(bm, set(c0.edges) | set(c1.edges), bevel, segs)


def torus(p, center, X, Y, R, r, mat, nM=32, nm=8, squash=1.0):
    bm = p.bm
    center, X, Y = Vector(center), Vector(X).normalized(), Vector(Y).normalized()
    Z = X.cross(Y)
    rings = []
    for i in range(nM):
        a = 2 * math.pi * i / nM
        dv = X * math.cos(a) + Y * math.sin(a)
        rings.append([bm.verts.new(center + dv * (R + r * math.cos(2 * math.pi * j / nm))
                                   + Z * (r * squash * math.sin(2 * math.pi * j / nm))) for j in range(nm)])
    for i in range(nM):
        for j in range(nm):
            i1, j1 = (i + 1) % nM, (j + 1) % nm
            bm.faces.new((rings[i][j], rings[i1][j], rings[i1][j1], rings[i][j1])).material_index = mat


def plate(p, fn, nu, nv, thick, mat):
    """Curved panel: fn(u,v)->(x,y,z) is the lower surface; thickness goes +Z."""
    bm = p.bm
    lo = [[bm.verts.new(fn(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
    hi = [[bm.verts.new(Vector(fn(i / nu, j / nv)) + Vector((0, 0, thick))) for j in range(nv + 1)] for i in range(nu + 1)]
    fs = []
    for i in range(nu):
        for j in range(nv):
            fs.append(bm.faces.new((lo[i][j], lo[i][j + 1], lo[i + 1][j + 1], lo[i + 1][j])))
            fs.append(bm.faces.new((hi[i][j], hi[i + 1][j], hi[i + 1][j + 1], hi[i][j + 1])))
    border = [(i, 0) for i in range(nu)] + [(nu, j) for j in range(nv)] + \
             [(i, nv) for i in range(nu, 0, -1)] + [(0, j) for j in range(nv, 0, -1)]
    for k in range(len(border)):
        a, b = border[k], border[(k + 1) % len(border)]
        fs.append(bm.faces.new((lo[a[0]][a[1]], lo[b[0]][b[1]], hi[b[0]][b[1]], hi[a[0]][a[1]])))
    for f in fs:
        f.material_index = mat


def slab(p, corners, t, mat):
    bm = p.bm
    c = [Vector(x) for x in corners]
    n = (c[1] - c[0]).cross(c[2] - c[0]).normalized() * t
    a = [bm.verts.new(x) for x in c]
    b = [bm.verts.new(x + n) for x in c]
    k = len(c)
    fs = [bm.faces.new(a), bm.faces.new(list(reversed(b)))]
    fs += [bm.faces.new((a[i], b[i], b[(i + 1) % k], a[(i + 1) % k])) for i in range(k)]
    for f in fs:
        f.material_index = mat


# --------------------------------------------------------------------------- parts
DX, PX = 0.38, -0.38          # driver (+X in Blender = Unity left), passenger
SEAT_Y = -0.15                 # front seat centre (Unity z = +0.15)
DRIVER_SEAT_Y = -0.53          # driver's seat further forward (Unity z = +0.53), so the driver sits back with bent arms.
                               # Unity's PrefabBuilder moves the seat there too until this FBX is re-exported.
HUB = Vector((DX, -0.85, 0.92))
WHEEL_N = Vector((0, math.cos(math.radians(25)), math.sin(math.radians(25))))   # towards driver
WHEEL_U = Vector((0, -math.sin(math.radians(25)), math.cos(math.radians(25))))  # 12 o'clock
X = Vector((1, 0, 0))


def build_floor():
    p = Part("Floor")
    box(p, (0, 0.155, 0.085), (1.48, 2.75, 0.05), FAB)                       # carpet y -1.22..1.53
    prism(p, [(-1.20, 0.06), (-1.20, 0.11), (-1.50, 0.46), (-1.57, 0.46), (-1.57, 0.06)], 'x', -0.74, 0.74, FAB)
    prism(p, [(-0.15, 0.11), (-0.13, 0.20), (-0.08, 0.25), (0.08, 0.25), (0.13, 0.20), (0.15, 0.11)], 'y', -1.45, 0.9, FAB, bevel=0.02)
    box(p, (0, 1.265, 0.27), (1.32, 0.53, 0.32), FAB, bevel=0.02)              # boot floor
    for s in (1, -1):
        box(p, (s * 0.715, -0.05, 0.145), (0.05, 2.3, 0.07), PLA, bevel=0.01)   # sill trims
        box(p, (s * 0.70, -1.35, 0.30), (0.08, 0.32, 0.40), PLA, bevel=0.02)    # kick panels
    return p


def build_dashboard():
    p = Part("Dashboard")
    prof = [(-1.57, 0.93), (-1.40, 0.975), (-1.22, 0.985), (-1.08, 0.975), (-1.00, 0.955), (-0.975, 0.92),
            (-0.985, 0.86), (-1.02, 0.80), (-1.04, 0.70), (-1.08, 0.60), (-1.16, 0.52), (-1.30, 0.47), (-1.57, 0.44)]
    prism(p, prof, 'x', -0.73, 0.73, PLA, bevel=0.025, segs=3)
    box(p, (0, -1.30, 0.983), (1.40, 0.36, 0.006), FAB)                         # soft-touch top pad
    box(p, (-0.40, -1.042, 0.698), (0.42, 0.02, 0.18), PLA, rot=(-16.7, 0, 0), bevel=0.01)   # glovebox lid
    box(p, (-0.40, -1.025, 0.76), (0.10, 0.012, 0.018), MET, rot=(-16.7, 0, 0), bevel=0.004)  # glovebox latch
    # air vents: outer pair high on the face, centre pair under the screen
    for x, y, z, tilt in ((0.64, -0.965, 0.885, -9.5), (-0.64, -0.965, 0.885, -9.5),
                          (0.09, -1.012, 0.78, -11), (-0.09, -1.012, 0.78, -11)):
        box(p, (x, y, z), (0.13, 0.02, 0.065), PLA, rot=(tilt, 0, 0), bevel=0.008)
        for k in (-1, 0, 1):
            box(p, (x, y + 0.008, z + k * 0.018), (0.11, 0.012, 0.004), MET, rot=(tilt, 0, 0))
    # infotainment screen + bezel
    box(p, (0, -0.968, 0.905), (0.25, 0.02, 0.14), PLA, rot=(-9.5, 0, 0), bevel=0.008)
    box(p, (0, -0.958, 0.905), (0.225, 0.004, 0.118), DSP, rot=(-9.5, 0, 0))
    # climate panel with three knobs
    box(p, (0, -1.052, 0.672), (0.26, 0.016, 0.075), PLA, rot=(-17, 0, 0), bevel=0.006)
    for x in (-0.075, 0, 0.075):
        cyl(p, (x, -1.05, 0.672), (x, -1.025, 0.678), 0.022, MET, segs=16)
    # hazard switch
    box(p, (0, -0.99, 0.82), (0.03, 0.012, 0.018), PLA, rot=(-11, 0, 0))
    return p


def build_cluster():
    p = Part("InstrumentCluster", origin=(DX, -1.12, 1.0))
    prism(p, [(-1.03, 1.06), (-1.035, 1.072), (-1.13, 1.082), (-1.20, 1.055), (-1.21, 0.975),
              (-1.13, 0.975), (-1.125, 1.04), (-1.045, 1.052)], 'x', DX - 0.18, DX + 0.18, PLA, bevel=0.012)
    for s in (-1, 1):
        box(p, (DX + s * 0.175, -1.115, 1.02), (0.02, 0.17, 0.10), PLA, bevel=0.006)
    box(p, (DX, -1.125, 1.008), (0.34, 0.012, 0.075), DSP)
    for x in (DX - 0.085, DX + 0.085):
        cyl(p, (x, -1.12, 1.008), (x, -1.114, 1.008), 0.034, DSP, segs=24)
        torus(p, (x, -1.113, 1.008), (1, 0, 0), (0, 0, 1), 0.035, 0.0035, MET, nM=24, nm=6)
        beam(p, (x, -1.111, 1.008), (x - 0.02, -1.111, 1.028), 0.003, 0.002, MET, up=(0, 1, 0))   # needle
    box(p, (DX, -1.117, 1.005), (0.07, 0.004, 0.045), DSP)                     # centre trip display
    return p


def build_steering_wheel():
    p = Part("SteeringWheel", origin=HUB)
    Xw, Uw, N = X, WHEEL_U, WHEEL_N
    torus(p, HUB, Xw, Uw, 0.183, 0.016, PLA, nM=40, nm=8, squash=1.25)
    cyl(p, HUB - N * 0.03, HUB + N * 0.03, 0.068, PLA, segs=20)               # airbag cover
    cyl(p, HUB - N * 0.09, HUB - N * 0.03, 0.03, PLA, r2=0.055, segs=16, caps=False)
    for d, w in ((Xw, 0.045), (-Xw, 0.045), (-Uw, 0.05)):
        beam(p, HUB + d * 0.06 - N * 0.005, HUB + d * 0.175 - N * 0.012, w, 0.016, MET, up=N, bevel=0.005)
    box(p, HUB + N * 0.031, (0.035, 0.002, 0.02), MET)                          # badge (rough)
    return p


def build_column():
    p = Part("SteeringColumn", origin=HUB - WHEEL_N * 0.2)
    N = WHEEL_N
    cyl(p, HUB - N * 0.09, HUB - N * 0.32, 0.045, PLA, r2=0.062, segs=16)
    for s in (1, -1):   # indicator / wiper stalks
        a = HUB - N * 0.11 + X * s * 0.04
        beam(p, a, a + X * s * 0.13 - WHEEL_U * 0.015 + N * 0.02, 0.016, 0.016, PLA, bevel=0.005)
    return p


def build_front_seat(name, cx, y=SEAT_Y):
    s_out = 1 if cx > 0 else -1          # outboard direction (towards the door)
    p = Part(name, origin=(cx, y, 0.0))
    box(p, (cx, y, 0.21), (0.40, 0.46, 0.20), PLA, bevel=0.02)                          # base riser
    for k in (-1, 1):
        beam(p, (cx + k * 0.17, y - 0.38, 0.125), (cx + k * 0.17, y + 0.34, 0.125), 0.03, 0.025, MET, bevel=0.005)
    box(p, (cx, y - 0.01, 0.385), (0.36, 0.50, 0.09), FAB, rot=(-4, 0, 0), bevel=0.035, segs=3)   # cushion
    for k in (-1, 1):
        box(p, (cx + k * 0.215, y - 0.01, 0.40), (0.08, 0.50, 0.12), FAB, rot=(-4, -8 * k, 0), bevel=0.03, segs=3)
    pivot, prot = (cx, y + 0.25, 0.40), (-14, 0, 0)
    box(p, (0, 0.03, 0.34), (0.36, 0.11, 0.60), FAB, bevel=0.04, segs=3, pivot=pivot, prot=prot)   # back pad
    for k in (-1, 1):
        box(p, (k * 0.215, -0.01, 0.30), (0.08, 0.15, 0.52), FAB, rot=(0, 0, -12 * k), bevel=0.03, segs=3, pivot=pivot, prot=prot)
    box(p, (0, 0.085, 0.33), (0.50, 0.03, 0.62), PLA, bevel=0.012, pivot=pivot, prot=prot)        # back shell
    box(p, (0, 0.05, 0.77), (0.26, 0.09, 0.17), FAB, bevel=0.035, segs=3, pivot=pivot, prot=prot)  # headrest
    for k in (-1, 1):
        cyl(p, pw(pivot, prot, (k * 0.07, 0.05, 0.62)), pw(pivot, prot, (k * 0.07, 0.05, 0.69)), 0.0065, MET, segs=8)
    box(p, (cx + s_out * 0.258, y - 0.02, 0.30), (0.02, 0.42, 0.11), PLA, bevel=0.008)              # side trim
    beam(p, (cx + s_out * 0.27, y - 0.15, 0.27), (cx + s_out * 0.27, y - 0.30, 0.25), 0.02, 0.015, PLA)  # lever
    return p


def build_rear_seat():
    p = Part("Seat_Rear", origin=(0, 0.76, 0.0))
    box(p, (0, 0.80, 0.21), (1.28, 0.40, 0.20), PLA, bevel=0.02)
    box(p, (0, 0.76, 0.36), (1.28, 0.48, 0.12), FAB, rot=(-5, 0, 0), bevel=0.045, segs=3)
    pivot, prot = (0, 0.99, 0.40), (-22, 0, 0)
    for xc, w in ((-0.25, 0.78), (0.395, 0.51)):    # 60/40 split back
        box(p, (xc, 0.05, 0.30), (w - 0.01, 0.12, 0.58), FAB, bevel=0.045, segs=3, pivot=pivot, prot=prot)
    for xc in (-0.42, 0.42):
        box(p, (xc, 0.07, 0.66), (0.24, 0.08, 0.13), FAB, bevel=0.03, segs=3, pivot=pivot, prot=prot)
        for k in (-1, 1):
            cyl(p, pw(pivot, prot, (xc + k * 0.06, 0.07, 0.57)), pw(pivot, prot, (xc + k * 0.06, 0.07, 0.60)), 0.006, MET, segs=8)
    return p


def build_console():
    p = Part("CentreConsole", origin=(0, -0.5, 0.11))
    prism(p, [(-1.12, 0.62), (-1.045, 0.62), (-0.90, 0.40), (-0.55, 0.37), (-0.03, 0.37), (-0.03, 0.25), (-1.12, 0.25)],
          'x', -0.115, 0.115, PLA, bevel=0.015, segs=2)
    box(p, (0, 0.12, 0.43), (0.21, 0.30, 0.20), PLA, bevel=0.02)                 # armrest box
    box(p, (0, 0.12, 0.54), (0.20, 0.30, 0.03), FAB, bevel=0.012, segs=3)          # armrest pad
    for yc in (-0.47, -0.38):                                                     # cupholders
        torus(p, (0, yc, 0.372), (1, 0, 0), (0, 1, 0), 0.037, 0.004, MET, nM=20, nm=6)
        cyl(p, (0, yc, 0.372), (0, yc, 0.30), 0.036, PLA, segs=20, caps=False)
    torus(p, (0, -0.665, 0.377), (1, 0, 0), (0, 1, 0), 0.06, 0.006, MET, nM=24, nm=6)  # gear surround
    return p


def build_gear_lever():
    p = Part("GearLever", origin=(0, -0.665, 0.375))
    cyl(p, (0, -0.665, 0.372), (0, -0.675, 0.43), 0.058, FAB, r2=0.016, segs=14, caps=False)   # gaiter
    cyl(p, (0, -0.675, 0.42), (0, -0.69, 0.52), 0.009, MET, segs=10)
    sphere(p, (0, -0.692, 0.545), 0.029, PLA)
    return p


def build_handbrake():
    p = Part("Handbrake", origin=(0, -0.05, 0.38))
    beam(p, (0, -0.04, 0.375), (0, -0.27, 0.445), 0.038, 0.035, PLA, up=(0, 0, 1), bevel=0.01)
    cyl(p, (0, -0.27, 0.445), (0, -0.29, 0.451), 0.009, MET, segs=10)
    return p


def build_pedals():
    p = Part("Pedals", origin=(0.39, -1.25, 0.11))
    for x in (0.53, 0.41):          # clutch, brake (LHD: clutch outermost)
        beam(p, (x, -1.31, 0.56), (x, -1.215, 0.26), 0.015, 0.025, MET, up=(0, 1, 0))
        box(p, (x, -1.205, 0.245), (0.075, 0.018, 0.07), PLA, rot=(20, 0, 0), bevel=0.005)
    beam(p, (0.25, -1.33, 0.52), (0.25, -1.285, 0.31), 0.012, 0.02, MET, up=(0, 1, 0))
    box(p, (0.25, -1.265, 0.225), (0.06, 0.015, 0.17), PLA, rot=(35, 0, 0), bevel=0.005)
    box(p, (0.62, -1.24, 0.20), (0.07, 0.02, 0.14), PLA, rot=(40, 0, 0), bevel=0.005)   # dead pedal
    return p


def build_door(name, s, front):
    y0, y1 = (-1.12, 0.25) if front else (0.25, 1.15)
    hinge_y = y0 if front else 0.25
    p = Part(name, origin=(s * 0.78, hinge_y, 0.5))
    xi, xo = s * 0.74, s * 0.81
    if front:
        prof = [(-1.12, 0.14), (0.24, 0.14), (0.24, 0.95), (-1.30, 0.95), (-1.25, 0.60)]
    else:
        prof = [(0.26, 0.14), (1.10, 0.14), (1.14, 0.60), (1.12, 0.95), (0.26, 0.95)]
    prism(p, prof, 'x', xi, xo, PLA, bevel=0.012, cap_mats=(PLA, PNT))
    ya, yb = (-1.0, 0.18) if front else (0.32, 1.06)
    ym, L = (ya + yb) / 2, yb - ya
    box(p, (s * 0.736, ym, 0.75), (0.008, L - 0.1, 0.18), FAB, bevel=0.003)          # fabric insert
    box(p, (s * 0.705, ym + 0.03, 0.62), (0.07, min(0.38, L * 0.45), 0.05), PLA, bevel=0.015, segs=3)  # armrest
    box(p, (s * 0.712, ym + 0.03, 0.685), (0.025, 0.16, 0.045), PLA, bevel=0.008)     # pull handle
    box(p, (s * 0.71, ym, 0.26), (0.06, L * 0.65, 0.12), PLA, bevel=0.012)            # door pocket
    box(p, (s * 0.765, ym, 0.955), (0.07, L, 0.02), PLA, bevel=0.006)                 # belt trim
    hy = ya + 0.18
    box(p, (s * 0.736, hy, 0.83), (0.01, 0.14, 0.05), PLA, bevel=0.004)               # handle recess
    beam(p, (s * 0.728, hy - 0.05, 0.83), (s * 0.728, hy + 0.06, 0.83), 0.012, 0.022, MET, up=(0, 0, 1), bevel=0.004)
    if front:
        cyl(p, (s * 0.742, ya + 0.22, 0.34), (s * 0.732, ya + 0.22, 0.34), 0.075, PLA, segs=24)   # speaker grille
        box(p, (s * 0.69, ym + 0.17, 0.65), (0.05, 0.10, 0.02), PLA, bevel=0.004)                 # window switches
        # window frame (front edge is covered by the A-pillar)
        beam(p, (s * 0.66, -0.88, 1.265), (s * 0.66, 0.20, 1.265), 0.03, 0.03, PLA, bevel=0.006)
        beam(p, (s * 0.765, 0.21, 0.965), (s * 0.66, 0.21, 1.265), 0.03, 0.03, PLA, up=(0, 1, 0), bevel=0.006)
        # wing mirror
        box(p, (s * 0.79, -1.40, 0.95), (0.06, 0.22, 0.06), PNT, bevel=0.01)
        beam(p, (s * 0.80, -1.30, 0.97), (s * 0.88, -1.29, 0.99), 0.04, 0.03, PNT, bevel=0.008)
        box(p, (s * 0.95, -1.29, 1.00), (0.16, 0.08, 0.11), PNT, bevel=0.025, segs=3)
        box(p, (s * 0.95, -1.249, 1.00), (0.13, 0.004, 0.085), MET)
    else:
        beam(p, (s * 0.66, 0.30, 1.265), (s * 0.66, 1.08, 1.255), 0.03, 0.03, PLA, bevel=0.006)
        beam(p, (s * 0.765, 0.29, 0.965), (s * 0.66, 0.29, 1.265), 0.03, 0.03, PLA, up=(0, 1, 0), bevel=0.006)
        beam(p, (s * 0.765, 1.12, 0.965), (s * 0.66, 1.08, 1.255), 0.03, 0.03, PLA, up=(0, 1, 0), bevel=0.006)
    return p


def build_pillars():
    p = Part("Pillars")
    for s in (1, -1):
        beam(p, (s * 0.73, -1.53, 0.94), (s * 0.635, -0.86, 1.275), 0.09, 0.06, PLA, up=(s, 0, 0), bevel=0.02, segs=3)   # A
        beam(p, (s * 0.755, 0.25, 0.14), (s * 0.655, 0.25, 1.275), 0.11, 0.05, PLA, up=(s, 0, 0), bevel=0.015, segs=3)   # B
        beam(p, (s * 0.755, 1.24, 0.95), (s * 0.65, 1.30, 1.27), 0.26, 0.05, PLA, up=(s, 0, 0), bevel=0.015, segs=3)     # C
        beam(p, (s * 0.655, -0.88, 1.275), (s * 0.655, 1.36, 1.275), 0.06, 0.04, FAB, bevel=0.012)                       # roof rail
    beam(p, (-0.66, -0.87, 1.275), (0.66, -0.87, 1.275), 0.08, 0.04, FAB, bevel=0.012)     # windscreen header
    beam(p, (-0.66, 1.355, 1.272), (0.66, 1.355, 1.272), 0.06, 0.04, FAB, bevel=0.012)     # rear header
    return p


def build_seatbelts():
    p = Part("Seatbelts")
    for s, cx in ((1, DX), (-1, PX)):
        beam(p, (s * 0.632, 0.215, 1.16), (s * 0.712, 0.215, 0.22), 0.045, 0.004, FAB, up=(s, 0, 0))
        box(p, (s * 0.635, 0.215, 1.17), (0.02, 0.06, 0.05), PLA, bevel=0.006)          # shoulder anchor
        bx = cx - s * 0.265
        sy = DRIVER_SEAT_Y if cx == DX else SEAT_Y
        beam(p, (bx, sy + 0.24, 0.32), (bx, sy + 0.22, 0.44), 0.02, 0.012, PLA, up=(1, 0, 0))
        box(p, (bx, sy + 0.215, 0.47), (0.03, 0.03, 0.07), PLA, rot=(-15, 0, 0), bevel=0.008)
    return p


def build_headliner():
    p = Part("RoofLining")
    plate(p, lambda u, v: (-0.64 + 1.28 * u, -0.86 + 2.2 * v, 1.30 - 0.025 * ((2 * u - 1) ** 4) - 0.015 * ((2 * v - 1) ** 4)),
          10, 14, 0.015, FAB)
    box(p, (0, -0.76, 1.285), (0.22, 0.11, 0.03), PLA, bevel=0.01)          # overhead console
    box(p, (0, -0.76, 1.269), (0.12, 0.05, 0.004), DSP)                      # dome light lens
    return p


def build_sun_visors():
    p = Part("SunVisors", origin=(0, -0.80, 1.26))
    for x in (0.33, -0.33):
        box(p, (x, -0.80, 1.255), (0.36, 0.17, 0.025), FAB, rot=(-6, 0, 0), bevel=0.01, segs=2)
        cyl(p, (x - 0.19, -0.73, 1.27), (x + 0.19, -0.73, 1.27), 0.006, MET, segs=8)
    return p


def build_mirror():
    p = Part("RearViewMirror", origin=(0, -0.87, 1.20))
    cyl(p, (0, -0.81, 1.285), (0, -0.86, 1.225), 0.008, MET, segs=8)
    box(p, (0, -0.873, 1.20), (0.24, 0.035, 0.07), PLA, bevel=0.015, segs=3)
    box(p, (0, -0.855, 1.20), (0.22, 0.004, 0.055), MET)
    return p


def build_rear_trim():
    p = Part("RearTrim", origin=(0, 1.35, 0.5))
    box(p, (0, 1.39, 0.945), (1.30, 0.30, 0.02), PLA, bevel=0.005)          # parcel shelf
    box(p, (0, 1.545, 0.555), (1.40, 0.03, 0.83), PLA, bevel=0.01)          # hatch inner panel
    for s in (1, -1):
        box(p, (s * 0.71, 1.34, 0.545), (0.10, 0.38, 0.81), PLA, bevel=0.02)   # quarter trims
    return p


def build_body():
    # Only the exterior that can be seen from the cabin: front wings (through the side glass),
    # the scuttle and the A-pillar outer edges. No roof skin, rear body, wheels or lights.
    p = Part("BodyShell")
    for s in (1, -1):
        box(p, (s * 0.81, -1.83, 0.75), (0.06, 1.45, 0.36), PNT, bevel=0.02)      # front wing (upper)
        beam(p, (s * 0.775, -1.55, 0.93), (s * 0.68, -0.87, 1.30), 0.05, 0.03, PNT, up=(s, 0, 0), bevel=0.01)  # A-pillar skin
    box(p, (0, -1.59, 0.91), (1.50, 0.07, 0.04), PLA, bevel=0.01)                # scuttle / cowl
    for k in range(-1, 2, 2):                                                    # wiper arms at rest
        beam(p, (k * 0.25 - 0.05, -1.60, 0.935), (k * 0.25 + 0.30, -1.56, 0.95), 0.015, 0.01, PLA)
    return p


def build_bonnet():
    p = Part("Bonnet", origin=(0, -2.0, 0.85))
    plate(p, lambda u, v: (-0.78 + 1.56 * u, -1.62 - 0.93 * v, 0.905 - 0.13 * v * v - 0.04 * ((2 * u - 1) ** 2)), 8, 8, 0.02, PNT)
    return p


def build_glass():
    p = Part("Glass")
    t = 0.004
    slab(p, [(-0.70, -1.52, 0.945), (0.70, -1.52, 0.945), (0.62, -0.88, 1.272), (-0.62, -0.88, 1.272)], t, GLA)  # windscreen
    for s in (1, -1):
        slab(p, [(s * 0.775, -1.45, 0.96), (s * 0.775, 0.21, 0.96), (s * 0.665, 0.21, 1.255), (s * 0.665, -0.88, 1.255)], t, GLA)
        slab(p, [(s * 0.775, 0.29, 0.96), (s * 0.775, 1.12, 0.96), (s * 0.665, 1.08, 1.25), (s * 0.665, 0.29, 1.255)], t, GLA)
    slab(p, [(-0.66, 1.56, 0.97), (0.66, 1.56, 0.97), (0.60, 1.37, 1.27), (-0.60, 1.37, 1.27)], t, GLA)          # rear window
    return p


STEPS = [
    build_floor, build_dashboard, build_cluster, build_column, build_steering_wheel, build_pedals,
    build_console, build_gear_lever, build_handbrake,
    lambda: build_front_seat("Seat_Driver", DX, DRIVER_SEAT_Y), lambda: build_front_seat("Seat_Passenger", PX), build_rear_seat,
    lambda: build_door("Door_FrontLeft_Driver", 1, True), lambda: build_door("Door_FrontRight", -1, True),
    lambda: build_door("Door_RearLeft", 1, False), lambda: build_door("Door_RearRight", -1, False),
    build_pillars, build_headliner, build_sun_visors, build_mirror, build_seatbelts, build_rear_trim,
    build_body, build_bonnet, build_glass,
]


# --------------------------------------------------------------------------- scene plumbing
STATE = {"root": None, "col": None, "i": 0}


def reset_scene():
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.cameras, bpy.data.lights):
        for d in list(coll):
            coll.remove(d)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0
    make_materials()
    col = bpy.data.collections.new("CarInterior")
    sc.collection.children.link(col)
    root = bpy.data.objects.new("CarInterior", None)
    root.empty_display_type = 'ARROWS'
    root.empty_display_size = 0.3
    col.objects.link(root)
    STATE.update(root=root, col=col, i=0)


def finalize(p):
    bm = p.bm
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bmesh.ops.translate(bm, vec=-p.origin, verts=bm.verts[:])
    used = sorted({f.material_index for f in bm.faces})
    remap = {g: i for i, g in enumerate(used)}
    for f in bm.faces:
        f.material_index = remap[f.material_index]
    me = bpy.data.meshes.new(p.name)
    bm.to_mesh(me)
    bm.free()
    for g in used:
        me.materials.append(MATS[g])
    try:
        me.shade_smooth()
        me.set_sharp_from_angle(angle=math.radians(40))
    except Exception:
        for poly in me.polygons:
            poly.use_smooth = True
    ob = bpy.data.objects.new(p.name, me)
    STATE["col"].objects.link(ob)
    ob.location = p.origin
    ob.parent = STATE["root"]
    unwrap(ob)
    return ob


def unwrap(ob):
    """Smart-project UVs, then rescale so one UV unit = car_textures.TILE_METERS of surface."""
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        o.select_set(False)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.02)
    bpy.ops.object.mode_set(mode='OBJECT')
    ob.select_set(False)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    uv = bm.loops.layers.uv.active
    a3 = sum(f.calc_area() for f in bm.faces)
    auv = 0.0
    for f in bm.faces:
        pts = [l[uv].uv for l in f.loops]
        n = len(pts)
        auv += abs(sum(pts[i].x * pts[(i + 1) % n].y - pts[(i + 1) % n].x * pts[i].y for i in range(n))) * 0.5
    if auv > 1e-9:
        k = math.sqrt(a3 / auv) / car_textures.TILE_METERS
        for f in bm.faces:
            for l in f.loops:
                l[uv].uv = l[uv].uv * k
    bm.to_mesh(ob.data)
    bm.free()


def texture_step(i):
    m = MATS[i]
    paths = car_textures.build_texture_set(m, TEX_DIR)
    print(f"[CarInterior] textures {m.name}: {len(paths)} maps")
    return paths


def tri_count():
    total, per = 0, {}
    for ob in STATE["col"].objects:
        if ob.type == 'MESH':
            n = sum(len(pg.vertices) - 2 for pg in ob.data.polygons)
            per[ob.name] = n
            total += n
    return total, per


def add_camera(name, loc, target, lens):
    cam = bpy.data.cameras.new(name)
    cam.lens = lens
    cam.clip_start = 0.01
    ob = bpy.data.objects.new(name, cam)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = loc
    ob.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    return ob


def render_previews():
    os.makedirs(PREVIEW_DIR, exist_ok=True)
    for f in os.listdir(PREVIEW_DIR):
        if f.startswith("preview_outside"):
            os.remove(os.path.join(PREVIEW_DIR, f))
    sc = bpy.context.scene
    old_engine = sc.render.engine
    for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    try:
        sc.eevee.taa_render_samples = 32
    except Exception:
        pass
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    w = sc.world
    if w.node_tree is None:
        try:
            w.use_nodes = True
        except Exception:
            pass
    bg = next((n for n in w.node_tree.nodes if n.type == 'BACKGROUND'), None) if w.node_tree else None
    if bg:
        bg.inputs["Color"].default_value = (0.62, 0.68, 0.76, 1)
        bg.inputs["Strength"].default_value = 1.2
    sun_data = bpy.data.lights.new("PreviewSun", 'SUN')
    sun_data.energy = 3.0
    sun_data.angle = math.radians(8)
    sun = bpy.data.objects.new("PreviewSun", sun_data)
    sc.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(200))
    shots = [
        ("preview_driver_view", (DX, 0.05, 1.12), (0.30, -1.4, 0.80), 18, {}),
        ("preview_passenger_view", (PX, 0.05, 1.12), (0.05, -1.4, 0.82), 18, {}),
        ("preview_rear_seat_view", (-0.35, 0.85, 1.05), (0.1, -1.0, 0.75), 18, {}),
        ("preview_cutaway_top", (1.7, 2.1, 3.3), (0.0, -0.35, 0.40), 24, {"RoofLining": True, "SunVisors": True}),
    ]
    written = []
    for name, loc, tgt, lens, extra in shots:
        h = dict({"Glass": True}, **extra)
        for ob in STATE["col"].objects:
            ob.hide_render = h.get(ob.name, False)
        cam = add_camera("Cam_" + name, loc, tgt, lens)
        sc.camera = cam
        sc.render.filepath = os.path.join(PREVIEW_DIR, name + ".png")
        bpy.ops.render.render(write_still=True)
        written.append(sc.render.filepath)
    for ob in STATE["col"].objects:
        ob.hide_render = False
    bpy.data.objects.remove(sun, do_unlink=True)
    sc.render.engine = old_engine
    return written


def export_all():
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, check_existing=False)
    for o in bpy.context.scene.objects:
        o.select_set(False)
    kw = dict(filepath=FBX_PATH, use_selection=False, object_types={'EMPTY', 'MESH'},
              axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
              bake_space_transform=True, mesh_smooth_type='FACE', use_mesh_modifiers=True,
              add_leaf_bones=False, bake_anim=False, path_mode='RELATIVE', embed_textures=False)  # Unity finds them in ./Textures
    try:
        bpy.ops.export_scene.fbx(use_triangles=True, **kw)
    except TypeError:
        bpy.ops.export_scene.fbx(**kw)


def finish():
    total, per = tri_count()
    previews = render_previews()
    export_all()
    lines = [f"TRIS_TOTAL {total}"] + [f"  {k}: {v}" for k, v in sorted(per.items())]
    lines += ["FBX " + FBX_PATH, "BLEND " + BLEND_PATH] + ["PNG " + x for x in previews]
    report = "\n".join(lines)
    with open(os.path.join(SRC_DIR, "build_report.txt"), "w") as fh:
        fh.write(report + "\n")
    print(report)
    return total


# --------------------------------------------------------------------------- GUI (live build)
def view3d_areas():
    for win in bpy.context.window_manager.windows:
        for area in win.screen.areas:
            if area.type == 'VIEW_3D':
                region = next((r for r in area.regions if r.type == 'WINDOW'), None)
                yield win, area, region


def setup_view():
    for win, area, region in view3d_areas():
        sp = area.spaces.active
        sp.shading.type = 'MATERIAL'
        sp.overlay.show_floor = True
        sp.clip_start = 0.01


def frame(ob):
    for o in bpy.context.scene.objects:
        o.select_set(False)
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    for win, area, region in view3d_areas():
        with bpy.context.temp_override(window=win, area=area, region=region):
            bpy.ops.view3d.view_selected(use_all_regions=False)
        break


def frame_all():
    for win, area, region in view3d_areas():
        with bpy.context.temp_override(window=win, area=area, region=region):
            bpy.ops.view3d.view_all(center=False)
        break


def live_step():
    i = STATE["i"]
    if i < len(STEPS):
        ob = finalize(STEPS[i]())
        print(f"[CarInterior] {i + 1}/{len(STEPS)} {ob.name}")
        frame(ob)
        STATE["i"] = i + 1
        return STEP_SECONDS
    t = i - len(STEPS)
    if t < len(MATS):
        texture_step(t)
        STATE["i"] = i + 1
        if t == 0:
            frame_all()
        return 0.5
    try:
        finish()
        bpy.context.view_layer.update()
        for o in bpy.context.scene.objects:
            o.select_set(False)
        frame_all()
        print("[CarInterior] done - Blender stays open.")
    except Exception as e:
        import traceback
        traceback.print_exc()
    return None


def main():
    reset_scene()
    if bpy.app.background:
        for step in STEPS:
            finalize(step())
        for i in range(len(MATS)):
            texture_step(i)
        finish()
    else:
        setup_view()
        bpy.app.timers.register(live_step, first_interval=2.0)


main()
