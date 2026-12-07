#!/usr/bin/env python3
"""Cuts brick sounds out of the game music: 10 sets with one sound for each color.

Usage: make_music_sfx.py stems_folder out_folder    (stems: drums, bass, other as .flac)
All sounds get the same 8-bit crush as the music.
"""
import sys
from pathlib import Path
import numpy as np
from scipy import signal
sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).parent))
import make_music as mm
from make_brick_sounds import COLORS, pitch, save

SR = mm.SR
PENTATONIC = {-3: -7, -2: -5, -1: -2, 0: 0, 1: 3, 2: 5, 3: 7}

def attacks(x, lo, hi):
    """Attack times with strength in a frequency band, strongest first."""
    flux, fps = mm.onsets(x); fr = np.linspace(0, SR / 2, flux.shape[0])
    e = flux[(fr >= lo) & (fr < hi)].mean(0)
    k = signal.find_peaks(e, distance=int(0.09 * fps), height=np.percentile(e, 85))[0]
    k = k[np.argsort(-e[k])]
    return [(i / fps, e[i]) for i in k]

def refine(x, t):
    """The exact start: where the level first reaches a tenth of the peak that follows."""
    a = max(0, int((t - 0.03) * SR)); seg = np.abs(x[a:a + int(0.07 * SR)])
    if not len(seg) or seg.max() == 0: return t
    env = signal.lfilter(np.ones(44) / 44, 1, seg)
    return (a + np.nonzero(env > 0.12 * env.max())[0][0]) / SR

def cut(x, t, length, fade=0.6):
    a = int(t * SR); y = x[a:a + int(length * SR)].copy()
    n = len(y); y *= np.where(np.arange(n) > n * (1 - fade), 0.5 + 0.5 * np.cos(np.pi * (np.arange(n) - n * (1 - fade)) / (n * fade)), 1)
    m = int(0.001 * SR); y[:m] *= np.linspace(0, 1, m)
    return y

def isolated(x, found, length):
    """Prefers attacks that rise from near silence and fade by themselves."""
    best = []
    for t, s in found[:120]:
        t = refine(x, t); a = int(t * SR)
        before, body, after = x[max(0, a - 3500):a], x[a:a + int(0.06 * SR)], x[a + int(length * SR):a + int((length + 0.06) * SR)]
        if len(after) < 500 or len(before) < 500: continue
        r = lambda y: np.sqrt((y ** 2).mean()) + 1e-5
        best.append((s * min(8, r(body) / r(before)) * min(4, r(body) / r(after)) ** 0.5, t))
    best.sort(reverse=True)
    return [t for _, t in best]

def distinct(x, times, length, count):
    """Picks hits that sound different from each other."""
    def feat(t):
        y = cut(x, t, length); f = np.log1p(50 * np.abs(np.fft.rfft(y, 4096)))
        f = np.array([b.mean() for b in np.array_split(f[:1500], 40)]); return f / (np.linalg.norm(f) + 1e-9)
    times = times[:60]; fs = [feat(t) for t in times]; chosen = [0]
    while len(chosen) < min(count, len(times)):
        rest = [i for i in range(len(times)) if i not in chosen]
        chosen.append(max(rest, key=lambda i: min(1 - fs[i] @ fs[j] for j in chosen) * (1 - 0.006 * i)))
    centroid = lambda i: (np.arange(40) * fs[i]).sum() / fs[i].sum()
    return [times[i] for i in sorted(chosen, key=centroid)]  # dull to bright

def tone_of(y):
    """How clearly a sound has one pitch (0 to 1)."""
    y = y[:int(0.12 * SR)]; ac = signal.fftconvolve(y, y[::-1])[len(y) - 1:]; ac /= ac[0] + 1e-9
    return ac[int(SR / 1200):int(SR / 80)].max()

def finish(y):
    stereo = mm.crush(np.stack([y, y], 1), 11025, 5, 7000)[:, 0]
    stereo = mm.filt(stereo, "highpass", 45)
    n = len(stereo); m = int(0.012 * SR); stereo[-m:] *= np.linspace(1, 0, m); stereo[:30] *= np.linspace(0, 1, 30)
    h = int(0.05 * SR); loud = np.sqrt(np.convolve(stereo ** 2, np.ones(h) / h).max())
    return 0.89 * np.tanh(stereo * 0.24 / loud / 0.89)

def build(stems):
    drums, bass, other = (mm.load(str(stems / f"{k}.flac")).mean(1) for k in ("drums", "bass", "other"))
    n = min(map(len, (drums, bass, other))); drums, bass, other = drums[:n], bass[:n], other[:n]
    steps = list(COLORS.values())  # -3 to 3
    semis = lambda y, k: [pitch(y, s * k) for s in steps]
    scale = lambda y: [pitch(y, PENTATONIC[s]) for s in steps]
    kicks = isolated(drums, attacks(drums, 30, 130), 0.2); snares = isolated(drums, attacks(drums, 1200, 5000), 0.18); hats = isolated(drums, attacks(drums, 7000, 14000), 0.08)
    kick, snare, hat = cut(drums, kicks[0], 0.20), cut(drums, snares[0], 0.17), cut(drums, hats[0], 0.08)
    notes = isolated(other, attacks(other, 200, 4000), 0.22)[:60]
    pitched = sorted(notes[:40], key=lambda t: -tone_of(cut(other, t, 0.22)))
    lows = isolated(bass, attacks(bass, 30, 600), 0.25)
    stab, stab2 = cut(other, pitched[0], 0.20), cut(other, pitched[1], 0.14)
    low = cut(bass, lows[0], 0.22)
    norm = lambda y: y / np.abs(y).max()
    both = lambda a, b, g: np.pad(norm(a), (0, max(0, len(b) - len(a)))) + g * np.pad(norm(b), (0, max(0, len(a) - len(b))))
    mixed = drums + bass + other
    return [
        ("kick", "Kick", "The cleanest kick drum, tuned by color.", semis(kick, 0.9)),
        ("snare", "Snare", "The cleanest snare or clap, tuned by color.", semis(snare, 0.8)),
        ("hat", "Hat", "A short hi-hat tick, tuned by color.", semis(hat, 1.0)),
        ("kit", "Drum kit", "Seven different drum hits, dull to bright.", [cut(drums, t, 0.17) for t in distinct(drums, kicks[:20] + snares[:20] + hats[:20], 0.17, 7)]),
        ("bass", "Bass note", "One bass note, played as a scale.", scale(low)),
        ("melody", "Melody note", "One note of the melody, played as a scale.", scale(stab)),
        ("pluck", "Short pluck", "A shorter melody note with a tick, played as a scale.", scale(both(stab2, hat, 0.35))),
        ("slices", "Melody slices", "Seven different notes as they are in the track.", [cut(other, t, 0.20) for t in distinct(other, notes, 0.20, 7)]),
        ("punch", "Kick and note", "The kick with a melody note on top. Cuts through best.", [both(kick, pitch(stab2, PENTATONIC[s]), 0.55) for s in steps]),
        ("stabs", "Full stabs", "Seven short pieces of the whole track, on its strongest hits.", [cut(mixed, t, 0.16) for t in distinct(mixed, isolated(mixed, attacks(mixed, 30, 6000), 0.16), 0.16, 7)]),
    ]

if __name__ == "__main__":
    out = Path(sys.argv[2])
    for k, (name, title, text, sounds) in enumerate(build(Path(sys.argv[1])), 1):
        assert len(sounds) == 7
        made = [finish(y) for y in sounds]
        for color, y in zip(COLORS, made):
            assert np.isfinite(y).all(); save(out / f"{k:02d}-{name}" / f"{color}.wav", y)
        info = []
        for y in made:
            f = np.abs(np.fft.rfft(y, 65536)) ** 2; q = np.fft.rfftfreq(65536, 1 / SR); info.append(int((f * q).sum() / f.sum()))
        onset = max(np.nonzero(np.abs(y) > 0.1 * np.abs(y).max())[0][0] / SR * 1000 for y in made)
        print(f"{k:2d} {title:15s} {min(map(len, made))/SR:.2f}-{max(map(len, made))/SR:.2f} s  onset {onset:4.1f} ms  brightness {info}")
