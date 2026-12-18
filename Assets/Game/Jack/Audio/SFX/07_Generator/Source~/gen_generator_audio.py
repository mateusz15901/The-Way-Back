"""Synthesises the scene 07 generator sounds (our own, no third-party audio): a small petrol generator behind the house
running (seamless 4 s loop) and the same generator running out of fuel (surges, misfires, coughs, stops; about 6 s).
Both are low-passed as if heard through the walls. Run: python gen_generator_audio.py <output folder>"""
import sys, wave
import numpy as np
from scipy.signal import butter, sosfiltfilt
OUT = sys.argv[1]
SR = 44100
rng = np.random.default_rng(11)

def save(name, x, peak=0.85):
    x = x / (np.max(np.abs(x)) + 1e-9) * peak
    with wave.open(f"{OUT}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())

def lp(x, f):
    return sosfiltfilt(butter(4, f, fs=SR, output="sos"), x)

def engine(freq, fire, n):
    """freq: firing rate per sample (Hz); fire: 0..1 per sample, how hard each stroke fires (0 = misfire)."""
    phase = 2 * np.pi * np.cumsum(freq) / SR
    x = np.zeros(n)
    for k, amp in ((1, 1.0), (2, 0.55), (3, 0.4), (4, 0.22), (5, 0.15), (7, 0.08)):
        x += amp * np.sin(k * phase + k * 0.7)
    x *= 0.4 + 0.6 * fire
    bang = (np.sin(phase) > 0.95).astype(float) * fire * rng.uniform(0.6, 1.0, n)
    x += 0.9 * lp(bang, 900)
    mech = lp(rng.normal(0, 1, n), 2500) * 0.08          # valve/fan rattle
    return x + mech * (0.3 + 0.7 * fire)

# Running loop: steady ~3000 rpm single cylinder (25 Hz firing), small governor hunt, periodic over the loop.
n = SR * 4
t = np.arange(n) / SR
freq = 25 + 0.35 * np.sin(2 * np.pi * t / 4 * 2) + 0.15 * np.sin(2 * np.pi * t / 4 * 5)
run = engine(freq, np.ones(n), n)
run = lp(run, 700)
fade = int(SR * 0.08)
run[:fade] = run[:fade] * np.linspace(0, 1, fade) + run[-fade:] * np.linspace(1, 0, fade)
run = run[: n - fade]
save("sfx_generator_running_loop", run, 0.8)

# Running out of fuel: 1 s steady, then lean surges (rpm hunts), misfires, two coughs, a last chug, stops.
n = int(SR * 6.5)
t = np.arange(n) / SR
freq = np.full(n, 25.0)
fire = np.ones(n)
surge = (t > 1.0) & (t < 3.6)
freq[surge] += 3.5 * np.sin(2 * np.pi * 1.6 * (t[surge] - 1.0)) - 1.5 * (t[surge] - 1.0)
for c in (1.35, 1.9, 2.3, 2.75, 3.1, 3.4):                 # misfires
    m = (t > c) & (t < c + rng.uniform(0.08, 0.16)); fire[m] = 0.05
dying = t >= 3.6
freq[dying] = np.maximum(25 - 3.5 * 1.0 - 9.0 * (t[dying] - 3.6) ** 1.3, 0.0) + 0.0
for c, d in ((3.9, 0.25), (4.45, 0.3)):                     # coughs: catches briefly, dies again
    m = (t > c) & (t < c + d); freq[m] += 8 * np.sin(np.pi * (t[m] - c) / d)
stop = 5.4
fire[t > stop] = 0.0
freq[t > stop] = np.maximum(freq[t > stop] * np.exp(-(t[t > stop] - stop) * 6), 0)
x = engine(np.maximum(freq, 0.01), fire, n)
env = np.ones(n)
env[t > stop] = np.exp(-(t[t > stop] - stop) * 5)
x *= env
# last clunk and a tick of cooling metal
clunk = np.zeros(n); i = int(stop * SR); clunk[i:i + 2000] = rng.normal(0, 1, 2000) * np.exp(-np.arange(2000) / 300)
x += 1.2 * lp(clunk, 500)
x = lp(x, 700)
x[-int(SR * 0.3):] *= np.linspace(1, 0, int(SR * 0.3))
save("sfx_generator_dies", x, 0.9)
print("done")
