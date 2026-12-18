"""Generates the grime decals for the basement and house in 07_JackWakes (our own textures, no third-party source):
  Grime_Damp.png    - soft dark damp patches with a tide line, RGBA, for walls and ceilings
  Grime_Streaks.png - vertical rain/leak streaks running down from the top edge, RGBA
  Grime_Floor.png   - dark oily stains and drips for floors, RGBA
  Paper_Rules.png / Paper_Page.png - not here (notes are text in the UI)
Usage: python gen_house_tex.py <output folder>
"""
import sys, os
import numpy as np
from PIL import Image, ImageFilter
OUT = sys.argv[1] if len(sys.argv) > 1 else "/tmp/housetex"
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)

def noise(size, cells, seed):
    r = np.random.default_rng(seed)
    g = r.random((cells, cells)).astype(np.float32)
    im = Image.fromarray((g * 255).astype(np.uint8)).resize((size, size), Image.BICUBIC)
    return np.asarray(im, np.float32) / 255

def fbm(size, seed):
    return sum(noise(size, c, seed + c) * a for c, a in ((4, .5), (8, .28), (16, .14), (32, .08)))

def save(name, rgb, alpha):
    a = np.clip(alpha, 0, 1)
    img = np.dstack([np.clip(rgb, 0, 1)] * 1)
    out = np.dstack([(img * 255).astype(np.uint8), (a * 255).astype(np.uint8)])
    Image.fromarray(out, "RGBA").save(os.path.join(OUT, name))

N = 512
# damp patch: a blotch whose darkest rim sits at its edge (a tide line), fading towards the middle
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32) / N
d = np.sqrt(((xx - .5) * 1.1) ** 2 + ((yy - .45) * 0.9) ** 2)
f = fbm(N, 1)
blob = np.clip(1.0 - (d + (f - .5) * .55) / .42, 0, 1)
rim = np.clip(1 - np.abs(blob - .25) / .12, 0, 1) * .5
alpha = np.clip(blob * .55 + rim, 0, 1) * (blob > 0.01)
alpha = np.asarray(Image.fromarray((alpha * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2)), np.float32) / 255
tone = 0.10 + 0.08 * fbm(N, 5)
save("Grime_Damp.png", np.dstack([tone * 1.0, tone * 1.0, tone * 0.85]), alpha * 0.9)

# streaks: dark vertical runs from the top
cols = np.zeros((N, N), np.float32)
for i in range(26):
    x = int(rng.integers(0, N)); w = int(rng.integers(2, 9)); ln = int(rng.integers(N // 5, N))
    prof = np.clip(1 - np.arange(N) / ln, 0, 1) ** 0.8
    for dx in range(-w, w + 1):
        xi = (x + dx) % N
        cols[:, xi] = np.maximum(cols[:, xi], prof * (1 - abs(dx) / (w + 1)) * rng.uniform(.3, 1))
cols *= np.clip(fbm(N, 9) * 1.6 - .2, 0, 1)
cols = np.asarray(Image.fromarray((cols * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5)), np.float32) / 255
tone = 0.07 + 0.05 * fbm(N, 11)
save("Grime_Streaks.png", np.dstack([tone, tone, tone * .85]), cols * .8)

# floor stains: dark glossy-looking blotches
f1 = fbm(N, 21); f2 = fbm(N, 33)
stain = np.clip((f1 - .52) * 5, 0, 1) * np.clip(1 - np.sqrt(((xx - .5) ** 2 + (yy - .5) ** 2)) / .5, 0, 1) ** .6
stain = np.maximum(stain, np.clip((f2 - .6) * 6, 0, 1) * np.clip(1 - np.sqrt(((xx - .3) ** 2 + (yy - .7) ** 2)) / .22, 0, 1))
stain = np.asarray(Image.fromarray((stain * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(2)), np.float32) / 255
tone = 0.04 + 0.04 * f2
save("Grime_Floor.png", np.dstack([tone, tone * .95, tone * .85]), stain * .85)
print("textures ->", OUT)
