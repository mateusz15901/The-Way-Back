"""
Makes the camo blanket textures (multicam pattern on a quilted wave grid) for Jack's blanket layout (Space).
  camo_albedo.png  2048 x 1280 (blanket is 1.6 x 1.0 m, so about 1.3 mm a pixel), mapped once over the whole blanket
  camo_normal.png  quilting puffs and stitch grooves
Needs numpy and pillow only:  python build_camo.py <output folder>
"""
import sys, os
import numpy as np
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else "/tmp/blanket"
os.makedirs(OUT, exist_ok=True)
W, H = 2048, 1280
rng = np.random.default_rng(11)


def field(sx, sy, seed):
    """Smooth random field in 0..1; sx, sy = blob size in pixels (anisotropic, so blobs can be tall)."""
    r = np.random.default_rng(seed)
    f = np.fft.fft2(r.standard_normal((H, W)))
    fy = np.fft.fftfreq(H)[:, None]; fx = np.fft.fftfreq(W)[None, :]
    g = np.exp(-((fx * sx) ** 2 + (fy * sy) ** 2) * 6.0)
    a = np.real(np.fft.ifft2(f * g))
    a = (a - a.min()) / (a.max() - a.min())
    return a


def rank(a):
    """Even out the histogram so a threshold always covers the same share of the cloth."""
    idx = np.argsort(a.ravel()); out = np.empty(a.size); out[idx] = np.linspace(0, 1, a.size)
    return out.reshape(a.shape)


# the real multicam is tall, ragged splotches: stretch every field vertically
tan_big = rank(field(34, 110, 1)); green_big = rank(field(22, 70, 2)); brown_mid = rank(field(16, 52, 3))
brown_fine = rank(field(5, 16, 4)); pale_fine = rank(field(4, 12, 5)); dark_speck = rank(field(2.2, 7, 6))
cloud = rank(field(120, 220, 7))

# colours taken from the reference photo
base_a = np.array([0.80, 0.74, 0.54]); base_b = np.array([0.66, 0.60, 0.40])      # tan, light and a bit darker
pale = np.array([0.88, 0.84, 0.68]); green = np.array([0.50, 0.55, 0.32])
olive = np.array([0.52, 0.52, 0.30]); brown = np.array([0.42, 0.31, 0.2]); dark = np.array([0.24, 0.18, 0.12])

img = base_a[None, None, :] * (1 - cloud[..., None]) + base_b[None, None, :] * cloud[..., None]
def lay(mask, col): global img; img = img * (1 - mask[..., None]) + col[None, None, :] * mask[..., None]
def soft(a, lo, hi): return np.clip((a - lo) / (hi - lo), 0, 1)

lay(soft(tan_big, 0.62, 0.64), pale * 0.97)
lay(soft(green_big, 0.72, 0.74), green)
lay(soft(green_big * 0.6 + tan_big * 0.4, 0.78, 0.8), olive)
lay(soft(brown_mid, 0.90, 0.915), brown)
lay(soft(brown_fine, 0.945, 0.955), brown * 0.9)
lay(soft(pale_fine, 0.93, 0.94), pale)
lay(soft(dark_speck, 0.975, 0.98), dark)
# fine ripstop weave
y, x = np.mgrid[0:H, 0:W]
rip = (((x % 14) < 1) | ((y % 14) < 1)).astype(float)
img *= (1.0 - 0.025 * rip)[..., None]

# quilting: a wavy diamond grid of stitched seams, puffy between them
def wave_lines(period_x, period_y, amp):
    u = (x + amp * np.sin(y / 90.0)) / period_x; v = (y + amp * np.sin(x / 130.0)) / period_y
    return u, v
u, v = wave_lines(220, 210, 22)
cell = np.sin(np.pi * u) ** 2 * np.sin(np.pi * v) ** 2              # 0 on the seams, 1 mid puff
seam = 1 - np.clip(cell * 9, 0, 1)                                   # narrow line along the seams
puff = cell ** 0.6
shade = 0.94 + 0.09 * puff - 0.09 * seam
img *= shade[..., None]
img = np.clip(img, 0, 1)
Image.fromarray((img * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, "camo_albedo.png"))

# normal map from the puff height and a little cloth grain
hgt = puff * 0.9 + rng.random((H, W)) * 0.02 - seam * 0.5
dx = np.roll(hgt, -2, 1) - np.roll(hgt, 2, 1); dy = np.roll(hgt, -2, 0) - np.roll(hgt, 2, 0)
nx, ny = -dx * 3.0, dy * 3.0; nz = np.ones_like(nx); l = np.sqrt(nx * nx + ny * ny + nz * nz)
nm = np.stack([nx / l * .5 + .5, ny / l * .5 + .5, nz / l * .5 + .5], -1)
Image.fromarray((nm * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, "camo_normal.png"))
print("done", OUT)
