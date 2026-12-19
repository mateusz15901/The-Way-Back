"""
Builds the Chapter 1 cast with MPFB2 (MakeHuman for Blender, CC0 system assets) and exports each
character as its own rigged FBX for Unity.

  GUI (watch it build):  blender --python build_characters.py            (one character every few seconds)
  Headless:              blender --background --python build_characters.py [-- NAME ...]

Per character, in Assets/_Project/Art/Models/Characters/<Name>/ :
  <Name>.fbx               rig (MPFB "game_engine" skeleton, 'head' renamed to 'Head') + body proxy,
                           eyes, brows, lashes, hair and clothes, all skinned
  Textures/*.png           every texture the materials use (clothes recolours baked in)
  <Name>_preview.png       Eevee preview
Sources (this folder, ignored by Unity): this script, Characters.blend, build_report.txt

Blender faces -Y; exported with Forward -Z / Up Y / Apply Transform, so characters face +Z in Unity, Y up,
feet at the origin, 1 unit = 1 m.
"""
import bpy, os, sys, math, shutil, json
import numpy as np
import importlib
sys.dont_write_bytecode = True
if SRC_DIR_ := os.path.dirname(os.path.abspath(__file__)):
    sys.path.insert(0, SRC_DIR_)
import cast_details
importlib.reload(cast_details)
from mathutils import Vector

SRC_DIR = os.path.dirname(os.path.abspath(__file__))
OUT_ROOT = os.path.dirname(SRC_DIR)                    # .../Art/Models/Characters
BLEND_PATH = os.path.join(SRC_DIR, "Characters.blend")
STEP_SECONDS = 2.0
SPACING = 0.9                                          # metres between characters in the line-up

try:
    mpfb = __import__("bl_ext.blender_org.mpfb.services", fromlist=["HumanService"])
    HumanService = mpfb.HumanService
except ImportError:
    # MPFB is only needed to build characters from scratch. --reexport and --face-preview work on Characters.blend without it.
    HumanService = None


def race(c=0.0, a=0.0, s=0.0):
    t = c + a + s
    return {"caucasian": c / t, "african": a / t, "asian": s / t}


# gender 0 = female, 1 = male. age 0.5 = 25 years, 1.0 = 90 years (so ~0.53 = late 20s, ~0.65 = mid 40s).
# tint: None keeps the garment's own texture, else an RGB the garment texture is recoloured to.
CAST = [
    dict(name="Blake", gender=1.0, age=0.53, muscle=0.55, weight=0.48, height=0.56, race=race(0.9, 0.05, 0.05),
         skin="young_caucasian_male", hair="short02", brows="eyebrow001",
         clothes=[("male_casualsuit05", None), ("shoes02", None)]),
    dict(name="Jack", gender=1.0, age=0.57, muscle=0.5, weight=0.56, height=0.52, race=race(0.9, 0.05, 0.05),
         skin="young_caucasian_male2", hair="short04", brows="eyebrow003",
         clothes=[("male_casualsuit06", None), ("shoes06", None)]),
    dict(name="Nurse", gender=0.0, age=0.6, muscle=0.45, weight=0.55, height=0.45, race=race(0.1, 0.85, 0.05),
         skin="young_african_female", hair="long01", brows="eyebrow005", hair_tint=(0.10, 0.06, 0.035),
         clothes=[("female_casualsuit01", None), ("shoes05", None)], details="nurse"),
    dict(name="Paramedic", gender=1.0, age=0.6, muscle=0.62, weight=0.55, height=0.6, race=race(0.85, 0.1, 0.05),
         skin="middleage_caucasian_male", hair="short01", brows="eyebrow002",
         clothes=[("male_casualsuit01", (0.07, 0.20, 0.10)), ("shoes03", None)], details="paramedic"),
    dict(name="DetectiveHale", gender=1.0, age=0.7, muscle=0.5, weight=0.62, height=0.58, race=race(0.15, 0.8, 0.05),
         skin="middleage_african_male", hair="short01", brows="eyebrow006",
         clothes=[("male_elegantsuit01", (0.20, 0.18, 0.16)), ("shoes01", None)], details="detective_hale"),
    dict(name="DetectiveMoreno", gender=0.0, age=0.6, muscle=0.5, weight=0.5, height=0.5, race=race(0.85, 0.05, 0.1),
         skin="middleage_caucasian_female", hair="bob01", brows="eyebrow010",
         clothes=[("female_elegantsuit01", None), ("shoes04", None)], details="detective_moreno"),
    dict(name="PoliceOfficer", gender=1.0, age=0.55, muscle=0.68, weight=0.55, height=0.62, race=race(0.1, 0.05, 0.85),
         skin="young_asian_male", hair="short01", brows="eyebrow004",
         clothes=[("male_casualsuit01", (0.07, 0.09, 0.17)), ("shoes03", None)], details="police"),
    dict(name="Doctor", gender=1.0, age=0.68, muscle=0.5, weight=0.52, height=0.57, race=race(0.2, 0.75, 0.05),
         skin="middleage_african_male", hair="short04", brows="eyebrow001",
         clothes=[("male_casualsuit01", (0.20, 0.30, 0.42)), ("shoes02", None)], details="doctor"),
    dict(name="NewsAnchor", gender=1.0, age=0.64, muscle=0.5, weight=0.5, height=0.56, race=race(0.9, 0.05, 0.05),
         skin="middleage_caucasian_male", hair="short02", brows="eyebrow002",
         clothes=[("male_elegantsuit01", (0.07, 0.09, 0.20)), ("shoes04", None)]),
]

STATE = {"i": 0, "built": []}


# ----------------------------------------------------------------------------- building
def human_info_for(c):
    info = HumanService._create_default_human_info_dict()
    info["name"] = c["name"]
    info["phenotype"].update({k: c[k] for k in ("gender", "age", "muscle", "weight", "height")})
    info["phenotype"]["race"] = c["race"]
    info["phenotype"]["cupsize"] = 0.5
    info["phenotype"]["firmness"] = 0.5
    info["rig"] = "game_engine"
    female = c["gender"] < 0.5
    info["proxy"] = ("female_generic/female_generic.proxy" if female else "male_generic/male_generic.proxy")
    info["eyes"] = "low-poly/low-poly.mhclo"
    info["eyebrows"] = f'{c["brows"]}/{c["brows"]}.mhclo'
    info["eyelashes"] = "eyelashes01/eyelashes01.mhclo"
    info["hair"] = f'{c["hair"]}/{c["hair"]}.mhclo'
    info["clothes"] = [f"{n}/{n}.mhclo" for n, _ in c["clothes"]]
    info["skin_mhmat"] = f'{c["skin"]}/{c["skin"]}.mhmat'
    info["skin_material_type"] = "MAKESKIN"
    info["eyes_material_type"] = "MAKESKIN"
    info["clothes_material_type"] = "MAKESKIN"
    return info


def relatives(rig):
    return [o for o in bpy.data.objects if o.parent == rig]


def build_character(c, x):
    settings = HumanService.get_default_deserialization_settings()
    settings.update({"subdiv_levels": 0, "mask_helpers": True, "detailed_helpers": True,
                     "extra_vertex_groups": True, "load_clothes": True,
                     "override_rig": "PRESET", "override_skin_model": "PRESET"})
    basemesh = HumanService.deserialize_from_dict(human_info_for(c), settings)
    rig = basemesh.parent
    if rig is None or rig.type != 'ARMATURE':
        raise RuntimeError(f"{c['name']}: no rig was created")
    rig.name = c["name"]
    rig.data.name = c["name"] + "_Skeleton"
    if "head" in rig.data.bones:
        rig.data.bones["head"].name = "Head"          # renames the matching vertex groups too
    # with a proxy fitted, the full-resolution basemesh is not exported
    for o in relatives(rig):
        if o is basemesh:
            o.name = c["name"] + "_Basemesh"
        elif "proxy" in o.name.lower() or "generic" in o.name.lower():
            o.name = c["name"] + "_Body"
        else:
            o.name = c["name"] + "_" + o.name.split(".")[-1].replace(" ", "")
    basemesh.hide_render = True
    basemesh.hide_set(True)
    recolour(c, rig)
    if c.get("hair_tint"):
        for o in relatives(rig):
            if c["hair"] in o.name and o.type == 'MESH':
                for m in o.data.materials:
                    for node in (m.node_tree.nodes if m and m.node_tree else []):
                        if node.type == 'TEX_IMAGE' and node.image and node.image.colorspace_settings.name != 'Non-Color' \
                                and "normal" not in node.image.name.lower():
                            node.image = tinted_copy(node.image, c["hair_tint"], c["name"])
    rig.location.x = x
    bpy.context.view_layer.update()
    if c.get("details"):
        cast_details.DETAILS[c["details"]](rig, OUT_ROOT, c)
    return rig


def recolour(c, rig):
    tints = {n: t for n, t in c["clothes"] if t is not None}
    if not tints:
        return
    for o in relatives(rig):
        if o.type != 'MESH':
            continue
        keys = [o.name.lower()] + [m.name.lower() for m in o.data.materials if m]
        for m in o.data.materials:
            if m and m.node_tree:
                keys += [os.path.basename(nd.image.filepath).lower() for nd in m.node_tree.nodes
                         if nd.type == 'TEX_IMAGE' and nd.image]
        for n, tint in tints.items():
            if not any(n.lower() in k for k in keys):
                continue
            for m in o.data.materials:
                if not m or not m.node_tree:
                    continue
                for node in m.node_tree.nodes:
                    if node.type == 'TEX_IMAGE' and node.image and "normal" not in node.image.name.lower() \
                            and node.image.colorspace_settings.name != 'Non-Color':
                        node.image = tinted_copy(node.image, tint, c["name"])


def tinted_copy(img, tint, who):
    w, h = img.size
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    lum = px[..., :3] @ np.array([0.2126, 0.7152, 0.0722], np.float32)
    ref = max(float(np.percentile(lum[px[..., 3] > 0.5] if (px[..., 3] > 0.5).any() else lum, 60)), 1e-3)
    shade = np.clip(lum / ref, 0, 2.2)[..., None]
    out = px.copy()
    out[..., :3] = np.clip(np.array(tint, np.float32)[None, None, :] * shade, 0, 1)
    name = f"{who}_{os.path.splitext(img.name)[0]}_recolour"
    new = bpy.data.images.new(name, w, h, alpha=True)
    new.pixels.foreach_set(out.ravel())
    folder = os.path.join(OUT_ROOT, who, "Textures")
    os.makedirs(folder, exist_ok=True)
    new.filepath_raw = os.path.join(folder, name + ".png")
    new.file_format = 'PNG'
    new.save()
    return new


# ----------------------------------------------------------------------------- export
def export_meshes(rig):
    return [o for o in relatives(rig) if o.type == 'MESH' and not o.name.endswith("_Basemesh")]


def tri_count(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for o in objs:
        me = o.evaluated_get(dg).to_mesh()
        me.calc_loop_triangles()
        n += len(me.loop_triangles)
        o.evaluated_get(dg).to_mesh_clear()
    return n


def gather_textures(rig, folder):
    os.makedirs(folder, exist_ok=True)
    for o in export_meshes(rig):
        for m in o.data.materials:
            if not m or not m.node_tree:
                continue
            for node in m.node_tree.nodes:
                if node.type != 'TEX_IMAGE' or not node.image:
                    continue
                img = node.image
                src = bpy.path.abspath(img.filepath_raw or img.filepath)
                dst = os.path.join(folder, os.path.basename(src)) if src else None
                if src and os.path.isfile(src) and os.path.normcase(os.path.dirname(src)) != os.path.normcase(folder):
                    if not (os.path.isfile(dst) and os.path.getsize(dst) == os.path.getsize(src)):
                        shutil.copy2(src, dst)
                    # images can be shared between characters: give this character its own datablock
                    mine = bpy.data.images.load(dst, check_existing=True)
                    mine.colorspace_settings.name = img.colorspace_settings.name
                    node.image = mine


def select_only(objs):
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]


TRI_BUDGET = 30000


def fit_budget(rig):
    """Decimates the clothes (largest first) until the character is within TRI_BUDGET."""
    meshes = export_meshes(rig)
    total = tri_count(meshes)
    if total <= TRI_BUDGET:
        return total
    skip = ("_Body", "Eyes", "eyes", "brow", "lash", "_Acc_", "_Prop_")
    cloth = sorted([o for o in meshes if not any(k in o.name for k in skip)], key=lambda o: -tri_count([o]))
    excess = total - TRI_BUDGET
    for o in cloth:
        t = tri_count([o])
        if t < 1500 or excess <= 0:
            continue
        cut = min(excess, int(t * 0.55))
        mod = o.modifiers.new("BudgetDecimate", 'DECIMATE')
        mod.ratio = max(0.4, 1.0 - cut / t)
        bpy.context.view_layer.objects.active = o
        with bpy.context.temp_override(object=o):
            bpy.ops.object.modifier_move_to_index(modifier=mod.name, index=0)
        excess -= t - tri_count([o])
    return tri_count(meshes)


def simplify_materials(rig):
    """MPFB skin/clothes materials are node groups the FBX exporter can't follow. Rewire each one as a plain
    Principled BSDF fed by its base colour (+ alpha) and normal images so the FBX carries the textures."""
    done = set()
    for o in export_meshes(rig):
        for m in o.data.materials:
            if not m or not m.node_tree or m.name in done:
                continue
            done.add(m.name)
            nt = m.node_tree
            imgs = [n.image for n in nt.nodes if n.type == 'TEX_IMAGE' and n.image]
            # also look inside node groups
            for g in [n for n in nt.nodes if n.type == 'GROUP' and n.node_tree]:
                imgs += [n.image for n in g.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image]
            def is_data(i):
                k = i.name.lower() + os.path.basename(i.filepath).lower()
                return i.colorspace_settings.name == 'Non-Color' or "normal" in k or "_ao" in k or "rough" in k or "spec" in k
            base = next((i for i in imgs if not is_data(i)), None)
            normal = next((i for i in imgs if "normal" in (i.name + i.filepath).lower()), None)
            print(f"  [mat] {m.name}: base={base.name if base else None} normal={normal.name if normal else None}")
            if base is None:
                continue
            bsdf_old = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
            rough = bsdf_old.inputs["Roughness"].default_value if bsdf_old else 0.7
            for n in list(nt.nodes):
                nt.nodes.remove(n)
            out = nt.nodes.new("ShaderNodeOutputMaterial"); out.location = (400, 0)
            bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled"); bsdf.location = (100, 0)
            nt.links.new(bsdf.outputs[0], out.inputs["Surface"])
            bsdf.inputs["Roughness"].default_value = rough
            t = nt.nodes.new("ShaderNodeTexImage"); t.image = base; t.location = (-300, 100)
            nt.links.new(t.outputs["Color"], bsdf.inputs["Base Color"])
            if base.depth == 32 or base.alpha_mode != 'NONE':
                nt.links.new(t.outputs["Alpha"], bsdf.inputs["Alpha"])
            if normal is not None:
                tn = nt.nodes.new("ShaderNodeTexImage"); tn.image = normal; tn.location = (-500, -250)
                normal.colorspace_settings.name = 'Non-Color'
                nm = nt.nodes.new("ShaderNodeNormalMap"); nm.location = (-200, -250)
                nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
                nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])


# ----------------------------------------------------------------------------- face shape keys
FACE_SHAPES = ("MouthOpen", "MouthWide", "MouthPucker", "MouthSmile")
FACE_VERSION = 9          # bump to regenerate the shapes and mouth parts in an existing Characters.blend
JAW_ANGLE = 0.30          # radians the jaw swings at MouthOpen = 1


def _flat_material(name, rgb, rough):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*rgb, 1.0)
    return m


def _mouth_object(rig, name, verts, faces, material, head_group="Head"):
    """Mesh object skinned 100% to the Head bone, parented to the rig like the other character meshes."""
    old = bpy.data.objects.get(name)
    if old is not None:
        bpy.data.objects.remove(old, do_unlink=True)
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    me.materials.append(material)
    for p in me.polygons:
        p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = rig
    vg = ob.vertex_groups.new(name=head_group)
    vg.add(list(range(len(me.vertices))), 1.0, 'REPLACE')
    mod = ob.modifiers.new("Armature", 'ARMATURE')
    mod.object = rig
    return ob


def _box(cx, cy, cz, sx, sy, sz):
    v = [(cx + dx * sx / 2, cy + dy * sy / 2, cz + dz * sz / 2) for dx in (-1, 1) for dy in (-1, 1) for dz in (-1, 1)]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    return v, f


def _jaw_key(ob, hinge, jaw_weight):
    """MouthOpen shape key that swings the object with the same jaw rotation as the body mesh."""
    ob.shape_key_add(name="Basis", from_mix=False)
    key = ob.shape_key_add(name="MouthOpen", from_mix=False)
    co = np.array([v.co[:] for v in ob.data.vertices], np.float32)
    ang = JAW_ANGLE * jaw_weight(co[:, 0], co[:, 1], co[:, 2])
    ry_, rz_ = co[:, 1] - hinge[1], co[:, 2] - hinge[2]
    moved = co.copy()
    moved[:, 1] = hinge[1] + ry_ * np.cos(ang) - rz_ * np.sin(ang)
    moved[:, 2] = hinge[2] + ry_ * np.sin(ang) + rz_ * np.cos(ang)
    key.data.foreach_set("co", moved.ravel())
    key.value = 0.0


def add_mouth_parts(rig, cx, slit, hinge, lip_front_y, mouth_w, jaw_weight):
    """Dark mouth cavity behind the lips plus upper and lower teeth, so an open mouth shows an inside instead of
    skin. The cavity and the upper teeth follow the head; the lower teeth carry their own MouthOpen shape key that
    swings with the same jaw rotation as the body mesh (they must share the shape key name so CharacterLipSync
    drives them together)."""
    n = rig.name
    yc = lip_front_y + 0.031                                         # centre of the dental arc: its front sits just in front of the dark card
    # cavity: a flattened ellipsoid, darker than anything else on the face
    rx, ry, rz = mouth_w * 0.40, 0.004, 0.0085
    verts, faces, rings, segs = [], [], 8, 14
    for i in range(rings + 1):
        th = np.pi * i / rings
        for j in range(segs):
            ph = 2 * np.pi * j / segs
            verts.append((cx + rx * np.sin(th) * np.cos(ph), lip_front_y + 0.0155 + ry * np.sin(th) * np.sin(ph), slit - 0.0010 + rz * np.cos(th)))
    for i in range(rings):
        for j in range(segs):
            a, b = i * segs + j, i * segs + (j + 1) % segs
            faces.append((a, b, b + segs, a + segs))
    card = _mouth_object(rig, n + "_MouthInside", verts, faces, _flat_material("M_MouthInside", (0.018, 0.004, 0.004), 0.9))
    _jaw_key(card, hinge, jaw_weight)                                  # its lower half drops with the jaw: a dark mouth that grows as it opens

    teeth = _flat_material("M_Teeth", (0.80, 0.77, 0.68), 0.45)
    arc_r, count = 0.021, 6
    for tag, z0, h, shifted in (("Upper", slit - 0.0005, 0.0085, False), ("Lower", slit - 0.0105, 0.0085, True)):
        verts, faces = [], []
        for k in range(count):
            t = (k / (count - 1) - 0.5) * 2 * 0.8
            px, py = cx + arc_r * np.sin(t) * 0.9, yc - arc_r * np.cos(t)
            width = 0.0062 if abs(t) < 0.5 else 0.0052
            v, f = _box(px, py, z0 + h / 2, width, 0.0042, h)
            off = len(verts)
            verts += v
            faces += [tuple(i + off for i in face) for face in f]
        ob = _mouth_object(rig, f"{n}_Teeth{tag}", verts, faces, teeth)
        if shifted:
            _jaw_key(ob, hinge, jaw_weight)


def _smooth(a, e0, e1):
    """Hermite smoothstep of array a between e0 and e1 (works for e0 > e1 too)."""
    t = np.clip((a - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def _group_weights(obj, name):
    w = np.zeros(len(obj.data.vertices), np.float32)
    if name not in obj.vertex_groups:
        return w
    idx = obj.vertex_groups[name].index
    for v in obj.data.vertices:
        for g in v.groups:
            if g.group == idx:
                w[v.index] = g.weight
    return w


def add_face_shapes(rig):
    """Adds mouth shape keys to the character's body mesh so Unity imports them as blendshapes
    (CharacterLipSync drives 'MouthOpen' from the voice line; the others are for finer visemes).

      MouthOpen   jaw drops (rotation about the ear hinge), lower lip and chin follow, upper lip stays
      MouthWide   mouth corners pulled sideways (E / I)
      MouthPucker lips drawn together and pushed forward (O / U)
      MouthSmile  mouth corners lifted

    Located from the body's own vertex groups ('lips', 'ears', 'Head'), so it works for every cast member.
    Safe to call twice: does nothing if the shapes exist. Blender faces -Y, so the face is toward -Y."""
    body = next((o for o in export_meshes(rig) if o.name.endswith("_Body")), None)
    if body is None:
        print(f"  [face] {rig.name}: no body mesh, skipped")
        return False
    me = body.data
    if me.shape_keys and all(n in me.shape_keys.key_blocks for n in FACE_SHAPES) and me.get("face_version") == FACE_VERSION:
        return True
    if "lips" not in body.vertex_groups or "ears" not in body.vertex_groups:
        print(f"  [face] {rig.name}: body has no lips/ears vertex groups, skipped")
        return False

    # The FBX exporter drops shape keys when modifiers change the vertex count, so bake the helper masks in first.
    for mod in [m for m in body.modifiers if m.type == 'MASK']:
        with bpy.context.temp_override(object=body, active_object=body, selected_objects=[body]):
            bpy.ops.object.modifier_move_to_index(modifier=mod.name, index=0)
            bpy.ops.object.modifier_apply(modifier=mod.name)
    me = body.data
    n = len(me.vertices)
    co = np.empty(n * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(n, 3)
    x, y, z = co[:, 0], co[:, 1], co[:, 2]

    lips, ears, head = _group_weights(body, "lips"), _group_weights(body, "ears"), _group_weights(body, "Head")
    L, E = co[lips > 0.1], co[ears > 0.1]
    if len(L) < 20 or len(E) < 20:
        print(f"  [face] {rig.name}: lips/ears groups empty after masking, skipped")
        return False
    cx = float((L[:, 0].min() + L[:, 0].max()) * 0.5)
    slit = float((L[:, 2].min() + L[:, 2].max()) * 0.5)                  # mouth line
    hinge = np.array([cx, float(E[:, 1].mean()) + 0.004, float(E[:, 2].mean()) - 0.012])   # jaw joint, just under the ears
    chin_sel = (head > 0.3) & (y < L[:, 1].min() + 0.03) & (np.abs(x - cx) < 0.025) & (z < slit)
    chin_z = float(z[chin_sel].min()) if chin_sel.any() else slit - 0.05
    mouth_w = float(L[:, 0].max() - L[:, 0].min())

    # ---- MouthOpen: weighted rotation of the lower face about the jaw hinge (X axis)
    def jaw_weight(px, py, pz):
        front = _smooth(py, hinge[1] - 0.005, hinge[1] - 0.045)           # in front of the ears only
        below = _smooth(pz, slit - 0.0005, slit - 0.0030)             # the whole lower lip moves rigidly with the jaw, the upper lip not at all
        under = _smooth(pz, chin_z - 0.045, chin_z + 0.004)               # throat fades out under the chin
        side = 1.0 - 0.65 * _smooth(np.abs(px - cx), 0.04, 0.085)         # cheeks follow less than the middle
        corner_f = 1.0 - 0.2 * _smooth(np.abs(px - cx), 0.3 * mouth_w, 0.7 * mouth_w) * _smooth(np.abs(pz - slit), 0.024, 0.008)  # mouth corners stay put: oval opening
        return (front * below * under * side * corner_f).astype(np.float32)

    w_jaw = jaw_weight(x, y, z)
    inside = _smooth(y, float(L[:, 1].min()) + 0.0105, float(L[:, 1].min()) + 0.0145) * _smooth(np.abs(x - cx), 0.5 * mouth_w, 0.3 * mouth_w) \
        * _smooth(z, slit - 0.034, slit - 0.022) * _smooth(z, slit - 0.0005, slit - 0.0035)
    w_jaw = (w_jaw * (1.0 - 0.6 * inside)).astype(np.float32)   # tongue and mouth floor stay behind the dropping lip
    ang = JAW_ANGLE * w_jaw
    rel_y, rel_z = y - hinge[1], z - hinge[2]
    jaw = co.copy()
    jaw[:, 1] = hinge[1] + rel_y * np.cos(ang) - rel_z * np.sin(ang)
    jaw[:, 2] = hinge[2] + rel_y * np.sin(ang) + rel_z * np.cos(ang)
    behind = (y > float(L[:, 1].min()) + 0.011) & (np.abs(x - cx) < 0.5 * mouth_w) & (z < slit) & (z > slit - 0.036)
    jaw[:, 1] = np.where(behind, np.maximum(jaw[:, 1], float(L[:, 1].min()) + 0.026), jaw[:, 1])   # nothing inside the mouth swings out past the lips

    # ---- Mouth-area falloff for the lip shapes: 1 at the mouth centre, 0 about 4.5 cm out, front of the face only
    r = np.sqrt(((x - cx) / (0.5 * mouth_w + 0.016)) ** 2 + ((z - slit) / 0.036) ** 2)
    ring = _smooth(r, 1.0, 0.25) * _smooth(y, hinge[1] - 0.045, hinge[1] - 0.085)
    sgn = np.sign(x - cx)
    corner = np.clip(np.abs(x - cx) / (0.5 * mouth_w), 0.0, 1.0)

    wide = co.copy()
    wide[:, 0] += sgn * 0.013 * ring * corner
    wide[:, 2] += -0.0015 * ring * corner                             # a flatter, thinner mouth

    pucker = co.copy()
    pucker[:, 0] = cx + (x - cx) * (1.0 - 0.5 * ring)
    pucker[:, 2] = slit + (z - slit) * (1.0 - 0.12 * ring)
    pucker[:, 1] -= 0.014 * ring                                      # lips push forward

    smile = co.copy()
    cr = ring * _smooth(corner, 0.35, 0.95)
    smile[:, 2] += 0.007 * cr
    smile[:, 0] += sgn * 0.0035 * cr
    smile[:, 1] += 0.002 * cr

    if me.shape_keys is None:
        body.shape_key_add(name="Basis", from_mix=False)
    for name, target in (("MouthOpen", jaw), ("MouthWide", wide), ("MouthPucker", pucker), ("MouthSmile", smile)):
        key = me.shape_keys.key_blocks.get(name) or body.shape_key_add(name=name, from_mix=False)
        key.data.foreach_set("co", target.astype(np.float32).ravel())
        key.value = 0.0
        key.slider_min, key.slider_max = 0.0, 1.0
    me["face_version"] = FACE_VERSION
    add_mouth_parts(rig, cx, slit, hinge, float(L[:, 1].min()), mouth_w, jaw_weight)
    moved = int((w_jaw > 0.01).sum())
    print(f"  [face] {rig.name}: shape keys {', '.join(FACE_SHAPES)} on {body.name} "
          f"(slit z={slit:.3f}, chin z={chin_z:.3f}, jaw verts={moved})")
    return True


def render_face_shapes(rig, outdir):
    """QA: renders a close-up of the head with each shape key at 1.0 into outdir/<Name>_face_<Shape>.png."""
    body = next(o for o in export_meshes(rig) if o.name.endswith("_Body"))
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = 640, 640
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    head = rig.data.bones["Head"]
    centre = rig.matrix_world @ Vector((0, head.head_local.y - 0.075, head.head_local.z + 0.05))
    cam_d = bpy.data.cameras.new("FaceCam")
    cam_d.lens = 85
    cam = bpy.data.objects.new("FaceCam", cam_d)
    sc.collection.objects.link(cam)
    cam.location = centre + (Vector((0.0, -0.30, -0.19)) if os.environ.get("FACEFRONT") else Vector((0.35, -0.75, 0.0)))   # three-quarter view from the front (FACEFRONT: straight on, close)
    cam.rotation_euler = (centre - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.camera = cam
    lights = []
    for nm, loc, e in (("Key", (1.0, -1.6, centre.z + 0.5), 260), ("Fill", (-1.4, -1.2, centre.z), 90)):
        ld = bpy.data.lights.new(nm, 'AREA')
        ld.energy, ld.size = e, 1.5
        lo = bpy.data.objects.new(nm, ld)
        sc.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (centre - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        lights.append(lo)
    hidden = []
    for o in sc.objects:
        if o.type in ('MESH', 'ARMATURE') and o is not rig and o.parent is not rig and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    os.makedirs(outdir, exist_ok=True)
    keys = [k for o in rig.children if o.type == "MESH" and o.data.shape_keys for k in o.data.shape_keys.key_blocks if k.name != "Basis"]
    for shape in ("Basis",) + FACE_SHAPES:
        for k in keys:
            k.value = 1.0 if (k.name == shape and shape != "Basis") else 0.0
        sc.render.filepath = os.path.join(outdir, f"{rig.name}_face_{shape}.png")
        bpy.ops.render.render(write_still=True)
    for k in keys:
        k.value = 0.0
    for o in hidden:
        o.hide_render = False
    for o in lights + [cam]:
        bpy.data.objects.remove(o, do_unlink=True)


def export_character(rig):
    name = rig.name
    add_face_shapes(rig)
    fit_budget(rig)
    simplify_materials(rig)
    folder = os.path.join(OUT_ROOT, name)
    os.makedirs(folder, exist_ok=True)
    gather_textures(rig, os.path.join(folder, "Textures"))
    meshes = export_meshes(rig)
    tris = tri_count(meshes)
    x = rig.location.x
    rig.location.x = 0.0
    bpy.context.view_layer.update()
    select_only([rig] + meshes)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(folder, name + ".fbx"), use_selection=True, object_types={'ARMATURE', 'MESH'},
        axis_forward='-Z', axis_up='Y', apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=True, mesh_smooth_type='FACE', use_mesh_modifiers=True,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_armature_deform_only=True, armature_nodetype='NULL', bake_anim=False,
        path_mode='RELATIVE', embed_textures=False)
    rig.location.x = x
    for o in meshes:
        o.select_set(False)
    rig.select_set(False)
    return tris


def render_preview(rig):
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = 720, 1080
    sc.render.film_transparent = False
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
        bg.inputs["Color"].default_value = (0.35, 0.37, 0.4, 1)
        bg.inputs["Strength"].default_value = 0.6
    hidden = []
    for o in bpy.context.scene.objects:
        if o.type in ('MESH', 'ARMATURE') and o is not rig and o.parent is not rig:
            if not o.hide_render:
                o.hide_render = True
                hidden.append(o)
    x = rig.location.x
    shots = []
    for tag, sy in (("front", -1), ("back", 1)):
        shots.append(_shot(sc, rig, x, tag, sy))
    for o in hidden:
        o.hide_render = False
    return shots


def _shot(sc, rig, x, tag, sy):
    cam_d = bpy.data.cameras.new("PreviewCam")
    cam_d.lens = 70
    cam = bpy.data.objects.new("PreviewCam", cam_d)
    sc.collection.objects.link(cam)
    tgt = Vector((x, 0, 0.92))
    cam.location = Vector((x + 1.0 * -sy, 3.7 * sy, 1.25))
    cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
    lights = []
    for nm, loc, e in (("Key", (x + 2.0, 2.5 * sy, 2.8), 380), ("Fill", (x - 2.5, 2.0 * sy, 1.6), 130), ("Rim", (x, -2.5 * sy, 2.5), 400)):
        ld = bpy.data.lights.new(nm, 'AREA')
        ld.energy = e
        ld.size = 2.0
        lo = bpy.data.objects.new(nm, ld)
        sc.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (Vector((x, 0, 1.0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        lights.append(lo)
    sc.camera = cam
    sc.render.filepath = os.path.join(OUT_ROOT, rig.name, f"{rig.name}_preview_{tag}.png")
    bpy.ops.render.render(write_still=True)
    for o in lights + [cam]:
        bpy.data.objects.remove(o, do_unlink=True)
    return sc.render.filepath


# ----------------------------------------------------------------------------- flow
def reset_scene():
    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.armatures, bpy.data.cameras, bpy.data.lights, bpy.data.materials):
        for d in list(coll):
            coll.remove(d)


def finish():
    lines = []
    for rig in STATE["built"]:
        tris = export_character(rig)
        prev = render_preview(rig)
        lines.append(f"{rig.name}: {tris} tris, bones={len(rig.data.bones)}, Head={'Head' in rig.data.bones}, preview={prev}")
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH, check_existing=False)
    report = "\n".join(lines)
    with open(os.path.join(SRC_DIR, "build_report.txt"), "w") as fh:
        fh.write(report + "\n")
    print(report)


def selected_cast():
    if "--" in sys.argv:
        names = sys.argv[sys.argv.index("--") + 1:]
        if names:
            return [c for c in CAST if c["name"] in names]
    return CAST


def view3d():
    for win in bpy.context.window_manager.windows:
        for area in win.screen.areas:
            if area.type == 'VIEW_3D':
                return win, area, next(r for r in area.regions if r.type == 'WINDOW')
    return None


def frame(rig):
    v = view3d()
    if not v:
        return
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in [rig] + export_meshes(rig):
        o.select_set(True)
    bpy.context.view_layer.objects.active = rig
    win, area, region = v
    with bpy.context.temp_override(window=win, area=area, region=region):
        bpy.ops.view3d.view_selected()


def live_step():
    cast = selected_cast()
    i = STATE["i"]
    if i < len(cast):
        c = cast[i]
        print(f"[Characters] building {c['name']} ({i + 1}/{len(cast)})")
        rig = build_character(c, i * SPACING)
        STATE["built"].append(rig)
        frame(rig)
        STATE["i"] = i + 1
        return STEP_SECONDS
    try:
        finish()
        v = view3d()
        if v:
            win, area, region = v
            with bpy.context.temp_override(window=win, area=area, region=region):
                bpy.ops.view3d.view_all()
        print("[Characters] done - Blender stays open.")
    except Exception:
        import traceback
        traceback.print_exc()
    return None


def face_preview():
    """blender -b Characters.blend --python build_characters.py -- --face-preview OUTDIR [NAME ...]
    Adds the face shape keys in memory (nothing is saved or exported) and renders each one for a visual check."""
    args = sys.argv[sys.argv.index("--face-preview") + 1:]
    outdir, names = args[0], args[1:] or [c["name"] for c in CAST]
    for rig in [o for o in bpy.data.objects if o.type == 'ARMATURE' and o.name in names]:
        if add_face_shapes(rig):
            render_face_shapes(rig, outdir)


def reexport():
    """blender -b Characters.blend --python build_characters.py -- --reexport : re-exports every rig in the file."""
    names = [c["name"] for c in CAST]
    for rig in [o for o in bpy.data.objects if o.type == 'ARMATURE' and o.name in names]:
        tris = export_character(rig)
        print(f"{rig.name}: re-exported, {tris} tris")
    bpy.ops.wm.save_mainfile()


def main():
    if "--face-preview" in sys.argv:
        face_preview()
        return
    if "--reexport" in sys.argv:
        reexport()
        return
    reset_scene()
    if bpy.app.background:
        for i, c in enumerate(selected_cast()):
            STATE["built"].append(build_character(c, i * SPACING))
        finish()
    else:
        v = view3d()
        if v:
            v[1].spaces.active.shading.type = 'MATERIAL'
        bpy.app.timers.register(live_step, first_interval=2.0)


main()
