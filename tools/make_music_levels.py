#!/usr/bin/env python3
"""Bakes the loudness of 16 frequency bands of the music, 30 times a second, for the glow around the ring.

Usage: make_music_levels.py music.ogg out.levels      (needs ffmpeg, numpy, scipy)
File: "CYLV", then bands, frames per second and frame count (int32), then one byte for each band of each frame.
"""
import struct, subprocess, sys
import numpy as np
from scipy.ndimage import percentile_filter

SR, FPS, BANDS, SIZE = 44100, 30, 16, 4096
raw = subprocess.run(["ffmpeg", "-v", "error", "-i", sys.argv[1], "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"], check=True, capture_output=True).stdout
x = np.frombuffer(raw, np.float32).astype(float)
frames = int(np.ceil(len(x) / SR * FPS))
edges = np.geomspace(40, 7000, BANDS + 1); freqs = np.fft.rfftfreq(SIZE, 1 / SR); win = np.hanning(SIZE)
loop = np.concatenate([x[-SIZE:], x, x[:SIZE]])  # the loop has no edges
level = np.zeros((frames, BANDS))
for i in range(frames):
    c = SIZE + int(i / FPS * SR); p = np.abs(np.fft.rfft(loop[c - SIZE // 2:c + SIZE // 2] * win)) ** 2
    for b in range(BANDS):
        k = (freqs >= edges[b]) & (freqs < edges[b + 1])
        if not k.any(): k[np.argmin(np.abs(freqs - np.sqrt(edges[b] * edges[b + 1])))] = True
        level[i, b] = np.sqrt(p[k].mean())
db = 20 * np.log10(level + 1e-6)
# Each band moves between its own quiet and loud; the window of 12 s keeps the quiet opening alive too.
w = FPS * 12 + 1
hi = percentile_filter(db, 95, size=(w, 1), mode="wrap"); lo = percentile_filter(db, 12, size=(w, 1), mode="wrap")
hi = np.maximum(hi, np.percentile(db, 97, axis=0) - 22)
out = np.clip((db - lo) / np.maximum(hi - lo, 9), 0, 1) ** 1.5
open(sys.argv[2], "wb").write(b"CYLV" + struct.pack("<iii", BANDS, FPS, frames) + np.round(out * 255).astype(np.uint8).tobytes())
print(f"{frames} frames, {frames / FPS:.2f} s, mean {out.mean():.2f}, beat contrast {np.abs(np.diff(out[:, :4].mean(1))).mean():.3f}")
