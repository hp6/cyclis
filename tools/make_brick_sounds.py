#!/usr/bin/env python3
"""Makes 10 brick-sound variations with 7 colors each from the source recording.

Usage: make_brick_sounds.py source.mp3 out_folder      (needs ffmpeg, numpy, scipy)
Output: out_folder/<01..10>/<color>.wav, 44.1 kHz mono 16 bit
"""
import subprocess, sys, wave
from pathlib import Path
import numpy as np
from scipy import signal

SR = 44100
# Color of each piece, with its weight step: -3 is the lowest sound, +3 the highest.
COLORS = {"yellow": -3, "red": -2, "orange": -1, "blue": 0, "green": 1, "purple": 2, "cyan": 3}
PENTATONIC = {-3: -10, -2: -7, -1: -5, 0: 0, 1: 2, 2: 5, 3: 7}  # semitones

def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         check=True, capture_output=True).stdout
    return np.frombuffer(raw, np.float32).astype(float)

def cut(x, t0, t1, fade=0.02):
    y = x[int(t0 * SR):int(t1 * SR)].copy()
    n = min(int(fade * SR), len(y)); y[-n:] *= np.linspace(1, 0, n)
    m = min(int(0.001 * SR), len(y)); y[:m] *= np.linspace(0, 1, m)
    return y

def pitch(x, semitones):
    """Like playing a tape faster or slower: a small brick is higher and shorter."""
    ratio = 2 ** (semitones / 12)
    n = int(len(x) / ratio)
    return np.interp(np.arange(n) * ratio, np.arange(len(x)), signal.sosfilt(
        signal.butter(6, min(0.45 * SR / ratio, 0.45 * SR), fs=SR, output="sos"), x) if ratio > 1 else x)

def filt(x, kind, freq, order=2):
    return signal.sosfilt(signal.butter(order, freq, kind, fs=SR, output="sos"), x)

def mix(*parts):
    """parts: (sound, gain, delay in seconds)"""
    n = max(len(s) + int(d * SR) for s, g, d in parts)
    y = np.zeros(n)
    for s, g, d in parts:
        i = int(d * SR); y[i:i + len(s)] += g * s
    return y

def tone(freq, seconds, decay):
    t = np.arange(int(seconds * SR)) / SR
    return np.sin(2 * np.pi * freq * t) * np.exp(-t / decay) * np.minimum(1, t / 0.002)

def pad(x, seconds):
    return np.concatenate([x, np.zeros(int(seconds * SR))])

def ring(x, freq, decay):
    """Passes the knock through a resonance, like a body that rings."""
    r = np.exp(-1 / (decay * SR)); w = 2 * np.pi * freq / SR
    y = signal.lfilter([1 - r], [1, -2 * r * np.cos(w), r * r], pad(x, decay * 4))
    return y / (np.abs(y).max() + 1e-9)

def room(x, seconds, wet, seed=5):
    rng = np.random.default_rng(seed)
    t = np.arange(int(seconds * SR)) / SR
    ir = filt(rng.standard_normal(len(t)) * np.exp(-t / (seconds / 5)), "lowpass", 4500)
    tail = signal.fftconvolve(x, ir); tail /= np.abs(tail).max() + 1e-9
    return mix((x, 1, 0), (tail, wet, 0.012))

def finish(x):
    x = filt(x, "highpass", 45)
    tail = np.nonzero(np.abs(x) > 0.002 * np.abs(x).max())[0][-1] + 1
    x = x[:tail].copy()
    n = min(int(0.015 * SR), len(x)); x[-n:] *= np.linspace(1, 0, n)
    # Equal loudness: the loudest 50 ms, with a soft limit on the peak.
    h = int(0.05 * SR); p = np.convolve(x ** 2, np.ones(h) / h); loud = np.sqrt(p.max())
    return 0.89 * np.tanh(x * 0.20 / loud / 0.89)

def build(src):
    full = cut(src, 0.086, 0.40)
    hit1 = cut(src, 0.086, 0.126, 0.012)
    hit2 = cut(src, 0.126, 0.205, 0.03)
    click = cut(src, 0.212, 0.30, 0.04)
    n = lambda a: a / np.abs(a).max()
    hit1, hit2, click = n(hit1), n(hit2), n(click)
    knock = mix((hit1, 1, 0), (filt(click, "lowpass", 3000), 0.15, 0.03))
    return {
        1: ("Natural", "The recording itself, tuned slightly by color.", lambda s: pitch(full, s * 0.7)),
        2: ("Single knock", "Only the first hit. Short and dry.", lambda s: pitch(knock, s * 1.0)),
        3: ("Heavy brick", "Low and dull, with a thump underneath.", lambda s: mix(
            (filt(pitch(full, -6 + s * 0.7), "lowpass", 2600), 1, 0), (tone(78 * 2 ** (s * 0.7 / 12), 0.25, 0.06), 0.55, 0))),
        4: ("Small tile", "High, light and quick.", lambda s: filt(pitch(mix((hit2, 1, 0), (click, 0.3, 0.06)), 6 + s * 0.9), "highpass", 500)),
        5: ("Musical bricks", "Every color rings a note of one scale.", lambda s: mix(
            (n(full), 0.75, 0), (ring(hit1, 330 * 2 ** (PENTATONIC[s] / 12), 0.10), 0.6, 0), (ring(hit1, 660 * 2 ** (PENTATONIC[s] / 12), 0.05), 0.25, 0))),
        6: ("Wood block", "The knock through a hollow wooden body.", lambda s: mix(
            (filt(hit1, "bandpass", [300, 3000]), 0.5, 0), (ring(hit1, 520 * 2 ** (s * 1.2 / 12), 0.028), 0.8, 0), (ring(hit1, 1240 * 2 ** (s * 1.2 / 12), 0.014), 0.4, 0))),
        7: ("Courtyard", "The recording between tall buildings, with a short echo.", lambda s: room(
            mix((pitch(n(full), s * 0.7), 1, 0), (filt(pitch(n(full), s * 0.7), "lowpass", 2200), 0.22, 0.13)), 0.55, 0.35)),
        8: ("Clack-clack", "Two separate knocks. The gap between them depends on the color.", lambda s: mix(
            (pitch(hit1, s * 0.5), 1, 0), (pitch(hit2, s * 0.5), 0.7, 0.075 - s * 0.011))),
        9: ("Old computer", "Crushed like a 1980s game sound.", lambda s: crush(pitch(full, s * 1.0))),
        10: ("Each its own", "Every color mixes the hits differently: the widest difference.", lambda s: character(s, n(full), hit1, hit2, click)),
    }

def crush(x):
    x = x / np.abs(x).max()
    hold = 6  # about 7 kHz
    x = np.repeat(x[::hold], hold)[:len(x)]
    x = np.round(np.tanh(2.2 * x) * 10) / 10
    x[np.abs(x) < 0.05] = 0
    return filt(x, "lowpass", 6500)

def character(s, full, hit1, hit2, click):
    return {
        -3: lambda: mix((filt(pitch(full, -5), "lowpass", 3000), 1, 0), (tone(85, 0.2, 0.05), 0.4, 0)),
        -2: lambda: mix((pitch(hit1, -4), 1, 0), (pitch(hit2, -3), 0.6, 0.06)),
        -1: lambda: mix((pitch(hit2, -1), 1, 0), (click, 0.35, 0.09)),
        0: lambda: full,
        1: lambda: mix((pitch(hit1, 1), 1, 0), (pitch(click, 2), 0.6, 0.05), (pitch(click, 5), 0.35, 0.1)),
        2: lambda: room(pitch(hit2, 2), 0.3, 0.3),
        3: lambda: filt(mix((pitch(hit1, 5), 1, 0), (pitch(hit1, 7), 0.5, 0.045)), "highpass", 350),
    }[s]()

def save(path, x):
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())

if __name__ == "__main__":
    out = Path(sys.argv[2])
    for number, (name, text, make) in build(load(sys.argv[1])).items():
        lengths = []
        for color, step in COLORS.items():
            x = finish(make(step))
            assert np.isfinite(x).all() and np.abs(x).max() <= 0.9
            save(out / f"{number:02d}" / f"{color}.wav", x)
            lengths.append(len(x) / SR)
        print(f"{number:2d} {name:15s} {min(lengths):.2f}-{max(lengths):.2f} s")
