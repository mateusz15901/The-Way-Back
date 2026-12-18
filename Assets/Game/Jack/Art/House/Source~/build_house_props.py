"""
Builds the hand-made models for Jack's basement and the house in 07_JackWakes (no free CC0 model fitted these).
Run:  python build_house_props.py -- <output folder>        (needs only the `bpy` pip package, or Blender)

Blender is Z up with the front at -Y; export is Y up, 1 unit = 1 m. Material SLOT NAMES matter: the Unity builder
(JackHouseMaterials) maps them to URP materials, and treats "bulb*" slots as emissive light sources.
Nodes (mesh objects) are named so the builder can find them: "Bulb", "Drawer", "Pin_Top", "Pin_Bottom", ...

  OldKey            - a brass door key with a ring bow, origin at its centre, lying along X
  PendantBulb       - bare bulb on a braided cord and brass holder, origin at the ceiling, hangs 0.55 m
  CeilingLight      - ceiling rose with a frosted glass bowl and bulb inside, origin at the ceiling
  TableLamp         - ceramic base, cloth shade, bulb, origin on the table top
  FloorLamp         - standard lamp, origin on the floor
  PanelDoor         - four-panel door leaf, origin at the bottom of the hinge edge, leaf along +X; hinges + pins as nodes
  ChestOfDrawers    - three-drawer chest; nodes "Drawer_Top", "Drawer_Mid", "Drawer_Bottom" (+ "_Handle" each)
  Notebook          - an exercise book
  Workbench         - basement workbench with a real sliding drawer ("Drawer" node)
  WallHook          - an iron hook on a backplate
  Window            - sash window in a frame, origin bottom centre of the opening
  KitchenUnit       - 1.8 m run of base cabinets with worktop and handles
  SinkUnit          - 1.2 m base unit with a steel sink, mixer tap and drainer
  Fridge            - old two-door fridge freezer
  Radiator          - pressed-steel panel radiator
"""
import bpy, bmesh, sys, os, math
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/houseprops"
os.makedirs(OUT, exist_ok=True)


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mat(name):
    return bpy.data.materials.get(name) or bpy.data.materials.new(name)


class Part:
    """One mesh object made from boxes, cylinders and spheres, with one material slot."""
    def __init__(self, name, slot):
        self.name, self.slot, self.bm = name, slot, bmesh.new()

    def box(self, size, loc, rz=0.0):
        r = bmesh.ops.create_cube(self.bm, size=1.0)
        bmesh.ops.scale(self.bm, vec=Vector(size), verts=r["verts"])
        bmesh.ops.rotate(self.bm, cent=(0, 0, 0), matrix=Matrix.Rotation(rz, 3, 'Z'), verts=r["verts"])
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=r["verts"])
        return self

    def cyl(self, r1, r2, h, loc, axis='Z', segs=20, cap=True):
        r = bmesh.ops.create_cone(self.bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=h)
        m = {'Z': Matrix.Identity(3), 'X': Matrix.Rotation(math.pi / 2, 3, 'Y'), 'Y': Matrix.Rotation(math.pi / 2, 3, 'X')}[axis]
        bmesh.ops.rotate(self.bm, cent=(0, 0, 0), matrix=m, verts=r["verts"])
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=r["verts"])
        return self

    def sphere(self, radius, loc, scale=(1, 1, 1), segs=20, rings=12):
        r = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=rings, radius=radius)
        bmesh.ops.scale(self.bm, vec=Vector(scale), verts=r["verts"])
        bmesh.ops.translate(self.bm, vec=Vector(loc), verts=r["verts"])
        return self

    def lathe(self, profile, loc, segs=24):
        """profile: [(radius, z), ...] bottom to top, spun round Z."""
        rings = []
        for rad, z in profile:
            rings.append([self.bm.verts.new((loc[0] + rad * math.cos(2 * math.pi * i / segs),
                                              loc[1] + rad * math.sin(2 * math.pi * i / segs), loc[2] + z)) for i in range(segs)])
        for a, b in zip(rings, rings[1:]):
            for i in range(segs):
                self.bm.faces.new((a[i], a[(i + 1) % segs], b[(i + 1) % segs], b[i]))
        return self

    def torus(self, major, minor, loc, axis='Y', segs=24, tube=10):
        rings = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            c = Vector((major * math.cos(a), 0, major * math.sin(a)))
            ring = []
            for j in range(tube):
                b = 2 * math.pi * j / tube
                n = Vector((math.cos(a), 0, math.sin(a)))
                p = c + n * minor * math.cos(b) + Vector((0, 1, 0)) * minor * math.sin(b)
                ring.append(self.bm.verts.new(p + Vector(loc)))
            rings.append(ring)
        for i in range(segs):
            a, b = rings[i], rings[(i + 1) % segs]
            for j in range(tube):
                self.bm.faces.new((a[j], b[j], b[(j + 1) % tube], a[(j + 1) % tube]))
        return self

    def build(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        uv = self.bm.loops.layers.uv.verify()
        for f in self.bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for l in f.loops:
                p = l.vert.co
                l[uv].uv = (p.y, p.z) if ax == 0 else ((p.x, p.z) if ax == 1 else (p.x, p.y))
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me); self.bm.free()
        for f in me.polygons: f.use_smooth = False
        o = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(o)
        me.materials.append(mat(self.slot))
        return o


def export(name, parts):
    objs = [p.build() for p in parts]
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        object_types={'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False)
    print("exported", name, flush=True)


# ============================================================================= small things
def old_key():
    reset()
    bow = Part("Bow", "key_brass").torus(0.011, 0.0035, (-0.034, 0, 0), segs=20, tube=8)
    # torus is built in the XZ plane around Y: rotate so it lies flat (ring faces up/down is fine for a key on a hook)
    shaft = Part("Shaft", "key_brass").cyl(0.0035, 0.0035, 0.06, (0.002, 0, 0), axis='X', segs=10)
    collar = Part("Collar", "key_brass").cyl(0.0055, 0.0055, 0.004, (-0.022, 0, 0), axis='X', segs=12)
    bit = Part("Bit", "key_brass").box((0.014, 0.003, 0.016), (0.0285, 0, -0.007)).box((0.006, 0.003, 0.007), (0.036, 0, -0.0035))
    export("OldKey", [bow, shaft, collar, bit])


def wall_hook():
    reset()
    plate = Part("Plate", "iron").box((0.04, 0.008, 0.07), (0, 0, 0))
    arm = Part("Hook", "iron").cyl(0.004, 0.004, 0.05, (0, -0.029, -0.01), axis='Y', segs=8)
    lip = Part("HookTip", "iron").cyl(0.004, 0.002, 0.03, (0, -0.052, 0.005), axis='Z', segs=8)
    export("WallHook", [plate, arm, lip])


# ============================================================================= lights
def pendant_bulb():
    reset()
    cord = Part("Cord", "cord_black").cyl(0.004, 0.004, 0.36, (0, 0, -0.18), segs=8)
    cap = Part("Ceiling Cap", "plastic_white").cyl(0.04, 0.04, 0.018, (0, 0, -0.009), segs=18)
    socket = Part("Socket", "brass").cyl(0.017, 0.017, 0.05, (0, 0, -0.385), segs=16).cyl(0.021, 0.021, 0.012, (0, 0, -0.41), segs=16)
    bulb = Part("Bulb", "bulb").lathe([(0.011, -0.41), (0.024, -0.43), (0.034, -0.465), (0.037, -0.50), (0.030, -0.535), (0.015, -0.55), (0.0, -0.555)], (0, 0, 0), segs=18)
    fil = Part("Filament", "bulb_filament").cyl(0.0015, 0.0015, 0.035, (0, 0, -0.48), segs=6)
    export("PendantBulb", [cord, cap, socket, bulb, fil])


def ceiling_light():
    reset()
    rose = Part("Rose", "plastic_white").cyl(0.1, 0.1, 0.025, (0, 0, -0.0125), segs=28)
    arm = Part("Arm", "brass").cyl(0.008, 0.008, 0.08, (0, 0, -0.065), segs=10)
    bowl = Part("Shade", "shade_glass").lathe([(0.07, -0.10), (0.12, -0.14), (0.17, -0.19), (0.18, -0.25), (0.165, -0.30),
                                               (0.12, -0.335), (0.05, -0.345), (0.04, -0.34), (0.11, -0.325), (0.155, -0.295),
                                               (0.168, -0.25), (0.158, -0.195), (0.11, -0.15), (0.05, -0.115)], (0, 0, 0), segs=28)
    bulb = Part("Bulb", "bulb").sphere(0.045, (0, 0, -0.22), scale=(1, 1, 1.15), segs=16, rings=10)
    export("CeilingLight", [rose, arm, bowl, bulb])


def table_lamp():
    reset()
    base = Part("Base", "ceramic").lathe([(0.0, 0.0), (0.075, 0.0), (0.09, 0.03), (0.095, 0.09), (0.07, 0.17), (0.035, 0.22),
                                          (0.02, 0.26), (0.02, 0.30), (0.0, 0.30)], (0, 0, 0), segs=24)
    holder = Part("Holder", "brass").cyl(0.016, 0.016, 0.04, (0, 0, 0.32), segs=12)
    bulb = Part("Bulb", "bulb").sphere(0.032, (0, 0, 0.375), scale=(1, 1, 1.2), segs=14, rings=10)
    shade = Part("Shade", "lamp_shade").lathe([(0.115, 0.30), (0.12, 0.31), (0.19, 0.50), (0.185, 0.505), (0.112, 0.315)], (0, 0, 0), segs=28)
    cord = Part("Cord", "cord_black").cyl(0.003, 0.003, 0.14, (0.05, 0.0, 0.03), axis='X', segs=6)
    export("TableLamp", [base, holder, bulb, shade, cord])


def floor_lamp():
    reset()
    foot = Part("Foot", "brass").lathe([(0.0, 0.0), (0.16, 0.0), (0.17, 0.015), (0.06, 0.04), (0.015, 0.06), (0.0, 0.06)], (0, 0, 0), segs=24)
    pole = Part("Pole", "brass").cyl(0.012, 0.012, 1.25, (0, 0, 0.66), segs=10)
    holder = Part("Holder", "brass").cyl(0.018, 0.018, 0.05, (0, 0, 1.31), segs=12)
    bulb = Part("Bulb", "bulb").sphere(0.034, (0, 0, 1.37), scale=(1, 1, 1.2), segs=14, rings=10)
    shade = Part("Shade", "lamp_shade").lathe([(0.14, 1.28), (0.145, 1.29), (0.22, 1.56), (0.215, 1.565), (0.136, 1.295)], (0, 0, 0), segs=28)
    export("FloorLamp", [foot, pole, holder, bulb, shade])


# ============================================================================= door
def panel_door():
    reset()
    w, h, t = 0.86, 2.02, 0.042
    leaf = Part("Leaf", "door_paint")
    leaf.box((w, t, h), (w / 2, 0, h / 2))
    # four raised panels on each face
    for side in (-1, 1):
        for (cx, cz, pw, ph) in [(w * 0.5, 1.5, 0.52, 0.52), (w * 0.5, 1.0, 0.52, 0.30), (w * 0.5, 0.55, 0.52, 0.52), (w * 0.5, 0.2, 0.52, 0.1)]:
            leaf.box((pw, 0.008, ph), (cx, side * (t / 2 + 0.003), cz + 0.15 if cz == 0.2 else cz))
    knobs = Part("Knob", "brass")
    for side in (-1, 1):
        knobs.cyl(0.011, 0.011, 0.045, (w - 0.06, side * 0.045, 1.0), axis='Y', segs=10)
        knobs.sphere(0.024, (w - 0.06, side * 0.07, 1.0), segs=14, rings=8)
        knobs.box((0.04, 0.006, 0.16), (w - 0.06, side * (t / 2 + 0.003), 1.0))
    hinges = Part("Hinges", "iron")
    pins = []
    for name, z in (("Pin_Top", 1.72), ("Pin_Bottom", 0.28)):
        hinges.box((0.07, 0.006, 0.1), (0.04, t / 2 + 0.003, z))
        hinges.cyl(0.0085, 0.0085, 0.11, (0.0, t / 2 + 0.012, z), segs=12)
        pins.append(Part(name, "iron_pin").cyl(0.0055, 0.0055, 0.075, (0.0, t / 2 + 0.012, z + 0.085), segs=10)
                    .cyl(0.0095, 0.0095, 0.012, (0.0, t / 2 + 0.012, z + 0.127), segs=10))
    export("PanelDoor", [leaf, knobs, hinges] + pins)


# ============================================================================= furniture and fittings
def workbench():
    reset()
    wood = Part("Bench", "bench_wood")
    wood.box((1.6, 0.7, 0.05), (0, 0, 0.865))
    for x in (-0.74, 0.74):
        for y in (-0.31, 0.31):
            wood.box((0.07, 0.07, 0.84), (x, y, 0.42))
    wood.box((1.5, 0.05, 0.14), (0, 0.31, 0.73))                              # back apron
    wood.box((0.05, 0.6, 0.14), (-0.74, 0, 0.73)).box((0.05, 0.6, 0.14), (0.74, 0, 0.73))
    wood.box((0.34, 0.05, 0.14), (-0.575, -0.31, 0.73)).box((0.34, 0.05, 0.14), (0.575, -0.31, 0.73))   # front apron either side of drawer
    wood.box((0.82, 0.05, 0.02), (0, -0.31, 0.665))                           # sill under the drawer
    wood.box((1.5, 0.55, 0.03), (0, 0, 0.2))
    # Drawer: origin at its front face centre, closed position; it slides towards -Y (front).
    dz = 0.76
    dr = Part("Drawer", "bench_wood_dark")
    dr.box((0.78, 0.02, 0.12), (0, -0.31 - 0.0, dz))                          # front
    dr.box((0.70, 0.5, 0.012), (0, -0.07, dz - 0.055))                          # bottom
    dr.box((0.012, 0.5, 0.1), (-0.345, -0.07, dz - 0.01)).box((0.012, 0.5, 0.1), (0.345, -0.07, dz - 0.01))
    dr.box((0.70, 0.012, 0.1), (0, 0.18, dz - 0.01))
    handle = Part("Drawer_Handle", "iron").cyl(0.006, 0.006, 0.12, (0, -0.335, dz), axis='X', segs=8) \
        .cyl(0.005, 0.005, 0.03, (-0.055, -0.322, dz), axis='Y', segs=8).cyl(0.005, 0.005, 0.03, (0.055, -0.322, dz), axis='Y', segs=8)
    vice_plate = Part("Vice Plate", "iron").box((0.14, 0.08, 0.012), (-0.62, 0.0, 0.896))
    export("Workbench", [wood, dr, handle, vice_plate])


def chest_of_drawers():
    reset()
    w, d, h = 0.95, 0.46, 0.98
    body = Part("Chest", "chest_wood")
    body.box((w, d, 0.08), (0, 0, 0.04))                                         # plinth
    body.box((0.04, d, h - 0.08), (-w / 2 + 0.02, 0, 0.08 + (h - 0.08) / 2)).box((0.04, d, h - 0.08), (w / 2 - 0.02, 0, 0.08 + (h - 0.08) / 2))
    body.box((w - 0.08, 0.02, h - 0.1), (0, d / 2 - 0.01, 0.08 + (h - 0.1) / 2))   # back
    body.box((w + 0.04, d + 0.03, 0.035), (0, -0.005, h + 0.0175))                 # top
    body.box((w - 0.08, d - 0.04, 0.02), (0, -0.01, 0.09))                          # inner floor
    parts = [body]
    for name, zc in (("Drawer_Top", 0.80), ("Drawer_Mid", 0.52), ("Drawer_Bottom", 0.24)):
        dr = Part(name, "chest_wood_dark")
        dr.box((w - 0.09, 0.02, 0.255), (0, -d / 2 + 0.01, zc))                    # front
        dr.box((w - 0.13, d - 0.08, 0.012), (0, -0.04, zc - 0.105))                 # tray bottom
        dr.box((0.012, d - 0.08, 0.17), (-(w - 0.13) / 2, -0.04, zc - 0.03)).box((0.012, d - 0.08, 0.17), ((w - 0.13) / 2, -0.04, zc - 0.03))
        dr.box((w - 0.13, 0.012, 0.17), (0, d / 2 - 0.05, zc - 0.03))
        hd = Part(name + "_Handle", "brass")
        hd.cyl(0.007, 0.007, 0.12, (0, -d / 2 - 0.02, zc), axis='X', segs=8)
        hd.cyl(0.005, 0.005, 0.03, (-0.05, -d / 2 - 0.005, zc), axis='Y', segs=8).cyl(0.005, 0.005, 0.03, (0.05, -d / 2 - 0.005, zc), axis='Y', segs=8)
        parts += [dr, hd]
    export("ChestOfDrawers", parts)


def window():
    reset()
    w, h, d = 1.0, 1.25, 0.12
    frame = Part("Frame", "window_paint")
    frame.box((0.07, d, h), (-w / 2 - 0.035, 0, h / 2)).box((0.07, d, h), (w / 2 + 0.035, 0, h / 2))
    frame.box((w + 0.14, d, 0.07), (0, 0, h + 0.035)).box((w + 0.14, d, 0.07), (0, 0, -0.035))
    frame.box((w + 0.22, 0.09, 0.04), (0, -0.075, -0.07))                    # sill sticking out to the room (front = -Y)
    for (zlo, zhi) in ((0.02, h / 2 - 0.01), (h / 2 + 0.01, h - 0.02)):       # two sashes, a meeting rail between
        frame.box((0.04, 0.045, zhi - zlo), (-w / 2 + 0.03, 0.0, (zlo + zhi) / 2)).box((0.04, 0.045, zhi - zlo), (w / 2 - 0.03, 0.0, (zlo + zhi) / 2))
        frame.box((w - 0.04, 0.045, 0.04), (0, 0, zlo + 0.02)).box((w - 0.04, 0.045, 0.04), (0, 0, zhi - 0.02))
    frame.box((0.03, 0.04, h - 0.04), (0, 0, h / 2))                           # glazing bar
    glass = Part("Glass", "glass").box((w - 0.08, 0.006, h - 0.1), (0, 0, h / 2))
    latch = Part("Latch", "brass").box((0.05, 0.03, 0.015), (0, -0.04, h / 2 - 0.0))
    export("Window", [frame, glass, latch])


def kitchen_unit():
    reset()
    body = Part("Carcass", "cabinet_paint")
    body.box((1.8, 0.58, 0.12), (0, 0, 0.06))                                  # plinth block
    body.box((1.76, 0.5, 0.02), (0, 0.02, 0.13))
    body.box((0.02, 0.56, 0.74), (-0.89, 0, 0.5)).box((0.02, 0.56, 0.74), (0.89, 0, 0.5)).box((0.02, 0.56, 0.74), (0, 0, 0.5))
    body.box((1.8, 0.02, 0.76), (0, 0.28, 0.5))
    doors = Part("Doors", "cabinet_door")
    for cx in (-0.445, 0.445):
        doors.box((0.86, 0.02, 0.68), (cx, -0.29, 0.5))
        doors.box((0.74, 0.008, 0.56), (cx, -0.304, 0.5))
    top = Part("Worktop", "worktop").box((1.84, 0.62, 0.04), (0, -0.01, 0.9))
    handles = Part("Handles", "iron")
    for cx in (-0.1, 0.1):
        handles.cyl(0.006, 0.006, 0.14, (cx, -0.325, 0.78), axis='Z', segs=8)
    export("KitchenUnit", [body, doors, top, handles])


def sink_unit():
    reset()
    body = Part("Carcass", "cabinet_paint")
    body.box((1.2, 0.58, 0.12), (0, 0, 0.06)).box((0.02, 0.56, 0.74), (-0.59, 0, 0.5)).box((0.02, 0.56, 0.74), (0.59, 0, 0.5))
    body.box((1.2, 0.02, 0.76), (0, 0.28, 0.5)).box((1.16, 0.5, 0.02), (0, 0.02, 0.13))
    doors = Part("Doors", "cabinet_door")
    for cx in (-0.3, 0.3):
        doors.box((0.58, 0.02, 0.68), (cx, -0.29, 0.5)).box((0.46, 0.008, 0.56), (cx, -0.304, 0.5))
    top = Part("Worktop", "worktop")
    top.box((1.24, 0.17, 0.04), (0, -0.225, 0.9)).box((1.24, 0.17, 0.04), (0, 0.225, 0.9))
    top.box((0.4, 0.62, 0.04), (-0.42, 0.0, 0.9))
    sink = Part("Sink", "steel")
    sink.box((0.5, 0.012, 0.18), (0.3, -0.19, 0.82)).box((0.5, 0.012, 0.18), (0.3, 0.19, 0.82))
    sink.box((0.012, 0.38, 0.18), (0.05, 0.0, 0.82)).box((0.012, 0.38, 0.18), (0.55, 0.0, 0.82)).box((0.5, 0.38, 0.012), (0.3, 0.0, 0.73))
    tap = Part("Tap", "chrome")
    tap.cyl(0.02, 0.02, 0.03, (0.0, 0.3, 0.935), segs=12).cyl(0.011, 0.011, 0.2, (0.0, 0.3, 1.03), segs=10)
    tap.cyl(0.009, 0.009, 0.18, (0.0, 0.21, 1.125), axis='Y', segs=8).cyl(0.007, 0.007, 0.03, (0.0, 0.12, 1.1), segs=8)
    handles = Part("Handles", "iron")
    for cx in (-0.1, 0.1): handles.cyl(0.006, 0.006, 0.14, (cx, -0.325, 0.78), axis='Z', segs=8)
    export("SinkUnit", [body, doors, top, sink, tap, handles])


def fridge():
    reset()
    body = Part("Body", "appliance_paint")
    body.box((0.62, 0.64, 1.72), (0, 0, 0.88))
    seam = Part("Seam", "iron").box((0.6, 0.004, 0.012), (0, -0.322, 1.18))
    handles = Part("Handles", "chrome")
    handles.box((0.02, 0.03, 0.4), (0.26, -0.34, 0.75)).box((0.02, 0.03, 0.22), (0.26, -0.34, 1.4))
    feet = Part("Feet", "iron")
    for x in (-0.27, 0.27):
        for y in (-0.27, 0.27): feet.cyl(0.02, 0.02, 0.03, (x, y, 0.015), segs=8)
    export("Fridge", [body, seam, handles, feet])


def radiator():
    reset()
    p = Part("Panel", "radiator_paint")
    for i in range(14):
        p.box((0.045, 0.06, 0.52), (-0.46 + i * 0.07, 0, 0.35))
    p.box((1.0, 0.025, 0.5), (0, 0.02, 0.35))
    p.box((1.0, 0.07, 0.03), (0, 0, 0.62))
    pipes = Part("Pipes", "iron").cyl(0.009, 0.009, 0.14, (0.5, 0.0, 0.1), segs=8).cyl(0.009, 0.009, 0.14, (0.5, 0.0, 0.04), segs=8)
    export("Radiator", [p, pipes])


def notebook():
    reset()
    cover = Part("Cover", "notebook_cover").box((0.155, 0.008, 0.215), (0, 0, 0.004)).box((0.012, 0.02, 0.215), (-0.0715, 0, 0.012))
    pages = Part("Pages", "paper").box((0.14, 0.014, 0.2), (0.004, 0, 0.011))
    export("Notebook", [cover, pages])


for fn in (chest_of_drawers, notebook, old_key, wall_hook, pendant_bulb, ceiling_light, table_lamp, floor_lamp, panel_door, workbench, window,
           kitchen_unit, sink_unit, fridge, radiator):
    fn()
