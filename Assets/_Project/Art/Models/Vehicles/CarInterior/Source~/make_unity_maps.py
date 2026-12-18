"""Writes T_Car_<Mat>_MetallicSmoothness.png (R = metallic, A = 1 - roughness) from the existing maps, for URP Lit.
Run: blender --background --factory-startup --python make_unity_maps.py"""
import bpy, os, glob
import numpy as np
TEX = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Textures")


def load(path):
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = 'Non-Color'
    w, h = img.size
    a = np.array(img.pixels[:], np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    return a


for rough_path in glob.glob(os.path.join(TEX, "T_Car_*_Roughness.png")):
    stem = rough_path[:-len("_Roughness.png")]
    r = load(rough_path)
    out = np.zeros_like(r)
    if os.path.isfile(stem + "_Metallic.png"):
        out[..., 0] = load(stem + "_Metallic.png")[..., 0]
    out[..., 3] = 1.0 - r[..., 0]
    h, w = r.shape[:2]
    img = bpy.data.images.new(os.path.basename(stem) + "_MetallicSmoothness", w, h, alpha=True, float_buffer=False)
    img.colorspace_settings.name = 'Non-Color'
    img.alpha_mode = 'STRAIGHT'
    img.pixels.foreach_set(out.ravel())
    img.filepath_raw = stem + "_MetallicSmoothness.png"
    img.file_format = 'PNG'
    img.save()
    print("wrote", img.filepath_raw)
