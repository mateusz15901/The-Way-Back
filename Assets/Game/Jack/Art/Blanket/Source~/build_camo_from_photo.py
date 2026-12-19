"""
Makes the blanket textures from the product photo of the real multicam quilted blanket that the project owner supplied as the reference (and allowed us to use).
  camo_albedo.png  the blanket cropped out of the photo, the white background filled in from the cloth (so rounded corners never show white)
  camo_normal.png  quilting shape: a soft normal map made from the blurred brightness of the photo
Needs numpy and pillow only:  python build_camo_from_photo.py <photo.png> <output folder>
"""
import sys, os
import numpy as np
from PIL import Image, ImageFilter

photo, out = sys.argv[1], sys.argv[2]
os.makedirs(out, exist_ok=True)
im = Image.open(photo).convert("RGB")
a = np.array(im).astype(np.int32)
ys, xs = np.where(a.sum(2) < 720)
x0, x1, y0, y1 = xs.min() + 24, xs.max() - 24, ys.min() + 24, ys.max() - 24
crop = im.crop((x0, y0, x1, y1)); c = np.array(crop).astype(np.float32)
bg = (c.sum(2) > 715)    # leftover white in the rounded corners
for r in (6, 14, 32, 64):
    w = (~bg).astype(np.float32)
    num = np.stack([np.array(Image.fromarray((c[..., k] * w).astype(np.uint8)).filter(ImageFilter.BoxBlur(r))).astype(np.float32) for k in range(3)], -1)
    den = np.array(Image.fromarray((w * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(r))).astype(np.float32)[..., None] / 255.0
    fill = num / np.maximum(den, 0.02)
    c = np.where(bg[..., None], fill, c); bg = bg & (den[..., 0] < 0.05)
img = Image.fromarray(np.clip(c, 0, 255).astype(np.uint8))
img.save(os.path.join(out, "camo_albedo.png"))
print("albedo", img.size)
L = np.array(img.convert("L"))
h = np.array(Image.fromarray(L).filter(ImageFilter.GaussianBlur(9))).astype(np.float32) / 255.0
dx = np.roll(h, -2, 1) - np.roll(h, 2, 1); dy = np.roll(h, -2, 0) - np.roll(h, 2, 0)
nx, ny = -dx * 14.0, dy * 14.0; nz = np.ones_like(nx); l = np.sqrt(nx * nx + ny * ny + nz * nz)
nm = np.stack([nx / l * .5 + .5, ny / l * .5 + .5, nz / l * .5 + .5], -1)
Image.fromarray((nm * 255).astype(np.uint8), "RGB").save(os.path.join(out, "camo_normal.png"))
