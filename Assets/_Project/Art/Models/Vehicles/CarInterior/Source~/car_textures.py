"""
Procedural, seamlessly tiling PBR texture sets for the car interior (2048 px).
Generated with numpy inside Blender (periodic FFT noise, so every map tiles), saved as PNG and
wired into each material's Principled BSDF. One tile covers TILE_METERS of surface; the build
script scales every object's UVs to world size so texel density is consistent.

Maps per material: _BaseColor (sRGB), _Normal (OpenGL, Y+), _Roughness, _Metallic (metal/paint),
_Emission (Display). Wear and grime are baked into colour/roughness as low-frequency variation.
"""
import os
import numpy as np
import bpy

SIZE = 2048
TILE_METERS = 0.4


# ----------------------------------------------------------------------------- noise
def _freqs(n):
    f = np.fft.fftfreq(n) * n
    fy = f[:, None]
    fx = np.fft.rfftfreq(n)[None, :] * n
    return fx, fy


def pnoise(n, lo, hi, seed, beta=1.0, aniso=(1.0, 1.0)):
    """Tileable band-limited noise; lo/hi are cycles per tile. aniso stretches (x, y) frequency space."""
    rng = np.random.default_rng(seed)
    w = rng.standard_normal((n, n)).astype(np.float32)
    F = np.fft.rfft2(w)
    fx, fy = _freqs(n)
    r = np.sqrt((fx * aniso[0]) ** 2 + (fy * aniso[1]) ** 2)
    r[0, 0] = 1.0
    filt = np.where((r >= lo) & (r <= hi), 1.0 / r ** beta, 0.0)
    filt[0, 0] = 0.0
    out = np.fft.irfft2(F * filt, s=(n, n)).astype(np.float32)
    out -= out.min()
    out /= max(out.max(), 1e-6)
    return out


def normal_from_height(h, strength):
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * 0.5 * strength
    nz = np.ones_like(h)
    l = np.sqrt(dx * dx + dy * dy + nz * nz)
    return np.stack([(-dx / l) * 0.5 + 0.5, (-dy / l) * 0.5 + 0.5, (nz / l) * 0.5 + 0.5], axis=-1)


def grid(n):
    v, u = np.mgrid[0:n, 0:n].astype(np.float32) / n
    return u, v


# ----------------------------------------------------------------------------- materials
def fabric(n):
    u, v = grid(n)
    T = 256                                      # threads per tile (~1.6 mm)
    fu, fv = (u * T) % 1.0, (v * T) % 1.0
    checker = ((np.floor(u * T) + np.floor(v * T)) % 2).astype(bool)
    warp = np.sin(np.pi * fv) ** 0.6
    weft = np.sin(np.pi * fu) ** 0.6
    fibre = pnoise(n, 200, 900, 11, 0.3)
    height = np.where(checker, warp, weft) * 0.8 + fibre * 0.2
    heather = pnoise(n, 60, 400, 12, 0.5)
    grime = pnoise(n, 1, 6, 13, 1.6)
    base = 0.055 + 0.03 * (heather - 0.5) + 0.02 * (height - 0.5)
    col = np.stack([base * 1.0, base * 1.02, base * 1.08], -1)
    dirt = np.clip((grime - 0.55) * 2.2, 0, 1)[..., None] * 0.35
    col = col * (1 - dirt) + np.array([0.06, 0.05, 0.04]) * dirt
    rough = 0.88 + 0.08 * (1 - height) - 0.08 * dirt[..., 0]
    return col, normal_from_height(height, 6.0), rough, None, None


def plastic(n):
    grain = pnoise(n, 80, 500, 21, 0.4)
    cells = pnoise(n, 30, 90, 22, 0.2)
    height = grain * 0.7 + cells * 0.3
    wear = pnoise(n, 1, 5, 23, 1.6)
    scuff = np.clip((pnoise(n, 3, 25, 24, 1.0) - 0.62) * 3.0, 0, 1)
    base = 0.028 + 0.006 * (height - 0.5) + 0.006 * (wear - 0.5)
    col = np.stack([base, base, base * 1.04], -1)
    col = col + scuff[..., None] * 0.012                 # pale scuffs
    rough = np.clip(0.62 + 0.06 * (height - 0.5) - 0.18 * np.clip((wear - 0.6) * 2.5, 0, 1) + 0.1 * scuff, 0.3, 0.9)
    return col, normal_from_height(height, 1.6), rough, None, None


def metal(n):
    streak = pnoise(n, 2, 1000, 31, 0.6, aniso=(0.02, 1.0))   # long in U = brushed along U
    fine = pnoise(n, 300, 1000, 32, 0.2, aniso=(0.05, 1.0))
    smudge = pnoise(n, 1, 8, 33, 1.4)
    base = 0.56 + 0.08 * (streak - 0.5) + 0.03 * (fine - 0.5) - 0.06 * np.clip(smudge - 0.6, 0, 1)
    col = np.stack([base, base * 1.01, base * 1.03], -1)
    rough = np.clip(0.28 + 0.12 * (streak - 0.5) + 0.15 * np.clip(smudge - 0.55, 0, 1), 0.1, 0.6)
    height = streak * 0.6 + fine * 0.4
    return col, normal_from_height(height, 1.2), rough, np.ones_like(rough), None


def paint(n):
    flakes = pnoise(n, 400, 1024, 41, 0.0)
    peel = pnoise(n, 20, 60, 42, 1.0)
    dust = pnoise(n, 1, 6, 43, 1.6)
    sparkle = np.clip((flakes - 0.7) * 4, 0, 1)
    base = np.array([0.020, 0.040, 0.085], np.float32)
    col = base[None, None, :] * (0.9 + 0.2 * peel[..., None]) + sparkle[..., None] * 0.03
    d = np.clip((dust - 0.5) * 2.0, 0, 1)[..., None] * 0.3
    col = col * (1 - d) + np.array([0.09, 0.085, 0.08]) * d
    rough = np.clip(0.22 + 0.25 * d[..., 0] + 0.03 * (peel - 0.5), 0.1, 0.7)
    met = np.clip(0.55 + 0.4 * sparkle - 0.4 * d[..., 0], 0, 1)
    return col, normal_from_height(peel, 0.4), rough, met, None


def display(n):
    u, v = grid(n)
    P = 512                                       # pixel grid
    px = (np.sin(np.pi * (u * P % 1.0)) * np.sin(np.pi * (v * P % 1.0))) ** 0.5
    glow = 0.6 + 0.4 * pnoise(n, 1, 4, 51, 1.5)
    col = np.stack([0.008 + 0 * px, 0.010 + 0 * px, 0.014 + 0 * px], -1)
    emit = np.stack([0.05 * px * glow, 0.13 * px * glow, 0.22 * px * glow], -1)
    smear = pnoise(n, 2, 20, 52, 1.2)
    rough = 0.08 + 0.25 * np.clip(smear - 0.55, 0, 1)
    return col, None, rough, None, emit


def glass(n):
    smear = pnoise(n, 2, 40, 61, 1.2)
    col = np.stack([np.full((n, n), 0.62), np.full((n, n), 0.70), np.full((n, n), 0.70)], -1).astype(np.float32)
    rough = 0.03 + 0.18 * np.clip(smear - 0.55, 0, 1)
    return col, None, rough, None, None


GENERATORS = {
    "Trim_Fabric": fabric, "Trim_Plastic": plastic, "Trim_Metal": metal,
    "Body_Paint": paint, "Display": display, "Glass": glass,
}


# ----------------------------------------------------------------------------- image IO
def _save(name, arr, folder, non_color):
    path = os.path.join(folder, name + ".png")
    n = arr.shape[0]
    if arr.ndim == 2:
        arr = np.repeat(arr[..., None], 3, axis=-1)
    rgba = np.concatenate([np.clip(arr, 0, 1), np.ones((n, n, 1), np.float32)], -1).astype(np.float32)
    img = bpy.data.images.get(name)
    if img is not None:
        bpy.data.images.remove(img)
    img = bpy.data.images.new(name, n, n, alpha=False, float_buffer=False)
    if non_color:
        img.colorspace_settings.name = 'Non-Color'
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return img


def build_texture_set(mat, folder, size=SIZE):
    """Generates the maps for one material and wires its Principled BSDF. Returns the written paths."""
    os.makedirs(folder, exist_ok=True)
    col, nrm, rough, met, emit = GENERATORS[mat.name](size)
    stem = "T_Car_" + mat.name
    imgs = {"BaseColor": _save(stem + "_BaseColor", col.astype(np.float32), folder, False)}
    if nrm is not None:
        imgs["Normal"] = _save(stem + "_Normal", nrm.astype(np.float32), folder, True)
    imgs["Roughness"] = _save(stem + "_Roughness", rough.astype(np.float32), folder, True)
    if met is not None:
        imgs["Metallic"] = _save(stem + "_Metallic", met.astype(np.float32), folder, True)
    if emit is not None:
        imgs["Emission"] = _save(stem + "_Emission", emit.astype(np.float32), folder, False)
    # Unity URP Lit packs metallic (R) and smoothness (A, = 1 - roughness) into one map.
    ms = np.zeros(rough.shape[:2] + (4,), np.float32)
    ms[..., 0] = (met[..., 0] if met is not None and met.ndim == 3 else (met if met is not None else 0.0))
    ms[..., 3] = 1.0 - (rough[..., 0] if rough.ndim == 3 else rough)
    ms_img = bpy.data.images.new(stem + "_MetallicSmoothness", ms.shape[1], ms.shape[0], alpha=True)
    ms_img.colorspace_settings.name = 'Non-Color'
    ms_img.pixels.foreach_set(np.clip(ms, 0, 1).ravel())
    ms_img.filepath_raw = os.path.join(folder, stem + "_MetallicSmoothness.png")
    ms_img.file_format = 'PNG'
    ms_img.save()
    _wire(mat, imgs)
    return [i.filepath_raw for i in imgs.values()] + [ms_img.filepath_raw]


def _wire(mat, imgs):
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    for n in [n for n in nt.nodes if n.type in ('TEX_IMAGE', 'NORMAL_MAP')]:
        nt.nodes.remove(n)
    x = bsdf.location.x - 400
    y = bsdf.location.y + 200

    def tex(key, socket, dy):
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = imgs[key]
        node.location = (x, y - dy)
        node.label = key
        nt.links.new(node.outputs["Color"], bsdf.inputs[socket])
        return node
    tex("BaseColor", "Base Color", 0)
    tex("Roughness", "Roughness", 300)
    if "Metallic" in imgs:
        tex("Metallic", "Metallic", 600)
    if "Emission" in imgs:
        tex("Emission", "Emission Color", 900)
        bsdf.inputs["Emission Strength"].default_value = 1.0
    if "Normal" in imgs:
        node = nt.nodes.new("ShaderNodeTexImage")
        node.image = imgs["Normal"]
        node.location = (x - 300, y - 1200)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.location = (x, y - 1200)
        nt.links.new(node.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
