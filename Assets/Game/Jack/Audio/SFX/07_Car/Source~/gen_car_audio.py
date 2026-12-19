"""Synthesises the scene 07 car sounds (our own, no third-party audio): a petrol engine idling outside, heard from
indoors, as a seamless 6 s loop. Run: python gen_car_audio.py <output folder>"""
import sys, wave
import numpy as np
OUT = sys.argv[1]
SR = 44100
rng = np.random.default_rng(7)

def save(name, x):
    x = x / (np.max(np.abs(x)) + 1e-9) * 0.85
    with wave.open(f"{OUT}/{name}.wav", "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())

def lowpass(x, cutoff):
    # one-pole, run forwards and backwards (zero phase)
    a = np.exp(-2 * np.pi * cutoff / SR)
    for _ in range(2):
        y = np.empty_like(x); acc = 0.0
        for i, v in enumerate(x):
            acc = (1 - a) * v + a * acc; y[i] = acc
        x = y[::-1]
    return x

n = SR * 6
t = np.arange(n) / SR
# Firing rate wobbles a little around 26 Hz (4-cylinder at ~780 rpm); periodic over the loop so it repeats cleanly.
wob = 0.6 * np.sin(2 * np.pi * t / 6 * 3) + 0.3 * np.sin(2 * np.pi * t / 6 * 7)
f = 26 + wob
phase = 2 * np.pi * np.cumsum(f) / SR
phase *= (2 * np.pi * round(phase[-1] / (2 * np.pi))) / phase[-1]     # whole number of cycles: loops without a click
x = np.zeros(n)
for k, amp in ((1, 1.0), (2, 0.7), (3, 0.35), (4, 0.3), (6, 0.12), (8, 0.06)):
    x += amp * np.sin(k * phase + rng.uniform(0, 6.28))
# Combustion roughness: pulses with jitter.
pulse = (np.sin(phase) > 0.92).astype(float) * rng.uniform(0.6, 1.0, n)
x += 0.5 * lowpass(pulse, 400)
noise = lowpass(rng.normal(0, 1, n), 160)
x += 0.25 * noise / np.max(np.abs(noise))
x = lowpass(x, 330)                       # heard through walls and glass
fade = int(SR * 0.05)                     # tiny crossfade of the ends
x[:fade] = x[:fade] * np.linspace(0, 1, fade) + x[-fade:] * np.linspace(1, 0, fade)
x = x[: n - fade]
save("sfx_car_idle_outside_loop", x)
print("done")
