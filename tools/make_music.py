#!/usr/bin/env python3
"""Makes 10 background-music variants from one track. Each is a loop with equal loudness.

Usage: make_music.py source.mp3 out_folder [stems_folder]      (needs ffmpeg, numpy, scipy)
With a stems folder (drums, bass, other as .flac, for example from Demucs) the voices are left out,
and the chip versions read each instrument on its own.
"""
import subprocess, sys
from pathlib import Path
import numpy as np
from scipy import signal

SR = 44100
TARGET_LUFS = -19.0  # quiet enough to leave room for the brick sounds

def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "2", "-ar", str(SR), "-f", "f32le", "-"], check=True, capture_output=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64).reshape(-1, 2)

# ---- Timing: find the tempo and cut whole bars, so the loop keeps its beat ----

def onsets(mono, hop=441):
    _, _, z = signal.stft(mono, SR, nperseg=2048, noverlap=2048 - hop)
    m = np.log1p(100 * np.abs(z))
    flux = np.maximum(0, np.diff(m, axis=1))
    return flux, SR / hop

def timing(mono):
    flux, fps = onsets(mono)
    env = flux.sum(0); env = env - env.mean()
    ac = signal.fftconvolve(env, env[::-1])[len(env) - 1:]
    lags = np.arange(len(ac))
    score = lambda b: np.mean([np.interp(60 / b * 4 * k * fps, lags, ac) for k in range(1, 13)])
    rough = max(np.arange(75, 150, 0.05), key=score)
    best = max(np.arange(rough - 0.3, rough + 0.3, 0.005), key=score)
    beat = 60 / best
    frames = np.arange(len(env))
    grid = lambda p: np.interp(np.arange(p, len(env) / fps - 1, beat) * fps, frames, env).sum()
    phase = max(np.arange(0, beat, 0.005), key=grid)
    return best, beat, phase

def loop_cut(x, beat, phase):
    power = signal.oaconvolve((x ** 2).mean(1), np.ones(SR // 5) / (SR // 5), "same")
    end = np.nonzero(power > 10 ** (-35 / 10))[0][-1] / SR
    bars = int(np.floor((end - phase + beat * 0.5) / (4 * beat)))
    a, b = int(phase * SR), int((phase + bars * 4 * beat) * SR)
    y = x[a:b]
    if len(y) < b - a: y = np.vstack([y, np.zeros((b - a - len(y), 2))])  # the last bar may miss a moment
    return y, bars

# ---- Effects on (samples, 2) arrays ----

def ff(x, chain):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-", "-af", chain, "-ar", str(SR), "-ac", "2", "-f", "f32le", "-"],
                         input=x.astype(np.float32).tobytes(), check=True, capture_output=True).stdout
    return np.frombuffer(raw, np.float32).astype(np.float64).reshape(-1, 2)

def tape(x, speed):  # slower is also lower, like a record
    return signal.resample_poly(x, 1000, int(round(1000 * speed)), axis=0)

def filt(x, kind, freq, order=2):
    return signal.sosfilt(signal.butter(order, freq, kind, fs=SR, output="sos"), x, axis=0)

def wrap(y, n):  # the tail after the loop point sounds on over the start
    out = y[:n].copy(); t = y[n:]
    while len(t):
        k = min(n, len(t)); out[:k] += t[:k]; t = t[n:]
    return out

def reverb(x, seconds, wet, tone=5000, seed=1):
    rng = np.random.default_rng(seed); t = np.arange(int(seconds * SR)) / SR
    ir = rng.standard_normal((len(t), 2)) * np.exp(-6.9 * t / seconds)[:, None]
    ir = filt(filt(ir, "lowpass", tone), "highpass", 180)
    ir[:int(.012 * SR)] = 0
    ir /= np.sqrt((ir ** 2).sum(0))
    return wrap(np.vstack([x, np.zeros_like(ir)]) * (1 - wet * 0.4) + wet * signal.fftconvolve(np.vstack([x, np.zeros_like(ir)]), ir, axes=0)[:len(x) + len(ir)], len(x))

def echo(x, delay, feedback, wet):
    d = int(delay * SR); n = len(x); out = x.copy(); tap = x.copy()
    for k in range(1, 6):
        tap = filt(tap, "lowpass", 4200, 1) * feedback
        out += wet * np.roll(tap, d * k, axis=0)
    return out

def crush(x, rate, bits, smooth):
    hold = SR / rate
    x = filt(x, "lowpass", min(rate * 0.45, 18000), 4)
    x = x / np.percentile(np.abs(x), 99.8)
    idx = (np.floor(np.arange(len(x)) / hold) * hold).astype(int)
    q = 2 ** (bits - 1)
    return filt(np.round(np.clip(x[idx], -1, 1) * q) / q, "lowpass", smooth)

def wobble(x, depth, rate):  # worn tape
    n = np.arange(len(x)); t = n / SR; total = len(x) / SR
    r1, r2 = round(rate * total) / total, round(rate * 6.3 * total) / total  # whole periods: the loop stays smooth
    pos = np.clip(n + depth * SR * (np.sin(2 * np.pi * r1 * t) + 0.12 * np.sin(2 * np.pi * r2 * t)), 0, len(x) - 1)
    return np.stack([np.interp(pos, n, x[:, c]) for c in (0, 1)], 1)

def crackle(n, level, seed=3):
    rng = np.random.default_rng(seed); y = np.zeros(n)
    k = rng.integers(0, n, int(n / SR * 9)); y[k] = rng.standard_normal(len(k)) * rng.random(len(k)) ** 2 * 3
    y = filt(y, "bandpass", [900, 7000]) + filt(rng.standard_normal(n), "lowpass", 5000) * 0.015
    return (y * level)[:, None] * np.ones(2)

# ---- Chip versions: read the notes on a 1/16 grid, then play them on console voices ----

def tuning_and_scale(mono):
    """Offset from A = 440 Hz in semitones, and the seven pitch classes that fit the track best."""
    size = 16384; win = np.hanning(size); freqs = np.fft.rfftfreq(size, 1 / SR)
    peaks = []
    for c in range(0, len(mono) - size, size // 2):
        mag = np.abs(np.fft.rfft(mono[c:c + size] * win))
        for k in signal.find_peaks(mag, height=np.percentile(mag, 99))[0]:
            if 60 < freqs[k] < 2000:
                a, b, d = np.log(mag[k - 1:k + 2] + 1e-12)
                peaks.append((69 + 12 * np.log2((k + 0.5 * (a - d) / (a - 2 * b + d)) * SR / size / 440), mag[k]))
    note, weight = np.array(peaks).T
    weight = np.sqrt(weight)
    z = (weight * np.exp(2j * np.pi * note)).sum()
    tune, clear = np.angle(z) / (2 * np.pi), abs(z) / weight.sum()
    chroma = np.bincount(np.round(note - tune).astype(int) % 12, weight, 12)
    major = [0, 2, 4, 5, 7, 9, 11]
    root = max(range(12), key=lambda r: sum(chroma[(r + m) % 12] for m in major))
    scale = {(root + m) % 12 for m in major}
    share = sum(chroma[m] for m in scale) / chroma.sum()
    return tune, scale, share, clear

def transcribe(mono, step, steps, bass_sound=None, drum_sound=None):
    tune, scale, share, clear = tuning_and_scale(mono)
    print(f"tuning {tune * 100:+.0f} cents (clarity {clear:.2f}), scale {sorted(scale)} holds {share:.0%} of the sound", flush=True)
    hz = lambda m: 440 * 2 ** ((m + tune - 69) / 12)
    size = 8192
    win = np.hanning(size); freqs = np.fft.rfftfreq(size * 2, 1 / SR)
    midi = np.arange(28, 97)
    bins = [np.abs(freqs - hz(m)) < max(2.8, hz(m) * 0.018) for m in midi]
    def salience(sound):
        sal = np.zeros((steps, len(midi)))
        padded = np.concatenate([np.zeros(size // 2), sound, np.zeros(size)])
        for i in range(steps):
            c = int((i + 0.55) * step * SR)
            mag = np.abs(np.fft.rfft(padded[c:c + size] * win, size * 2))
            sal[i] = [mag[b].max() for b in bins]
        sal = np.sqrt(sal)
        # Loudness is judged by section (4 bars), so quiet parts keep their notes; silence stays silent.
        ref = np.array([np.percentile(sal[max(0, i - 32):i + 32], 97) for i in range(steps)])
        ref = np.maximum(ref, 0.25 * ref.max())
        # A note must be stronger than what the octave and twelfth below explain.
        clean = sal.copy()
        clean[:, 12:] -= 0.45 * sal[:, :-12]; clean[:, 19:] -= 0.25 * sal[:, :-19]
        clean[:, [m % 12 not in scale for m in midi]] *= 0.45 if share > 0.8 else 1.0
        return clean / ref[:, None], (ref / ref.max()) ** 0.6
    melody, bass_notes = salience(mono), salience(mono if bass_sound is None else bass_sound)
    def line(source, lo, hi, gate, stay):
        clean, section = source
        sel = (midi >= lo) & (midi <= hi); s = clean[:, sel]; notes = midi[sel]
        # Best path: prefers loud notes and few changes.
        cost = np.zeros_like(s); back = np.zeros(s.shape, int); cost[0] = s[0]
        for i in range(1, steps):
            j = cost[i - 1].argmax(); move = cost[i - 1, j] - stay
            keep = cost[i - 1] >= move
            back[i] = np.where(keep, np.arange(s.shape[1]), j); cost[i] = s[i] + np.where(keep, cost[i - 1], move)
        p = np.zeros(steps, int); p[-1] = cost[-1].argmax()
        for i in range(steps - 1, 0, -1): p[i - 1] = back[i, p[i]]
        lev = s[np.arange(steps), p]
        return np.where(lev > gate, notes[p], 0), np.clip(lev, 0, 1.3) * section
    bass, lead = line(bass_notes, 28, 47, 0.18, 0.25), line(melody, 64, 88, 0.16, 0.12)
    chord = np.zeros((steps, 3), int)
    sel = (midi >= 52) & (midi <= 69)
    for i in range(steps):
        b = i // 8 * 8; s = melody[0][b:b + 8][:, sel].mean(0); o = s.argsort()[::-1][:3]
        chord[i] = [midi[sel][k] if s[k] > 0.08 else 0 for k in sorted(o)]
    # Drums from the attacks in three bands.
    flux, fps = onsets(mono if drum_sound is None else drum_sound); fr = np.linspace(0, SR / 2, flux.shape[0])
    hits = []
    for lo, hi in ((30, 130), (900, 4000), (7000, 14000)):
        e = flux[(fr >= lo) & (fr < hi)].mean(0)
        v = np.array([e[max(0, int((i * step - 0.03) * fps)):int((i * step + 0.05) * fps) + 1].max(initial=0) for i in range(steps)])
        hits.append(v / (np.percentile(v, 92) + 1e-9))
    shift = lambda notes: np.where(notes > 0, notes + tune, 0.0)
    return (shift(bass[0]), bass[1]), (shift(lead[0]), lead[1]), shift(chord), hits

def pulse(phase, duty): return np.where(phase % 1 < duty, 1.0, -1.0)
def triangle(phase): return np.round((2 * np.abs(2 * (phase % 1) - 1) - 1) * 7.5) / 7.5  # 16 steps, like the NES

def voice(notes, levels, step, steps, wave, decay=0.0, vibrato=0.0, attack=None):
    n = int(steps * step * SR); y = np.zeros(n); i = 0
    while i < steps:
        if not notes[i]: i += 1; continue
        j = i + 1
        while j < steps and notes[j] == notes[i] and not (attack is not None and attack[j] > 0.9) and j - i < 16: j += 1
        a, b = int(i * step * SR), min(n, int(j * step * SR)); t = np.arange(b - a) / SR
        f = 440 * 2 ** ((notes[i] - 69) / 12) * (1 + vibrato * np.sin(2 * np.pi * 5.5 * t) * np.minimum(1, t / 0.25))
        env = np.minimum(1, t / 0.003) * np.minimum(1, (b - a - np.arange(b - a)) / (0.012 * SR))
        if decay: env = env * (0.35 + 0.65 * np.exp(-t / decay))
        y[a:b] += wave(np.cumsum(f) / SR, t) * env * (0.55 + 0.45 * levels[i])
        i = j
    return y

def arpeggio(chord, step, steps, wave, speed):
    n = int(steps * step * SR); y = np.zeros(n); tick = step / speed
    for k in range(int(n / SR / tick)):
        i = min(steps - 1, int(k * tick / step)); c = [m for m in chord[i] if m]
        if not c: continue
        a, b = int(k * tick * SR), min(n, int((k + 1) * tick * SR)); t = np.arange(b - a) / SR
        y[a:b] = wave(t * 440 * 2 ** ((c[k % len(c)] - 69) / 12), t) * np.minimum(1, (b - a - np.arange(b - a)) / 60)
    return y

def drums(hits, step, steps, kind):
    n = int(steps * step * SR); y = np.zeros(n + SR); rng = np.random.default_rng(2)
    t = np.arange(int(0.22 * SR)) / SR
    if kind == "chip":
        noise = np.repeat(np.sign(rng.standard_normal(len(t) // 5 + 1)), 5)[:len(t)]; hiss = np.sign(rng.standard_normal(len(t)))
        kick = np.sign(np.sin(2 * np.pi * np.cumsum(50 + 160 * np.exp(-t / 0.02)) / SR)) * np.exp(-t / 0.05) * 0.8
        snare = noise * np.exp(-t / 0.045) * 0.55; hat = hiss * np.exp(-t / 0.012) * 0.22
    else:
        white = rng.standard_normal(len(t))
        kick = np.sin(2 * np.pi * np.cumsum(48 + 130 * np.exp(-t / 0.025)) / SR) * np.exp(-t / 0.09)
        snare = (filt(white, "bandpass", [700, 6000]) * 0.6 + np.sin(2 * np.pi * 190 * t) * 0.4) * np.exp(-t / 0.06) * 0.7
        hat = filt(white, "highpass", 7000) * np.exp(-t / 0.02) * 0.3
    for i in range(steps):
        a = int(i * step * SR)
        for v, s in zip(hits, (kick, snare, hat)):
            if v[i] > 0.72: y[a:a + len(s)] += s * min(1.1, v[i])
    return wrap(y[:, None], n)[:, 0]

def chip(score, step, steps, kind):
    bass, lead, chord, hits = score; attack = np.maximum(hits[0], hits[1])
    if kind == "nes":
        b = voice(*bass, step, steps, lambda p, t: triangle(p), attack=hits[0])
        l = voice(*lead, step, steps, lambda p, t: pulse(p, 0.25), decay=0.35, vibrato=0.004)
        a = arpeggio(chord, step, steps, lambda p, t: pulse(p, 0.125), 3)
        d = drums(hits, step, steps, "chip")
        left = 0.9 * b + 0.5 * l + 0.2 * a + 0.5 * d; y = np.stack([left, left], 1)
        return filt(y, "lowpass", 12000)
    if kind == "gameboy":
        wavetable = np.array([0, 4, 8, 11, 13, 15, 15, 14, 12, 12, 13, 15, 14, 11, 6, 2]) / 7.5 - 1
        b = voice(*bass, step, steps, lambda p, t: wavetable[((p * 16) % 16).astype(int)], decay=0.5, attack=hits[0])
        l = voice(*lead, step, steps, lambda p, t: pulse(p, 0.5), decay=0.18)
        a = arpeggio(chord, step, steps, lambda p, t: pulse(p, 0.5), 2)
        d = drums(hits, step, steps, "chip")
        y = np.stack([0.9 * b + 0.5 * l + 0.28 * a + 0.35 * d, 0.9 * b + 0.5 * l + 0.10 * a + 0.35 * d], 1)
        return filt(filt(y, "highpass", 110), "lowpass", 7500)
    # 16-bit: FM voices, pads and soft drums in stereo
    fm = lambda ratio, depth, dec: (lambda p, t: np.sin(2 * np.pi * p + depth * np.exp(-t / dec) * np.sin(2 * np.pi * p * ratio)))
    b = voice(*bass, step, steps, fm(1, 2.2, 0.15), decay=0.5, attack=hits[0])
    l = voice(*lead, step, steps, fm(2, 1.6, 0.4), decay=0.6, vibrato=0.004)
    pads = [voice(chord[:, k], np.ones(steps) * 0.6, step, steps, fm(1.003, 0.9, 2.0)) for k in range(3)]
    d = drums(hits, step, steps, "soft")
    y = np.stack([0.9 * b + 0.5 * l + 0.22 * pads[0] + 0.16 * pads[1] + 0.06 * pads[2] + 0.55 * d,
                  0.9 * b + 0.5 * l + 0.06 * pads[0] + 0.16 * pads[1] + 0.22 * pads[2] + 0.55 * d], 1)
    return echo(filt(y, "lowpass", 13000), step * 3, 0.45, 0.35)

# ---- The ten ----

def build(x, step, steps, score):
    radio = lambda y: filt(np.tanh(2.2 * filt(y.mean(1)[:, None] * np.ones(2), "bandpass", [320, 3300], 3) / np.percentile(np.abs(y), 99)), "lowpass", 3600)
    return [
        ("slowed", "Slowed", "85% speed, lower pitch.", lambda: tape(x, 0.85)),
        ("slowed-reverb", "Slowed and reverb", "78% speed in a large hall.", lambda: reverb(tape(x, 0.78), 2.6, 0.55)),
        ("crushed-8-bit", "Crushed 8-bit", "The recording at 11 kHz and 5 bits, gritty.", lambda: crush(x, 11025, 5, 7000)),
        ("console-16-bit", "Warm 16-bit", "The recording like a 16-bit console cartridge: soft top, short echo.", lambda: echo(crush(x, 22050, 9, 8500), step * 3, 0.4, 0.28)),
        ("chip-nes", "8-bit chip", "Replayed on 8-bit console voices: two pulses, triangle, noise.", lambda: chip(score, step, steps, "nes")),
        ("chip-handheld", "Handheld chip", "Replayed on a handheld's voices: thinner and brighter.", lambda: chip(score, step, steps, "gameboy")),
        ("chip-fm", "16-bit FM chip", "Replayed on FM voices with pads, soft drums and echo.", lambda: chip(score, step, steps, "fm")),
        ("chip-nes-slowed", "Slowed 8-bit chip", "The 8-bit chip version at 75% speed with a little hall.", lambda: reverb(tape(chip(score, step, steps, "nes"), 0.75), 1.6, 0.35)),
        ("lofi", "Lo-fi tape", "90% speed, muffled, worn tape and vinyl crackle.", lambda: lofi(tape(x, 0.9))),
        ("soviet-radio", "Soviet radio", "From an old kitchen loudspeaker, with static.", lambda: radio(x) + crackle(len(x), 0.22)),
    ]

def lofi(y):
    y = wobble(filt(filt(y, "lowpass", 3200), "highpass", 60), 0.0012, 0.55)
    y = np.tanh(1.4 * y / np.percentile(np.abs(y), 99.5))
    return y + crackle(len(y), 0.28)

def loudness(x):
    out = subprocess.run(["ffmpeg", "-hide_banner", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-", "-af", "ebur128", "-f", "null", "-"],
                         input=x.astype(np.float32).tobytes(), capture_output=True).stderr.decode()
    return float(out.rsplit("I:", 1)[1].split("LUFS")[0])

def finish(y):
    y = filt(y - y.mean(0), "highpass", 30)
    n = int(0.004 * SR); r = np.linspace(0, 1, n)[:, None]  # no click at the loop point
    y[:n] *= r; y[-n:] *= r[::-1]
    for _ in range(2):
        y = y * 10 ** ((TARGET_LUFS - loudness(y)) / 20)
        y = np.where(np.abs(y) > 0.7, np.sign(y) * (0.7 + 0.2 * np.tanh((np.abs(y) - 0.7) / 0.2)), y)
    return y

def main(source, out, stems=None):
    x = load(source)
    bpm, beat, phase = timing(x.mean(1))
    cut, bars = loop_cut(x, beat, phase); steps = bars * 16; step = len(cut) / SR / steps
    print(f"tempo {bpm:.2f}, first beat {phase:.3f} s, {bars} bars, loop {len(cut)/SR:.2f} s")
    if stems:
        a, n = int(phase * SR), len(cut)
        fix = lambda y: np.vstack([y[a:a + n], np.zeros((max(0, n - len(y[a:a + n])), 2))])
        drum, low, other = (fix(load(str(stems / f"{k}.flac"))) for k in ("drums", "bass", "other"))
        x = drum + low + other
        score = transcribe(other.mean(1), step, steps, low.mean(1), drum.mean(1))
    else:
        x = cut; score = transcribe(x.mean(1), step, steps)
    out.mkdir(parents=True, exist_ok=True)
    for k, (name, title, _, make) in enumerate(build(x, step, steps, score), 1):
        y = finish(make()); assert np.isfinite(y).all() and np.abs(y).max() < 0.95
        path = out / f"{k:02d}-{name}.mp3"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-", "-c:a", "libmp3lame", "-b:a", "128k", str(path)],
                       input=y.astype(np.float32).tobytes(), check=True)
        print(f"{k:2d} {title:18s} {len(y)/SR:6.1f} s  {loudness(y):.1f} LUFS  peak {np.abs(y).max():.2f}  {path.stat().st_size/1e6:.1f} MB", flush=True)

if __name__ == "__main__":
    main(sys.argv[1], Path(sys.argv[2]), Path(sys.argv[3]) if len(sys.argv) > 3 else None)
