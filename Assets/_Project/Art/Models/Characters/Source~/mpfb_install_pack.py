"""Extracts the MakeHuman CC0 system asset pack into MPFB's user data folder (same as MPFB's 'Load pack from zip')."""
import sys, zipfile, os, json
import bpy

zip_path = sys.argv[sys.argv.index("--") + 1]
mpfb = __import__("bl_ext.blender_org.mpfb.services", fromlist=["LocationService", "AssetService", "TargetService"])
data_dir = mpfb.LocationService.get_user_data()
with zipfile.ZipFile(zip_path) as z:
    z.extractall(data_dir)
mpfb.AssetService.update_all_asset_lists()
report = {"data_dir": data_dir}
for sub in sorted(os.listdir(data_dir)):
    p = os.path.join(data_dir, sub)
    if os.path.isdir(p):
        report[sub] = sorted(os.listdir(p))
report["macro_defaults"] = mpfb.TargetService.get_default_macro_info_dict()
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "mpfb_assets.json")
with open(out, "w") as fh:
    json.dump(report, fh, indent=1)
print("WROTE", out)
