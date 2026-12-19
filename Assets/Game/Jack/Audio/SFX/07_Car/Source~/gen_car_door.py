"""Synthesises a car door shutting, heard from some way off (our own sound, no third-party audio): a dull body thunk,
the latch, a short panel rattle. Run: python gen_car_door.py <output folder>"""
import sys, wave
import numpy as np
from scipy.signal import butter, sosfiltfilt
OUT = sys.argv[1]
SR = 44100
rng = np.random.default_rng(3)

def lp(x, f): return sosfiltfilt(butter(4, f, fs=SR, output="sos"), x)
def bp(x, lo, hi): return sosfiltfilt(butter(3, [lo, hi], btype="band", fs=SR, output="sos"), x)

n = int(SR * 1.1)
t = np.arange(n) / SR
x = np.zeros(n)
# body thunk: two damped low modes
for f, d, a in ((78, 9, 1.0), (131, 14, 0.6), (205, 22, 0.3)):
    x += a * np.sin(2 * np.pi * f * t) * np.exp(-d * t)
# impact transient
imp = rng.normal(0, 1, n) * np.exp(-t * 90)
x += 0.9 * lp(imp, 1800)
# latch: two small metallic clicks
for c, a in ((0.012, 0.5), (0.034, 0.35)):
    i = int(c * SR); k = np.zeros(n); k[i:i + 400] = rng.normal(0, 1, 400) * np.exp(-np.arange(400) / 60)
    x += a * bp(k, 1500, 6000)
# panel rattle
rat = rng.normal(0, 1, n) * np.exp(-t * 18) * (0.5 + 0.5 * np.sin(2 * np.pi * 31 * t))
x += 0.15 * bp(rat, 300, 1400)
x = lp(x, 2500)                    # heard from 15 m away, through the trees
x *= np.minimum(1, (n - np.arange(n)) / (SR * 0.2))
x = x / np.max(np.abs(x)) * 0.9
with wave.open(f"{OUT}/sfx_car_door_outside.wav", "wb") as w:
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes((x * 32767).astype(np.int16).tobytes())
print("done")
