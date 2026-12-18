"""
Renders the old photo on the dresser in 07_JackWakes: an older couple standing on the porch of the house Jack is held
in, as it was years ago. Built from the project's own CC0 MPFB characters (DetectiveHale, DetectiveMoreno), re-dressed,
greyed and posed, in front of a simple timber porch textured with Poly Haven CC0 surfaces. The render is aged into a
faded print afterwards (see age_print in this file).

Needs only the `bpy` pip package (or Blender):
  python render_porch_photo.py -- <out.png> [samples] [width] [height]
"""
import bpy, sys, os, math
import numpy as np
from mathutils import Vector, Matrix

REPO = os.environ.get("REPO", "/home/user/the-way-back")
CHAR = REPO + "/Assets/_Project/Art/Models/Characters/"
SURF = REPO + "/Assets/Game/Shared/Art/ThirdParty/PolyHaven/Surfaces/"
HDRI = os.environ.get("HDRI", "/tmp/dl/photo/veranda.jpg")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "/tmp/photo/porch.png"
SAMPLES = int(argv[1]) if len(argv) > 1 else 64
W = int(argv[2]) if len(argv) > 2 else 688
H = int(argv[3]) if len(argv) > 3 else 1024

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


# ----------------------------------------------------------------------------- people
def tex_pixels(img):
    a = np.empty(len(img.pixels), np.float32); img.pixels.foreach_get(a); return a.reshape(-1, 4)


def recolour(img, fn):
    px = fn(tex_pixels(img).copy())
    out = bpy.data.images.new(img.name + "_photo", img.size[0], img.size[1], alpha=True)
    out.pixels.foreach_set(px.reshape(-1))
    return out


def grey_hair(amount):
    def fn(px):
        lum = (px[:, 0] * 0.3 + px[:, 1] * 0.59 + px[:, 2] * 0.11)[:, None]
        grey = np.clip(0.35 + lum * 1.4, 0, 1) * np.array([0.93, 0.92, 0.9], np.float32)
        px[:, :3] = px[:, :3] * (1 - amount) + grey * amount
        return px
    return fn


def knit(colour, seed):
    def fn(px):
        rng = np.random.default_rng(seed)
        grain = 0.9 + 0.2 * rng.random(px.shape[0], dtype=np.float32)[:, None]
        px[:, :3] = np.array(colour, np.float32) * grain
        return px
    return fn


def person(name, hair_amount, cloth_colour, x, y, yaw):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=f"{CHAR}{name}/{name}.fbx")
    objs = [o for o in bpy.data.objects if o not in before]
    rig = next(o for o in objs if o.type == 'ARMATURE')
    for o in list(objs):
        if o.type == 'MESH' and "_Acc_" in o.name:
            bpy.data.objects.remove(o, do_unlink=True); objs.remove(o)
    for o in objs:
        if o.type != 'MESH':
            continue
        for m in o.data.materials:
            if not m or not m.use_nodes:
                continue
            bsdf = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            keep_alpha = any(k in o.name for k in ("eyebrow", "eyelash", "short01", "bob01"))
            if bsdf is not None and not keep_alpha:
                for l in list(bsdf.inputs["Alpha"].links):
                    m.node_tree.links.remove(l)
                bsdf.inputs["Alpha"].default_value = 1.0
            if bsdf is not None and "low-poly" in o.name:          # eyes: tone the sclera down, it glows in a print
                for l in list(bsdf.inputs["Base Color"].links):
                    mul = m.node_tree.nodes.new("ShaderNodeMix"); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'
                    mul.inputs[0].default_value = 1.0; mul.inputs[7].default_value = (0.5, 0.48, 0.46, 1)
                    m.node_tree.links.new(l.from_socket, mul.inputs[6]); m.node_tree.links.new(mul.outputs[2], bsdf.inputs["Base Color"])
                bsdf.inputs["Roughness"].default_value = 0.6
            for n in m.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image:
                    nm = n.image.name
                    if any(k in nm for k in ("short01", "bob01")):
                        n.image = recolour(n.image, grey_hair(hair_amount))
                    elif cloth_colour and "elegantsuit" in nm:
                        n.image = recolour(n.image, knit(cloth_colour, 3))

    def rot(bone, axis, deg):
        pb = rig.pose.bones[bone]
        m = pb.matrix.copy(); head = m.translation.copy()
        pb.matrix = Matrix.Translation(head) @ Matrix.Rotation(math.radians(deg), 4, Vector(axis)) @ Matrix.Translation(-head) @ m
        bpy.context.view_layer.update()

    # From the A pose to arms hanging by the sides, a slight bend at the elbows, weight on one leg.
    ARM = float(os.environ.get("ARM", "30"))
    rot("upperarm_l", (0, 1, 0), ARM); rot("upperarm_r", (0, 1, 0), -ARM)
    rot("lowerarm_l", (1, 0, 0), -12); rot("lowerarm_r", (1, 0, 0), -12)
    rot("thigh_r", (0, 1, 0), -3); rot("thigh_l", (0, 1, 0), 2)
    rot("neck_01", (1, 0, 0), 3)
    rig.location = (x, y, 0)
    rig.rotation_euler = (0, 0, math.radians(yaw))
    bpy.context.view_layer.update()
    return rig


person("DetectiveHale", 0.75, None, 0.28, 0.0, -8)
person("DetectiveMoreno", 0.8, None, -0.3, -0.12, 10)


# ----------------------------------------------------------------------------- porch
def surface(name, set_name, tint=(1, 1, 1), scale=1.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; bsdf = nt.nodes["Principled BSDF"]
    coord = nt.nodes.new("ShaderNodeTexCoord"); mapn = nt.nodes.new("ShaderNodeMapping")
    mapn.inputs["Scale"].default_value = (scale, scale, scale)
    nt.links.new(coord.outputs["UV"], mapn.inputs["Vector"])
    col = nt.nodes.new("ShaderNodeTexImage")
    col.image = bpy.data.images.load(f"{SURF}{set_name}/{set_name}_BaseColor.jpg")
    nt.links.new(mapn.outputs["Vector"], col.inputs["Vector"])
    mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
    mix.inputs[0].default_value = 1.0; mix.inputs[7].default_value = (*tint, 1)
    nt.links.new(col.outputs["Color"], mix.inputs[6]); nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
    nor = nt.nodes.new("ShaderNodeTexImage")
    nor.image = bpy.data.images.load(f"{SURF}{set_name}/{set_name}_Normal.jpg"); nor.image.colorspace_settings.name = 'Non-Color'
    nt.links.new(mapn.outputs["Vector"], nor.inputs["Vector"])
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(nor.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.75
    return m


def box(name, loc, size, mat, rot=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(location=loc, rotation=rot)
    o = bpy.context.active_object; o.name = name
    o.scale = (size[0] / 2, size[1] / 2, size[2] / 2)
    bpy.ops.object.transform_apply(scale=True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.cube_project(cube_size=1.0); bpy.ops.object.mode_set(mode='OBJECT')
    o.data.materials.append(mat)
    return o


paint = surface("WhitePaintedBoards", "brown_planks_04", (2.3, 2.25, 2.1), 0.8)       # old white-painted siding
deck = surface("Deck", "dark_wooden_planks", (1.1, 1.0, 0.95), 0.7)
trim = surface("Trim", "brown_planks_04", (0.9, 0.85, 0.8), 2.0)
door_m = surface("Door", "dark_wooden_planks", (0.8, 0.75, 0.7), 1.5)
glass = bpy.data.materials.new("Glass"); glass.use_nodes = True
g = glass.node_tree.nodes["Principled BSDF"]; g.inputs["Base Color"].default_value = (0.8, 0.85, 0.9, 1); g.inputs["Roughness"].default_value = 0.05; g.inputs["Transmission Weight"].default_value = 0.9

# House wall 1.1 m behind the couple, horizontal clapboards (each tilted a little so they cast lines of shadow).
WALL_Y = 1.1
for i in range(32):
    z = i * 0.12
    box(f"Board{i}", (0, WALL_Y + 0.01 * (i % 2), z + 0.06), (6.0, 0.03, 0.13), paint, rot=(math.radians(-4), 0, 0))
box("Deck", (0, 0, -0.03), (6.0, 3.6, 0.06), deck)
box("Step", (0, -1.95, -0.2), (2.2, 0.4, 0.2), deck)
# Door behind and to the left of the couple, a window to the right.
box("DoorFrame", (-1.25, WALL_Y - 0.04, 1.05), (1.05, 0.06, 2.15), trim)
box("Door", (-1.25, WALL_Y - 0.06, 1.0), (0.88, 0.05, 2.0), door_m)
box("Knob", (-0.9, WALL_Y - 0.1, 1.0), (0.05, 0.05, 0.05), trim)
box("WindowFrame", (1.45, WALL_Y - 0.04, 1.45), (1.1, 0.06, 1.2), trim)
box("WindowGlass", (1.45, WALL_Y - 0.05, 1.45), (0.94, 0.01, 1.04), glass)
curtain = bpy.data.materials.new("Curtain"); curtain.use_nodes = True
curtain.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.75, 0.7, 0.6, 1)
box("Curtain", (1.3, WALL_Y + 0.05, 1.45), (0.6, 0.02, 1.0), curtain)
box("WindowBar", (1.45, WALL_Y - 0.08, 1.45), (0.04, 0.03, 1.04), trim)
box("WindowSill", (1.45, WALL_Y - 0.1, 0.84), (1.2, 0.12, 0.05), trim)
# Porch post and roof edge at the left of the frame.
box("Post", (-2.0, -1.4, 1.25), (0.12, 0.12, 2.5), trim)
box("Rail", (-2.6, -1.4, 0.9), (1.2, 0.06, 0.08), trim)
box("RoofEdge", (0, -1.5, 3.2), (6.0, 0.2, 0.15), trim)

# ----------------------------------------------------------------------------- light, camera, render
world = bpy.data.worlds.new("World"); scene.world = world; world.use_nodes = True
env = world.node_tree.nodes.new("ShaderNodeTexEnvironment"); env.image = bpy.data.images.load(HDRI)
bg = world.node_tree.nodes["Background"]; bg.inputs["Strength"].default_value = 0.9
world.node_tree.links.new(env.outputs["Color"], bg.inputs["Color"])
sun = bpy.data.lights.new("Sun", 'SUN'); sun.energy = 3.2; sun.color = (1.0, 0.92, 0.8); sun.angle = math.radians(4)
so = bpy.data.objects.new("Sun", sun); scene.collection.objects.link(so)
so.rotation_euler = (math.radians(55), math.radians(0), math.radians(-30))

fill = bpy.data.lights.new("Fill", 'AREA'); fill.energy = 220; fill.size = 3.0; fill.color = (1.0, 0.95, 0.9)
fo = bpy.data.objects.new("Fill", fill); scene.collection.objects.link(fo)
fo.location = (-1.2, -3.5, 2.2); fo.rotation_euler = (math.radians(65), 0, math.radians(-20))
cam = bpy.data.cameras.new("Cam"); cam.lens = 44
co = bpy.data.objects.new("Cam", cam); scene.collection.objects.link(co); scene.camera = co
co.location = (0.15, -4.3, 1.45)
co.rotation_euler = (math.radians(88), 0, math.radians(1.5))

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = SAMPLES
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = W, H
scene.render.film_transparent = False
scene.view_settings.view_transform = 'AgX'
scene.render.image_settings.file_format = 'PNG'
scene.render.filepath = OUT
bpy.ops.render.render(write_still=True)
print("rendered", OUT)
