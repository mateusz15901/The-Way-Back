import sys, numpy as np
from PIL import Image, ImageFilter, ImageDraw
src, dst = sys.argv[1], sys.argv[2]
rng = np.random.default_rng(7)
im = Image.open(src).convert('RGB').filter(ImageFilter.GaussianBlur(1.2))
a = np.asarray(im).astype(np.float32)/255
# faded 1980s print: lifted blacks, lower contrast, warm/magenta cast, cyan loss
a = 0.12 + a*0.78
a[...,0] = a[...,0]*1.06 + 0.03
a[...,1] = a[...,1]*0.97 + 0.01
a[...,2] = a[...,2]*0.80 + 0.04
lum = a.mean(-1, keepdims=True); a = lum + (a-lum)*0.7
h, w, _ = a.shape
yy, xx = np.mgrid[0:h, 0:w]
r = np.sqrt(((xx-w/2)/(w/2))**2 + ((yy-h/2)/(h/2))**2)
a *= (1 - 0.28*np.clip(r-0.45, 0, 1)**1.5)[..., None]
# uneven fading (sun-bleached on one side)
a += (0.10*np.clip((xx/w)-0.55, 0, 1))[..., None]
# grain
g = rng.normal(0, 0.035, (h//2, w//2)).astype(np.float32)
g = np.asarray(Image.fromarray(((g+0.5)*255).clip(0,255).astype(np.uint8)).resize((w, h)), np.float32)/255-0.5
a += g[..., None]*0.9
img = Image.fromarray((a.clip(0,1)*255).astype(np.uint8))
d = ImageDraw.Draw(img, 'RGBA')
# a crease and a few scratches / white specks
d.line([(0, int(h*0.62)), (w, int(h*0.58))], fill=(255,250,235,55), width=3)
d.line([(0, int(h*0.62)+3), (w, int(h*0.58)+3)], fill=(40,30,20,40), width=2)
for _ in range(40):
    x, y = rng.integers(0, w), rng.integers(0, h)
    d.ellipse([x, y, x+rng.integers(1,4), y+rng.integers(1,4)], fill=(255,252,240,int(rng.integers(80,200))))
for _ in range(6):
    x = rng.integers(0, w); y = rng.integers(0, h)
    d.line([(x, y), (x+rng.integers(-60,60), y+rng.integers(20,140))], fill=(250,245,230,70), width=1)
# thin white print border
d.rectangle([0,0,w-1,h-1], outline=(236,228,210,255), width=10)
canvas = Image.new('RGB', (1024, 1024), (236,228,210))
canvas.paste(img, (168, 0))
canvas.save(dst, quality=92)
