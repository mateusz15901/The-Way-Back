"""Builds the scene 07 undergrowth clumps from Poly Haven (CC0) plant scans: each Poly Haven file is a row of single
plants; we scatter several of them into one clump (random yaw/scale), decimate, and export one FBX per clump with two LOD
meshes (LOD0, LOD1) and one material slot named after the plant. Run with Blender:
  blender -b -P build_undergrowth.py -- <folder with shrub_02..> <out folder>
Input folder layout: <in>/<plant>/<plant>_raw.fbx (from polyhaven.com, 1k fbx)."""
import bpy, sys, math, random, mathutils
IN, OUT = sys.argv[sys.argv.index('--') + 1:][:2]

# name: (source, stems per clump, scale range, clump radius, LOD0 tris, LOD1 tris, variants, stem filter)
CLUMPS = {
    "Bush_Leafy": ("shrub_04", 7, (2.2, 3.4), 0.45, 4200, 1100, 3, "LOD0"),
    "Bush_Dry":   ("shrub_02", 3, (0.7, 1.0), 0.40, 3600, 1000, 2, "LOD0"),
    "Nettles":    ("nettle_plant", 7, (1.5, 2.3), 0.38, 3000, 800, 2, "LOD0"),
    "Grass":      ("grass_medium_02", 9, (1.7, 2.6), 0.42, 2600, 600, 3, ""),
    "Weeds":      ("weed_plant_02", 6, (1.8, 2.6), 0.40, 1400, 400, 1, "LOD0"),
}

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def load(src, filt):
    bpy.ops.import_scene.fbx(filepath=f"{IN}/{src}/{src}_raw.fbx")
    ms = [o for o in bpy.data.objects if o.type == 'MESH' and (filt in o.name)]
    # stems should start at the ground: put each object's origin at its lowest point
    for o in ms:
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in ms:
        zs = [v.co.z for v in o.data.vertices]
        xs = [v.co.x for v in o.data.vertices]; ys = [v.co.y for v in o.data.vertices]
        cx, cy, lo = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)
        for v in o.data.vertices: v.co -= mathutils.Vector((cx, cy, lo))
    return ms

def clump(ms, n, srange, radius, rng, name):
    parts = []
    for i in range(n):
        s = rng.choice(ms)
        c = s.copy(); c.data = s.data.copy(); bpy.context.collection.objects.link(c)
        k = rng.uniform(*srange)
        ang = rng.uniform(0, 6.283); r = radius * math.sqrt(rng.random()) * (0.25 if i == 0 else 1.0)
        c.scale = (k, k, k * rng.uniform(0.9, 1.15))
        c.rotation_euler = (rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), rng.uniform(0, 6.283))
        c.location = (math.cos(ang) * r, math.sin(ang) * r, -0.02)
        parts.append(c)
    bpy.ops.object.select_all(action='DESELECT')
    for p in parts: p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name
    return o

def decimate(o, target):
    tot = len(o.data.polygons)
    if tot > target:
        m = o.modifiers.new('d', 'DECIMATE'); m.ratio = target / tot
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.modifier_apply(modifier='d')

for out_name, (src, n, srange, radius, t0, t1, variants, filt) in CLUMPS.items():
    for v in range(variants):
        reset()
        rng = random.Random(sum(map(ord, out_name)) * 31 + v)
        stems = load(src, filt)
        # LOD0 clump, then a copy decimated harder for LOD1
        lod0 = clump(stems, n, srange, radius, rng, "LOD0")
        for o in list(bpy.data.objects):
            if o is not lod0: bpy.data.objects.remove(o, do_unlink=True)
        lod1 = lod0.copy(); lod1.data = lod0.data.copy(); lod1.name = "LOD1"; bpy.context.collection.objects.link(lod1)
        decimate(lod0, t0); decimate(lod1, t1)
        for o in (lod0, lod1):
            for p in o.data.polygons: p.use_smooth = True
            mats = o.data.materials
            keep = mats[0] if len(mats) else bpy.data.materials.new("m")
            o.data.materials.clear(); o.data.materials.append(keep)
            keep.name = f"plant_{src}"
            # all faces on slot 0
            for p in o.data.polygons: p.material_index = 0
        bpy.ops.object.select_all(action='SELECT')
        suffix = "ABCDE"[v]
        bpy.ops.export_scene.fbx(filepath=f"{OUT}/{out_name}_{suffix}.fbx", use_selection=True, apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
            object_types={'MESH'}, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
        print("BUILT", out_name, suffix, len(lod0.data.polygons), len(lod1.data.polygons))
