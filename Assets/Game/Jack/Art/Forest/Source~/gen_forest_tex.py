"""
Builds the texture cards for the scene 07 forest from Poly Haven CC0 sources (pine_forest collection):
  FirBranch_BaseColor.png  - a whole spruce/fir branch spray (RGBA), composited from the twigs of fir_tree_01's atlas
  FirBranch_Normal.png     - a soft normal map for it
  FirBark_BaseColor.jpg / FirBark_Normal.jpg - fir_tree_01 bark, 1k
  Grass_BaseColor.png      - one grass tuft cut out of grass_medium_01's atlas (terrain detail texture)
Run: python gen_forest_tex.py <polyhaven download folder> <output folder>
The download folder needs fir_tree_01_twig_diff/alpha_2k.png, fir_tree_01_bark_diff/nor_gl_2k.png,
grass_medium_01_diff_1k.jpg and grass_medium_01_alpha_1k.png (https://polyhaven.com, CC0).
"""
import math, os, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
rng = random.Random(7)

# ---------------------------------------------------------------- twigs from the atlas (x, y, w, h in the 2k atlas)
twig_rgb = Image.open(f"{SRC}/fir_tree_01_twig_diff_2k.png").convert("RGB")
twig_a = Image.open(f"{SRC}/fir_tree_01_twig_alpha_2k.png").convert("L")
atlas = twig_rgb.copy(); atlas.putalpha(twig_a)
BOXES = [(1330, 76, 597, 685), (381, 89, 503, 555), (619, 813, 707, 782), (1292, 920, 675, 786),
         (1004, 526, 294, 299), (785, 586, 162, 204), (1097, 196, 116, 278)]
def largest_piece(img):
    """Keep only the biggest connected piece of the alpha (crops pick up bits of neighbouring twigs)."""
    arr = np.array(img)
    a = arr[..., 3] > 40
    lab = np.zeros(a.shape, np.int32); n = 0; sizes = {}
    # small flood fill labelling (atlas crops are < 800 px, fine in pure numpy/python)
    import collections
    for y0, x0 in zip(*np.nonzero(a)):
        if lab[y0, x0]: continue
        n += 1; q = collections.deque([(y0, x0)]); lab[y0, x0] = n; c = 0
        while q:
            y, x = q.popleft(); c += 1
            for dy in (-2, 0, 2):
                for dx in (-2, 0, 2):
                    yy, xx = y + dy, x + dx
                    if 0 <= yy < a.shape[0] and 0 <= xx < a.shape[1] and a[yy, xx] and not lab[yy, xx]:
                        lab[yy, xx] = n; q.append((yy, xx))
        sizes[n] = c
    if not sizes: return img
    keep = max(sizes, key=sizes.get)
    near = np.zeros_like(a)
    near[lab == keep] = True
    near = np.array(Image.fromarray((near * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5))) > 0
    arr[..., 3] = np.where(near, arr[..., 3], 0)
    return Image.fromarray(arr, "RGBA")

twigs = [largest_piece(atlas.crop((x, y, x + w, y + h))) for x, y, w, h in BOXES]

W, H = 1024, 512
card = Image.new("RGBA", (W, H), (0, 0, 0, 0))
base, tip = np.array([18.0, H / 2]), np.array([1006.0, H / 2])

def stamp(sprite, at, angle_deg, length_px, tint):
    """Put a twig with its stem end at `at`, growing towards angle (image degrees, 0 = +x, 90 = up)."""
    s = length_px / sprite.height
    sp = sprite.resize((max(1, int(sprite.width * s)), max(1, int(sprite.height * s))), Image.LANCZOS)
    arr = np.array(sp).astype(np.float32)
    arr[..., :3] *= np.array(tint, np.float32)
    sp = Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGBA")
    # sprite grows up (-y); rotate so up points along angle: PIL rotates counter-clockwise
    rot = angle_deg - 90.0
    w, h = sp.size
    attach = np.array([w / 2, h - 1.0]) - np.array([w / 2, h / 2])
    r = sp.rotate(rot, resample=Image.BICUBIC, expand=True)
    a = math.radians(rot)
    rx = attach[0] * math.cos(a) + attach[1] * math.sin(a)
    ry = -attach[0] * math.sin(a) + attach[1] * math.cos(a)
    cx, cy = r.size[0] / 2 + rx, r.size[1] / 2 + ry
    card.alpha_composite(r, (int(at[0] - cx), int(at[1] - cy)))

# Main stem (drawn first so twigs cover it), tapering.
draw = ImageDraw.Draw(card)
for i in range(200):
    t0, t1 = i / 200, (i + 1) / 200
    p0, p1 = base + (tip - base) * t0, base + (tip - base) * t1
    wpx = 11 * (1 - t0) + 2
    c = int(62 + 14 * rng.random())
    draw.line([tuple(p0), tuple(p1)], fill=(c, int(c * 0.8), int(c * 0.6), 255), width=int(wpx))

# Side shoots: two rows of twigs angled forward, denser and longer in the middle, a bare-ish inner third like a real spruce.
for i in range(70):
    t = 0.12 + 0.88 * (i / 69) + rng.uniform(-0.01, 0.01)
    at = base + (tip - base) * t
    for side in (-1, 1):
        if t < 0.3 and rng.random() < 0.55: continue
        length = H * (0.34 + 0.2 * math.sin(math.pi * min(1, t * 1.15))) * rng.uniform(0.85, 1.1) * (0.6 if t > 0.9 else 1)
        ang = side * rng.uniform(38, 62)
        g = rng.uniform(0.8, 1.1)
        stamp(rng.choice(twigs[:4]), at, ang, length, (g * 0.95, g, g * 0.9))
# Fill along the top of the stem, and the tip.
for i in range(40):
    t = 0.25 + 0.75 * rng.random()
    at = base + (tip - base) * t
    stamp(rng.choice(twigs), at, rng.uniform(-25, 25), H * rng.uniform(0.18, 0.3), (1, 1, 1))
stamp(twigs[2], tip - np.array([30, 0]), 0, H * 0.32, (1.05, 1.08, 1.0))

# Shrink alpha fringe a touch and save.
rgba = np.array(card)
alpha = rgba[..., 3]
rgb = Image.fromarray(rgba[..., :3])
# bleed colour into transparent pixels so mip maps don't go dark at the edges
bleed = rgb.filter(ImageFilter.GaussianBlur(6))
mask = alpha < 8
out = np.array(rgb); out[mask] = np.array(bleed)[mask]
final = np.dstack([out, alpha])
Image.fromarray(final.astype(np.uint8), "RGBA").save(f"{OUT}/FirBranch_BaseColor.png")

# Soft normal map: height from alpha, blurred.
hgt = np.array(Image.fromarray(alpha).filter(ImageFilter.GaussianBlur(3))).astype(np.float32) / 255
gx = np.gradient(hgt, axis=1); gy = np.gradient(hgt, axis=0)
n = np.dstack([-gx * 6, gy * 6, np.ones_like(hgt)])
n /= np.linalg.norm(n, axis=2, keepdims=True)
Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).save(f"{OUT}/FirBranch_Normal.png")

# Bark.
Image.open(f"{SRC}/fir_tree_01_bark_diff_2k.png").convert("RGB").resize((1024, 1024), Image.LANCZOS).save(f"{OUT}/FirBark_BaseColor.jpg", quality=90)
Image.open(f"{SRC}/fir_tree_01_bark_nor_gl_2k.png").convert("RGB").resize((1024, 1024), Image.LANCZOS).save(f"{OUT}/FirBark_Normal.jpg", quality=92)

# Grass tuft for the terrain: bottom-left tuft of grass_medium_01's atlas.
g = Image.open(f"{SRC}/grass_medium_01_diff_1k.jpg").convert("RGB")
ga = Image.open(f"{SRC}/grass_medium_01_alpha_1k.png").convert("L")
gg = g.copy(); gg.putalpha(ga)
tuft = largest_piece(gg.crop((190, 765, 500, 905))).resize((256, 116), Image.LANCZOS)
sq = Image.new("RGBA", (256, 128), (0, 0, 0, 0)); sq.alpha_composite(tuft, (0, 12))
sq.save(f"{OUT}/Grass_BaseColor.png")
print("done")
