#!/usr/bin/env python3
"""Makes 10 sounds for a completed ring, each for 1 to 4 rings at once, in the key of the game music (D sharp minor).

Usage: make_clear_sounds.py stems_folder out_folder    (stems: drums, bass as .flac)
"""
import sys, wave
from pathlib import Path
import numpy as np
from scipy import signal
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
import make_music as mm
import make_music_sfx as ms

SR = mm.SR
TUNE = -0.037                    # the track is 4 cents flat
PENTA = [0, 3, 5, 7, 10]         # D# F# G# A# C#
ROOT = 63                        # D#4

def hz(midi): return 440 * 2 ** ((midi + TUNE - 69) / 12)
def step(k, root=ROOT): return root + 12 * (k // 5) + PENTA[k % 5]  # k-th note of the scale
def axis(seconds): return np.arange(int(seconds * SR)) / SR
def noise(seconds, seed): return np.random.default_rng(seed).standard_normal(int(seconds * SR))

def lay(*parts):
    """(start, sound, gain, pan -1 to 1) on one stereo track."""
    n = max(int(t * SR) + len(y) for t, y, g, p in parts)
    out = np.zeros((n, 2))
    for t, y, g, p in parts:
        a = int(t * SR); y = y if y.ndim == 2 else np.stack([y * np.cos((p + 1) * np.pi / 4), y * np.sin((p + 1) * np.pi / 4)], 1) * 1.41
        out[a:a + len(y)] += g * y
    return out

def tail(x, seconds, wet, tone=6000):
    return mm.reverb(np.vstack([x, np.zeros((int(seconds * SR), 2))]), seconds, wet, tone)

# ---- Instruments ----

def pulse(f, seconds, decay, duty=0.25):
    t = axis(seconds); return mm.pulse(f * t, duty) * np.exp(-t / decay) * np.minimum(1, t / 0.002)

def bell(f, seconds, decay, ratio=3.5, depth=2.2):
    t = axis(seconds); return np.sin(2 * np.pi * f * t + depth * np.exp(-t / (decay * 0.35)) * np.sin(2 * np.pi * f * ratio * t)) * np.exp(-t / decay) * np.minimum(1, t / 0.001)

def music_box(f, seconds):
    t = axis(seconds)
    y = sum(g * np.sin(2 * np.pi * f * r * t) * np.exp(-t / d) for r, g, d in ((1, 1, 0.45), (2.0, 0.25, 0.25), (5.4, 0.3, 0.06), (8.9, 0.15, 0.03)))
    return y * np.minimum(1, t / 0.001)

def cowbell(f, seconds, decay):
    t = axis(seconds); y = mm.pulse(f * t, 0.5) + 0.8 * mm.pulse(f * 1.4815 * t, 0.5)
    return mm.filt(y, "bandpass", [f * 0.9, min(9000, f * 7)]) * (0.35 * np.exp(-t / 0.015) + np.exp(-t / decay))

def pluck(f, seconds, seed, bright=0.5):
    n = int(seconds * SR); d = SR / f - 0.5; k = int(d); frac = d - k  # the mean below delays by half a sample
    burst = mm.filt(np.random.default_rng(seed).uniform(-1, 1, k + 1), "lowpass", 7000 * bright + 2500, 1)
    x = np.zeros(n); x[:k + 1] = burst
    a = np.zeros(k + 3); a[0] = 1; g = 0.994      # string: y[n] = x[n] + g * (mean of two old samples)
    a[k] -= g * 0.5 * (1 - frac); a[k + 1] -= g * 0.5; a[k + 2] -= g * 0.5 * frac
    return signal.lfilter([1], a, x)

def vowel(f, seconds, seed):
    t = axis(seconds); rng = np.random.default_rng(seed); out = np.zeros(len(t))
    for v in range(4):
        pitch = f * 2 ** ((rng.normal(0, 7) + 9 * np.sin(2 * np.pi * rng.uniform(4.6, 5.6) * t + rng.uniform(0, 6))) / 1200)
        out += signal.sawtooth(2 * np.pi * np.cumsum(pitch) / SR + rng.uniform(0, 6))
    return sum(g * mm.filt(out, "bandpass", [c - w, c + w], 1) for c, w, g in ((700, 110, 1), (1100, 130, 0.7), (2700, 250, 0.25)))

# ---- The sounds; n is the number of rings (1 to 4) ----

def chip_run(n, s):
    notes = 4 + 2 * n; gap = 0.045
    y = [(i * gap, pulse(hz(step(i + 2)), 0.12, 0.06), 0.8, 0) for i in range(notes)]
    last = step(notes + 1)
    for k in range(3): y.append((notes * gap + k * 0.1, pulse(hz(last + (12 if k % 2 else 0)), 0.3, 0.1), 0.7 - 0.15 * k, 0))
    return mm.crush(lay(*y), 22050, 5, 8000)

def coin(n, s):
    y = [(0, pulse(hz(step(8)), 0.08, 0.2, 0.5), 0.8, 0)]
    for k in range(n): y.append((0.07 + 0.085 * k, pulse(hz(step(10 + 2 * k)), 0.55, 0.16, 0.5), 0.85, 0))
    return mm.crush(lay(*y), 22050, 5, 9000)

def box(n, s):
    order = [5, 7, 8, 10, 12, 13, 15][:3 + n]
    return tail(lay(*[(i * 0.07, music_box(hz(step(k)), 1.1), 0.8, (-1) ** i * 0.35) for i, k in enumerate(order)]), 1.0, 0.3, 8000)

def glass(n, s):
    rng = np.random.default_rng(4 + n); y = [(0, mm.filt(noise(0.18, 2), "highpass", 4500) * np.exp(-axis(0.18) / 0.03), 0.5, 0)]
    for i in range(16 + 12 * n):
        t = 0.5 * rng.random() ** 1.6 * (0.8 + 0.25 * n); k = int(rng.integers(13, 22))
        y.append((t, bell(hz(step(k)), 0.35, 0.05 + 0.05 * rng.random(), 2.76, 1.2), 0.5 * (1 - 0.6 * t), rng.uniform(-0.8, 0.8)))
    return tail(lay(*y), 0.8, 0.3, 11000)

def around(n, s):
    T = 0.42 + 0.08 * n; t = axis(T); u = t / T
    f = hz(step(0)) * 2 ** (u ** 1.3 * (0.8 + 0.4 * n)); voice = np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.4 * np.sin(4 * np.pi * np.cumsum(f) / SR)
    wind = mm.filt(noise(T, 6), "bandpass", [700, 6000]); wind = wind / np.abs(wind).max()
    y = (0.6 * voice + 1.0 * wind * u) * (0.25 + 0.75 * u) * np.minimum(1, t / 0.005) * np.minimum(1, (T - t) / 0.02)
    ang = 2 * np.pi * u * n                       # once around the head for each ring
    st = np.stack([y * (0.6 - 0.4 * np.sin(ang)), y * (0.6 + 0.4 * np.sin(ang))], 1)
    ding = [(T - 0.02, bell(hz(step(k)), 0.9, 0.3), g, p) for k, g, p in ((10, 0.8, 0), (12, 0.5, -0.4), (13, 0.5, 0.4))]
    return tail(lay((0, st, 0.8, 0), (0, bell(hz(step(5)), 0.15, 0.05), 0.5, 0), *ding), 0.7, 0.25)

def cowbells(n, s):
    runs = {1: [5, 7, 8, 10], 2: [5, 7, 8, 7, 10, 12], 3: [5, 8, 7, 10, 8, 12, 13], 4: [5, 8, 10, 8, 12, 10, 13, 15]}[n]
    y = [(i * 0.075, cowbell(hz(step(k)), 0.4, 0.07 if i < len(runs) - 1 else 0.2), 0.8, 0) for i, k in enumerate(runs)]
    y.append((0, s["kick"], 0.9, 0)); y.append(((len(runs) - 1) * 0.075, s["clap"], 0.6, 0))
    return mm.crush(tail(lay(*y), 0.5, 0.15), 22050, 6, 9000)

def drop(n, s):
    T = 0.7 + 0.2 * n; t = axis(T); f = hz(27) * (1 + 2.6 * np.exp(-t / 0.045)) * (1 - 0.1 * t / T)
    boom = np.tanh(2.2 * np.sin(2 * np.pi * np.cumsum(f) / SR)) * np.exp(-t / (0.22 + 0.07 * n)) * np.minimum(1, t / 0.003)
    y = [(0, boom, 1.0, 0), (0, s["kick"], 0.9, 0), (0, s["clap"], 0.8, 0)]
    for k in range(n): y.append((0.11 * k, pulse(hz(step(5 + 2 * k)), 0.3, 0.1), 0.35, 0))  # so that small speakers have something too
    for k in range(1, n): y.append((0.11 * k, s["clap"], 0.5, 0.3 * (-1) ** k))
    return mm.crush(tail(lay(*y), 0.6, 0.15, 4000), 16000, 6, 7500)

def choir(n, s):
    T = 0.75 + 0.15 * n; t = axis(T); env = np.minimum(1, t / 0.02) * np.minimum(1, (T - t) / 0.35)
    chord = [54, 58, 61, 66][: 3 + (n > 1)] + [70, 73][: max(0, n - 2)]  # F sharp major, the bright side of the key
    y = [(0, vowel(hz(m + (12 if n == 4 and m < 60 else 0)), T, m) * env, 0.8, 0.5 * np.sin(m * 2.4)) for m in chord]
    norm = max(np.abs(a).max() for _, a, _, _ in y); y = [(a, b / norm, g, p) for a, b, g, p in y]
    y.append((0, s["kick"], 0.5, 0)); y.append((0, bell(hz(78), 0.8, 0.25), 0.35, 0))
    return tail(lay(*y), 1.1, 0.4, 5000)

def balalaika(n, s):
    chord = [63, 66, 70, 75]; y = []
    for r in range(n + 1):                         # strums, the last one rings
        t0 = [0, 0.13, 0.24, 0.35, 0.46][r]; up = 12 if r == n and n > 2 else 0
        for i, m in enumerate(chord if r % 2 == 0 else chord[::-1]):
            y.append((t0 + i * 0.011, pluck(hz(m + up), 0.9 if r == n else 0.2, m + r, 0.9), 0.8, (i - 1.5) * 0.25))
    t1 = [0, 0.13, 0.24, 0.35, 0.46][n]
    for k in range(5 + n): y.append((t1 + 0.05 + k * 0.06, pluck(hz(step(10 + (k == 4 + n) * 2)), 0.5, 90 + k, 1), 0.5, 0.2))  # tremolo on top
    return tail(lay(*y), 0.5, 0.15)

def pop(n, s):
    T = 0.22; t = axis(T); u = t / T
    suck = mm.filt(noise(T, 9), "bandpass", [400, 5000]); suck = suck / np.abs(suck).max() * u ** 2 * np.minimum(1, (T - t) / 0.004)
    whistle = np.sin(2 * np.pi * np.cumsum(220 * 2 ** (u * 2.2)) / SR) * u ** 1.5 * np.minimum(1, (T - t) / 0.004)
    def bubble(f, d=0.05):
        q = axis(0.16); return np.sin(2 * np.pi * np.cumsum(f * (0.55 + 1.0 * np.minimum(1, q / 0.05))) / SR) * np.exp(-q / d) * np.minimum(1, q / 0.001)
    y = [(0, bubble(hz(step(3))), 0.5, 0), (0, suck, 0.6, 0), (0, whistle, 0.35, 0)]
    for k in range(n): y.append((T + 0.075 * k, bubble(hz(step(7 + 2 * k))), 1.0, 0.3 * (-1) ** k * (k > 0)))
    y.append((T + 0.075 * (n - 1) + 0.03, bell(hz(step(12 + n)), 0.5, 0.12), 0.35, 0))
    return tail(lay(*y), 0.35, 0.12)

SOUNDS = [
    ("chip-run", "Chip run", "A fast climb on an 8-bit console voice, with a little shake at the top.", chip_run),
    ("coin", "Coin", "The short arcade reward, with one more coin for each ring.", coin),
    ("music-box", "Music box", "Soft metal notes going up, with a long fade.", box),
    ("glass", "Glass shimmer", "A burst of tiny glass chimes spreading left and right.", glass),
    ("around", "Around the ring", "A tone runs once around your head for each ring, then a bell. Best with headphones.", around),
    ("cowbell", "Cowbell run", "The phonk cowbell climbing the scale, over a kick and clap from the track.", cowbells),
    ("drop", "Bass drop", "A deep 808 boom with the kick and clap from the track.", drop),
    ("choir", "Choir", "A short bright choir chord, fuller with more rings.", choir),
    ("balalaika", "Balalaika strum", "Quick strums and a tremolo, to match the landscape.", balalaika),
    ("pop", "Suck and pop", "A pull inward and a round pop, one pop for each ring.", pop),
]

def finish(y):
    y = mm.filt(y, "highpass", 32)
    h = int(0.1 * SR); p = (y ** 2).mean(1); loud = np.sqrt(np.convolve(p, np.ones(h) / h).max())
    y = 0.89 * np.tanh(y * 0.23 / loud / 0.89)
    level = np.sqrt(np.convolve((y ** 2).mean(1), np.ones(441) / 441, "same")); end = min(len(y), np.nonzero(level > 0.0025)[0][-1] + 2000, int(2.2 * SR))
    y = y[:end]; m = min(end, int(0.06 * SR)); y[-m:] *= np.linspace(1, 0, m)[:, None]; y[:30] *= np.linspace(0, 1, 30)[:, None]
    return y

def save(path, y):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((y * 32767).astype("<i2").tobytes())

def samples(stems):
    d = mm.load(str(stems / "drums.flac")).mean(1)
    kick = ms.cut(d, ms.isolated(d, ms.attacks(d, 30, 130), 0.2)[0], 0.20); clap = ms.cut(d, ms.isolated(d, ms.attacks(d, 1200, 5000), 0.18)[0], 0.17)
    return {"kick": kick / np.abs(kick).max(), "clap": clap / np.abs(clap).max()}

if __name__ == "__main__":
    s, out = samples(Path(sys.argv[1])), Path(sys.argv[2])
    for k, (name, title, text, make) in enumerate(SOUNDS, 1):
        line = []
        for n in range(1, 5):
            y = finish(make(n, s)); assert np.isfinite(y).all() and np.abs(y).max() <= 0.9
            save(out / f"{k:02d}-{name}" / f"{n}.wav", y)
            env = np.abs(y).max(1); peak10 = np.nonzero(env > 0.1)[0][0] / SR * 1000
            f = np.abs(np.fft.rfft(y.mean(1), 1 << 17)) ** 2; q = np.fft.rfftfreq(1 << 17, 1 / SR)
            line.append(f"{len(y)/SR:.2f}s/{peak10:.0f}ms/{np.abs(y).max():.2f}/{int((f*q).sum()/f.sum())}Hz")
        print(f"{k:2d} {title:16s}", "  ".join(line))
