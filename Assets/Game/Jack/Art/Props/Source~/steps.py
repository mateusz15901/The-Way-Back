# Muffled footsteps on the floor above: heavy heel-toe thuds through joists and plaster, a board creak now and then.
import numpy as np, wave, sys
SR = 44100
def lowpass(x, fc):
    a = np.exp(-2 * np.pi * fc / SR); y = np.zeros_like(x); s = 0.0
    for i in range(len(x)): s = (1 - a) * x[i] + a * s; y[i] = s
    return y
def step(rng, heavy):
    n = int(SR * 0.5); t = np.arange(n) / SR
    thud = np.sin(2 * np.pi * (55 + 25 * rng.random()) * t) * np.exp(-t * 18) * heavy
    knock = rng.normal(0, 1, n) * np.exp(-t * 60) * 0.35
    toe = np.zeros(n); k = int(SR * (0.07 + 0.03 * rng.random()))
    toe[k:] = (np.sin(2 * np.pi * 70 * t[:n - k]) * np.exp(-t[:n - k] * 25) * 0.45 * heavy)
    return thud + knock + toe
def creak(rng, dur):
    n = int(SR * dur); t = np.arange(n) / SR
    f = 180 + 60 * np.sin(2 * np.pi * 0.7 * t) + 15 * rng.normal(0, 1, n).cumsum() / np.sqrt(n)
    ph = np.cumsum(2 * np.pi * f / SR)
    env = np.sin(np.pi * t / dur) ** 2
    return (np.sign(np.sin(ph)) * 0.25 + np.sin(ph * 2) * 0.2) * env * 0.25
def make(seed, n_steps, gap, out):
    rng = np.random.default_rng(seed)
    total = int(SR * (n_steps * gap + 1.5)); y = np.zeros(total)
    for i in range(n_steps):
        at = int(SR * (0.2 + i * gap + rng.normal(0, 0.03)))
        s = step(rng, 0.8 + 0.3 * rng.random()); y[at:at + len(s)] += s
        if rng.random() < 0.35:
            c = creak(rng, 0.4 + 0.3 * rng.random()); at2 = at + int(SR * 0.05); y[at2:at2 + len(c)] += c[:total - at2]
    y = lowpass(lowpass(y, 420), 420)                       # through the ceiling
    y += np.random.default_rng(seed + 9).normal(0, 0.002, total)
    y = y / np.max(np.abs(y)) * 0.7
    fade = np.ones(total); fade[-SR // 4:] = np.linspace(1, 0, SR // 4); y *= fade
    with wave.open(out, 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((y * 32767).astype(np.int16).tobytes())
make(1, 4, 0.72, sys.argv[1] + '/sfx_upstairs_steps_01.wav')
make(2, 6, 0.68, sys.argv[1] + '/sfx_upstairs_steps_02.wav')
make(3, 3, 0.9, sys.argv[1] + '/sfx_upstairs_steps_03.wav')
print('ok')
