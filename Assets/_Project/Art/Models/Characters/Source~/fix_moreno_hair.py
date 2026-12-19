"""Removes the fringe from DC Moreno's bob01 hair so both eyes are visible (it hung across one eye).
Run from this folder: blender -b Characters.blend --python fix_moreno_hair.py
Deletes the hair faces in front of the face (within 36 degrees of straight ahead, below z 1.545), which leaves a short
fringe above the brows. Re-exports only DetectiveMoreno. Safe to run once; the edited .blend is not committed."""
import bpy, bmesh, math, os, sys
HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, "build_characters.py"), encoding="utf-8").read().rstrip()
assert src.endswith("main()")
# MPFB isn't needed for a re-export; stub it so build_characters.py can be loaded outside the MPFB Blender.
import sys, types
for n in ("bl_ext", "bl_ext.blender_org", "bl_ext.blender_org.mpfb", "bl_ext.blender_org.mpfb.services"):
    if n not in sys.modules:
        sys.modules[n] = types.ModuleType(n)
sys.modules["bl_ext.blender_org.mpfb.services"].__getattr__ = lambda name: types.SimpleNamespace()
g = {"__file__": os.path.join(HERE, "build_characters.py"), "__name__": "bc"}
exec(compile(src[:-len("main()")], "build_characters.py", "exec"), g)

if "DetectiveMoreno" not in bpy.data.objects:
    bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE, "Characters.blend"))
hair = bpy.data.objects["DetectiveMoreno_bob01"]
cx, cy, LIM, ZT = 4.5, -0.02, 36.0, 1.545
bm = bmesh.new(); bm.from_mesh(hair.data)
mw = hair.matrix_world
dead = []
for f in bm.faces:
    p = mw @ f.calc_center_median()
    if p.y > 0 or p.z > ZT:
        continue
    if abs(math.degrees(math.atan2(p.y - cy, p.x - cx)) + 90) < LIM:
        dead.append(f)
bmesh.ops.delete(bm, geom=dead, context='FACES')
bm.to_mesh(hair.data); bm.free()
print("deleted", len(dead), "hair faces")
print("tris", g["export_character"](bpy.data.objects["DetectiveMoreno"]))
