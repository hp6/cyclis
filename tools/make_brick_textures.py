#!/usr/bin/env python3
"""Bakes brick textures: for each material an atlas of 7 colors (columns) x 4 variants (rows).

Usage: make_brick_textures.py out_folder [tile_size]     (needs numpy, scipy, Pillow)
The top edge of a tile faces the hub, so all bricks are lit from the hub.
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates

N = 256
# In the order of the piece kinds: I O T S Z L J.
COLORS = [(0x4d, 0xd0, 0xe1), (0xff, 0xd5, 0x4f), (0xba, 0x68, 0xc8), (0x81, 0xc7, 0x84), (0xe5, 0x5f, 0x5f), (0xff, 0x98, 0x43), (0x5c, 0x85, 0xf0)]
V, U = np.mgrid[0:N, 0:N] / (N - 1.0)
EDGE = np.minimum(np.minimum(U, 1 - U), np.minimum(V, 1 - V))

def step(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def noise(rng, scale, aspect=1.0):
    n = gaussian_filter(rng.standard_normal((N, N)), (scale, scale * aspect), mode="wrap")
    return n / (n.std() + 1e-9)

def fbm(rng, scale, octaves=4):
    return sum(noise(rng, scale / 2 ** k) / 2 ** k for k in range(octaves)) / 1.6

def mixc(a, b, t):
    t = np.asarray(t)[..., None] if np.ndim(t) else t
    return np.asarray(a) * (1 - t) + np.asarray(b) * t

def flat(c): return np.ones((N, N, 3)) * c
def luma(c): return float(np.dot(c, (0.3, 0.59, 0.11)))
def dark(c, k): return np.asarray(c) * k
def light(c, k): return 1 - (1 - np.asarray(c)) * (1 - k)
def round_box(r, inset=0.0):
    """Signed distance inside a rounded square: positive inside."""
    x = np.abs(U - 0.5) - (0.5 - inset - r); y = np.abs(V - 0.5) - (0.5 - inset - r)
    return r - (np.hypot(np.maximum(x, 0), np.maximum(y, 0)) + np.minimum(np.maximum(x, y), 0))

def lit(albedo, height, depth, spec=0.3, gloss=24, ambient=0.5, smooth=1.5):
    """Shades a height field with one light from the hub side."""
    h = gaussian_filter(height, smooth) * depth * N
    gy, gx = np.gradient(h)
    nz = 1 / np.sqrt(gx ** 2 + gy ** 2 + 1); nx, ny = -gx * nz, -gy * nz
    L = np.array([-0.35, -0.62, 0.70]); H = L + (0, 0, 1); H = H / np.linalg.norm(H)
    diffuse = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1) / 0.70
    shine = np.clip(nx * H[0] + ny * H[1] + nz * H[2], 0, 1) ** gloss
    return albedo * (ambient + (1 - ambient) * diffuse)[..., None] + (spec * shine)[..., None]

# Each material returns (rgb, alpha or None).

def clay(c, rng):
    courses = 3; row = np.floor(V * courses); x = U + 0.25 * (row % 2) + 0.12
    fx, fy = (x * 2) % 1, (V * courses) % 1
    j = np.minimum(np.minimum(fx, 1 - fx) / 2, np.minimum(fy, 1 - fy) / courses)
    brick = step(j + 0.006 * noise(rng, 3), 0.016, 0.04)
    ids = (np.floor(x * 2) * 7 + row * 13).astype(int) % 23; tone = rng.uniform(0.78, 1.12, 23)[ids]
    rough = fbm(rng, 9)
    albedo = flat(mixc(c, (0.62, 0.30, 0.22), 0.22)) * tone[..., None] * (1 + 0.10 * rough)[..., None]
    mortar = flat(mixc((0.72, 0.69, 0.64), c, 0.12)) * (1 + 0.06 * noise(rng, 1.5))[..., None]
    h = brick * (1 + 0.10 * rough + 0.05 * noise(rng, 1.3))
    return lit(mixc(mortar, albedo, brick), h, 0.035, 0.06, 8), None

def ceramic(c, rng):
    d = round_box(0.10, 0.015); h = np.sqrt(np.clip(step(d, 0, 0.14), 0, 1))
    rgb = lit(flat(c) * (0.92 + 0.10 * V)[..., None], h + 0.012 * noise(rng, 22), 0.07, 0.85, 70, 0.55, 3)
    crack = np.abs(fbm(rng, 18)); rgb = rgb * (1 - 0.10 * np.exp(-(crack / 0.02) ** 2))[..., None]
    gl = np.exp(-(((U - 0.33) / 0.2) ** 2 + ((V - 0.17) / 0.055) ** 2)); rgb = rgb + 0.6 * gl[..., None]
    return rgb, step(d, -0.005, 0.01)

def marble(c, rng):
    warp = fbm(rng, 26) * 0.16; a = rng.uniform(0, np.pi)
    vein = np.abs(np.sin((U * np.cos(a) + V * np.sin(a) + warp) * 9 + rng.uniform(0, 6)))
    vein2 = np.abs(np.sin((U * np.cos(a + 1) + V * np.sin(a + 1) + warp * 1.6) * 15))
    body = mixc(dark(c, 0.62), light(c, 0.22), step(fbm(rng, 22), -1.2, 1.2))
    rgb = mixc(body, light(c, 0.85), np.exp(-(vein / 0.10) ** 2) * 0.75 + np.exp(-(vein2 / 0.05) ** 2) * 0.3 * (1 - np.exp(-(vein / 0.10) ** 2)))
    return lit(rgb, step(EDGE, 0, 0.07), 0.05, 0.35, 40, 0.55), None

def wood(c, rng):
    cx, cy = rng.uniform(-0.6, 0.2), rng.uniform(-2, 3)
    r = np.hypot((U - cx) * 0.35, (V - cy) * 1.9) + 0.02 * fbm(rng, 30)
    rings = (r * 12) % 1; grain = noise(rng, 1.0, 26)
    base = mixc((0.63, 0.43, 0.26), c, 0.68)
    rgb = mixc(dark(base, 0.66), light(base, 0.10), step(rings, 0.0, 0.75)) * (1 + 0.07 * grain)[..., None]
    h = step(round_box(0.07, 0.01), 0, 0.09) + 0.018 * grain - 0.03 * (rings < 0.1)
    return lit(rgb, h, 0.06, 0.18, 18, 0.5), step(round_box(0.07, 0.01), -0.004, 0.008)

def metal(c, rng):
    streak = noise(rng, 0.6, 60)
    rgb = flat(mixc((0.62, 0.65, 0.70), c, 0.62)) * (0.92 + 0.07 * streak + 0.16 * np.exp(-((V - 0.36) / 0.10) ** 2) - 0.10 * np.exp(-((V - 0.72) / 0.2) ** 2))[..., None]
    h = step(EDGE, 0, 0.05)
    for x in (0.16, 0.84):
        for y in (0.16, 0.84):
            d = np.hypot(U - x, V - y); h = h + 0.8 * np.sqrt(np.clip(1 - (d / 0.06) ** 2, 0, 1)); rgb = rgb * (1 - 0.45 * np.exp(-((d - 0.068) / 0.012) ** 2))[..., None]
    return lit(rgb, h + 0.01 * streak, 0.05, 0.5, 30, 0.5), None

def glass(c, rng):
    d = round_box(0.08, 0.01); rim = np.exp(-(d / 0.05) ** 2); inner = np.exp(-((d - 0.14) / 0.02) ** 2)
    rgb = mixc(flat(c) * (0.55 + 0.5 * V)[..., None], (1, 1, 1), np.clip(0.75 * rim * (1.15 - V) + 0.35 * inner * V, 0, 1))
    beam = step(1 - np.abs((U + V * 0.8 - 0.62) / 0.11), 0, 0.4) + 0.6 * step(1 - np.abs((U + V * 0.8 - 0.88) / 0.04), 0, 0.5)
    rgb = mixc(rgb, (1, 1, 1), np.clip(0.30 * beam * step(d, 0.04, 0.07), 0, 1))
    alpha = np.clip(0.42 + 0.5 * rim + 0.25 * inner + 0.2 * beam + 0.15 * V, 0, 0.97) * step(d, -0.005, 0.01)
    return rgb, alpha

def ice(c, rng):
    pts = rng.uniform(-0.1, 1.1, (9, 2)); ds = np.sort(np.stack([np.hypot(U - x, V - y) for x, y in pts]), 0); near = np.argmin(np.stack([np.hypot(U - x, V - y) for x, y in pts]), 0)
    facet = rng.uniform(0.0, 1.0, 9)[near]; crack = np.exp(-((ds[1] - ds[0]) / 0.018) ** 2)
    rgb = mixc(mixc(c, (0.75, 0.9, 1.0), 0.28) * (0.72 + 0.28 * facet)[..., None], (1, 1, 1), np.clip(0.65 * crack + 0.5 * np.exp(-(EDGE / 0.03) ** 2) + 0.12 * step(fbm(rng, 10), 0.5, 1.6), 0, 1))
    return lit(rgb, step(EDGE, 0, 0.06) + 0.10 * facet, 0.05, 0.5, 40, 0.65), 0.86 + 0.12 * crack

def candy(c, rng):
    d = round_box(0.24, 0.02); h = np.sqrt(np.clip(step(d, 0, 0.34), 0, 1))
    glow = np.exp(-(((U - 0.5) / 0.36) ** 2 + ((V - 0.80) / 0.2) ** 2))
    rgb = lit(mixc(flat(c) * 0.94, light(c, 0.5), 0.75 * glow), h, 0.10, 0.4, 24, 0.62, 4)
    gl = step(round_box(0.24, 0.09), 0.0, 0.03) * step(0.36 - V, 0, 0.10) * (1 - V * 1.6); rgb = rgb + 0.6 * np.clip(gl, 0, 1)[..., None]
    return rgb, step(d, -0.005, 0.012)

def enamel(c, rng):
    d = round_box(0.09, 0.005); gold = np.array((0.93, 0.74, 0.32)); rim = 1 - step(d, 0.075, 0.09)
    ang = np.arctan2(U - 0.5, 0.5 - V); rad = np.hypot(U - 0.5, V - 0.5)
    k = (ang / (2 * np.pi) * 5) % 1; k = np.abs(k - 0.5) * 2  # 1 on a point, 0 in a valley
    edge = 0.27 * 0.40 / (0.40 + 0.60 * (1 - k))
    star = step(edge - rad, -0.004, 0.006); wire = np.clip(rim + star, 0, 1)
    guil = 0.06 * np.sin(rad * 130) + 0.05 * np.cos(ang * 24)
    body = mixc(dark(c, 0.62), c, step(rad, 0.6, 0.05)) * (1 + guil)[..., None]
    h = 0.8 * step(d, 0, 0.03) * rim + 0.6 * star + 0.25 * (1 - wire)
    rgb = lit(mixc(body, flat(gold), wire), h, 0.05, 0.75, 34, 0.55, 2)
    rgb = rgb + (0.22 * np.exp(-(((U - 0.4) / 0.3) ** 2 + ((V - 0.2) / 0.05) ** 2)) * (1 - wire))[..., None]
    return rgb, step(d, -0.004, 0.008)

def lacquer(c, rng):
    gold = np.array((0.95, 0.76, 0.30)); rgb = flat((0.07, 0.05, 0.06)); h = step(EDGE, 0, 0.06)
    def blob(x, y, rx, ry, rot, col, shade=True):
        nonlocal rgb
        a, b = (U - x) * np.cos(rot) + (V - y) * np.sin(rot), -(U - x) * np.sin(rot) + (V - y) * np.cos(rot)
        q = (a / rx) ** 2 + (b / ry) ** 2; m = step(1 - q, -0.06, 0.06)
        col = flat(col) * ((0.75 + 0.45 * np.clip(1 - q - 1.1 * b / ry * 0.4, 0, 1.2))[..., None] if shade else 1)
        rgb = mixc(rgb, col, m)
    t0 = rng.uniform(0, 6.28)
    for k in range(6):  # leaves
        t = t0 + k * np.pi / 3; blob(0.5 + 0.31 * np.cos(t), 0.5 + 0.31 * np.sin(t), 0.15, 0.052, t + 0.5, gold if k % 2 else mixc(gold, c, 0.75))
    for k in range(5):  # petals
        t = t0 + k * 2 * np.pi / 5; blob(0.5 + 0.125 * np.cos(t), 0.5 + 0.125 * np.sin(t), 0.125, 0.10, t, c)
    blob(0.5, 0.5, 0.06, 0.06, 0, gold)
    for k in range(5):
        t = t0 + k * 2 * np.pi / 5; blob(0.5 + 0.13 * np.cos(t), 0.5 + 0.13 * np.sin(t), 0.05, 0.010, t, light(c, 0.65), False)
    frame = np.exp(-((EDGE - 0.045) / 0.013) ** 2); rgb = mixc(rgb, c, frame)
    return lit(rgb, h, 0.05, 0.35, 40, 0.6) + (0.10 * np.exp(-(((U + V - 0.55) / 0.10) ** 2)))[..., None], None

def panel(c, rng):
    rough = fbm(rng, 8); base = mixc((0.60, 0.61, 0.64), c, 0.55)
    rgb = flat(base) * (1 + 0.05 * rough + 0.03 * noise(rng, 1))[..., None]; h = step(EDGE, 0.0, 0.035)
    rgb = rgb * (1 - 0.18 * step(noise(rng, 14, 0.2), 1.0, 2.2) * V)[..., None]  # rain marks
    for x in (0.28, 0.72):
        for y in (0.29, 0.73):
            fx, fy = np.abs(U - x), np.abs(V - y); hole = step(np.minimum(0.15 - fx, 0.145 - fy), 0, 0.012); pane = step(np.minimum(0.115 - fx, 0.11 - fy), 0, 0.01)
            on = rng.random() < 0.55; glassc = np.array((1.0, 0.84, 0.48)) if on else np.array((0.13, 0.17, 0.26))
            g = flat(glassc) * (0.85 + 0.3 * (1 - np.clip((V - y + 0.11) / 0.22, 0, 1)))[..., None]
            if on and rng.random() < 0.6: g = mixc(g, light(c, 0.2), step(np.abs(U - x), 0.05, 0.07) * 0.8)  # curtains
            rgb = mixc(rgb, flat((0.90, 0.90, 0.88)), hole); bars = np.maximum(step(0.012 - fx, 0, 0.004), 0); rgb = mixc(rgb, mixc(g, flat((0.9, 0.9, 0.88)), bars), pane); h = h - 0.6 * pane
    return lit(rgb, h, 0.03, 0.05, 10, 0.6), None

def neon(c, rng):
    d = round_box(0.14, 0.03); tube = np.abs(d - 0.11)
    core, glow = np.exp(-(tube / 0.018) ** 2), np.exp(-tube / 0.075)
    rgb = flat(np.array((0.045, 0.05, 0.10)) + 0.10 * np.asarray(c)) * (1 + 0.15 * ((U * 8 % 1 < 0.06) | (V * 8 % 1 < 0.06)))[..., None]
    return mixc(rgb + 0.75 * glow[..., None] * c, light(c, 0.75), core), step(d, -0.005, 0.01)

def pixel(c, rng):
    q = 8; x, y = np.minimum((U * q).astype(int), q - 1), np.minimum((V * q).astype(int), q - 1); k = np.ones((N, N))
    k[(x == 0) | (y == 0)] = 1.45; k[(x == q - 1) | (y == q - 1)] = 0.55; k[((x == 0) & (y == q - 1)) | ((x == q - 1) & (y == 0))] = 1.0
    body = (x > 0) & (y > 0) & (x < q - 1) & (y < q - 1); k[body & ((x + y) % 2 == 1) & (x + y > 8)] = 0.86
    shine = ((x == 2) & (y == 2)) | ((x == 3) & (y == 2)) | ((x == 2) & (y == 3))
    rgb = np.where(k[..., None] > 1, light(c, 0.45), np.asarray(c) * k[..., None]); rgb[shine] = (1, 1, 1)
    return rgb, None

# ---- Five looks close to the plain standard bricks ----

def std_bevel(c, rng):
    top, bottom = 1 - step(V, 0.07, 0.10), step(V, 0.90, 0.93)
    left, right = 1 - step(U, 0.07, 0.10), step(U, 0.90, 0.93)
    side = np.minimum(U, 1 - U) < np.minimum(V, 1 - V)
    rgb = flat(c) * 1.0
    rgb = mixc(rgb, light(c, 0.45), top * ~side); rgb = mixc(rgb, light(c, 0.22), left * side)
    rgb = mixc(rgb, dark(c, 0.62), bottom * ~side); rgb = mixc(rgb, dark(c, 0.76), right * side)
    return rgb, None

def std_gradient(c, rng):
    rgb = mixc(flat(light(c, 0.22)), dark(c, 0.70), V ** 1.2)
    line = np.exp(-((EDGE - 0.07) / 0.016) ** 2)
    return mixc(rgb, light(c, 0.6), 0.55 * line * (1.1 - 0.6 * V)), None

def std_round(c, rng):
    d = round_box(0.16, 0.025)
    rgb = flat(c) * (1.04 - 0.10 * V)[..., None]
    rgb = mixc(rgb, dark(c, 0.70), 0.9 * step(V, 0.80, 0.86) * (1 - step(round_box(0.16, 0.025) - (V > 0.5) * 0.09, 0, 0.012)))
    rgb = mixc(rgb, light(c, 0.4), 0.8 * np.exp(-((d - 0.03) / 0.016) ** 2) * (1 - step(V, 0.25, 0.5)))
    return rgb, step(d, -0.005, 0.01)

def std_framed(c, rng):
    rgb = flat(dark(c, 0.58)); inner = step(EDGE, 0.085, 0.10); core = step(EDGE, 0.26, 0.275)
    rgb = mixc(rgb, c, inner); rgb = mixc(rgb, light(c, 0.30), core)
    return mixc(rgb, dark(c, 0.42), 1 - step(EDGE, 0.0, 0.03)), None

def std_facets(c, rng):
    a, b = U - 0.5, V - 0.5; vertical = np.abs(b) > np.abs(a)
    face = np.where(vertical, np.where(b < 0, 0, 2), np.where(a < 0, 1, 3)); shades = [light(c, 0.40), light(c, 0.14), dark(c, 0.64), dark(c, 0.80)]
    rgb = np.stack([np.choose(face, [x[i] for x in shades]) for i in range(3)], -1)
    return mixc(rgb, c, step(EDGE, 0.235, 0.25)), None

# ---- Five wood looks ----

def grain_board(c, rng, tint, rows=1.0):
    cx, cy = rng.uniform(-1.2, 0.2), rng.uniform(-2, 3)
    r = np.hypot((U - cx) * 0.28, (V * rows - cy) * 1.5) + 0.02 * fbm(rng, 34)
    rings = (r * 10) % 1; grain = noise(rng, 0.9, 30)
    base = mixc((0.62, 0.43, 0.27), c, tint)
    return mixc(dark(base, 0.70), light(base, 0.12), step(rings, 0, 0.8)) * (1 + 0.06 * grain)[..., None], grain, rings

def wood_stained(c, rng):  # stained and oiled, the grain shows most
    rgb, grain, rings = grain_board(c, rng, 0.58)
    h = step(EDGE, 0, 0.05) + 0.02 * grain - 0.06 * (rings < 0.08)
    for _ in range(int(rng.integers(0, 2))):  # a knot
        x, y = rng.uniform(0.25, 0.75, 2); d = np.hypot((U - x) / 1.5, V - y); rgb = mixc(rgb, rgb * 0.45, np.exp(-(d / 0.05) ** 2)); rgb = rgb * (1 - 0.18 * np.exp(-((d - 0.09) / 0.02) ** 2))[..., None]
    return lit(rgb, h, 0.06, 0.15, 16, 0.5), None

def wood_toy(c, rng):  # a smooth painted toy block
    d = round_box(0.16, 0.02); grain = noise(rng, 1.0, 28)
    rgb = flat(mixc((0.80, 0.62, 0.42), c, 0.88)) * (1 + 0.025 * grain)[..., None]
    worn = step(np.exp(-((d - 0.03) / 0.03) ** 2) * (0.75 + 0.35 * fbm(rng, 12)), 0.62, 0.95); rgb = mixc(rgb, np.array((0.80, 0.62, 0.42)), 0.75 * worn)
    return lit(rgb, np.sqrt(np.clip(step(d, 0, 0.16), 0, 1)) + 0.006 * grain, 0.07, 0.5, 40, 0.55, 2.5), step(d, -0.005, 0.01)

def wood_planks(c, rng):
    rows = 3; row = np.minimum((V * rows).astype(int), rows - 1); fy = V * rows - row
    rgb = np.zeros((N, N, 3)); h = np.zeros((N, N))
    for k in range(rows):
        board, grain, _ = grain_board(c, rng, 0.62, 1.0 + k); m = row == k
        rgb[m] = (board * rng.uniform(0.84, 1.1))[m]; h[m] = (0.02 * grain)[m]
    edge = np.minimum(fy, 1 - fy) / rows; h = h + step(np.minimum(edge, np.minimum(U, 1 - U)), 0, 0.028); rgb = rgb * (0.35 + 0.65 * step(edge, 0.0, 0.014))[..., None]
    for k in range(rows):
        for x in (0.1, 0.9):
            d = np.hypot(U - x, V - (k + 0.5) / rows); rgb = mixc(rgb, (0.30, 0.30, 0.33), step(0.026 - d, 0, 0.008)); h = h + 0.25 * np.sqrt(np.clip(1 - (d / 0.026) ** 2, 0, 1))
    return lit(rgb, h, 0.05, 0.12, 14, 0.5), None

def wood_end(c, rng):  # the cut end of a beam: year rings and drying cracks
    x, y = rng.uniform(0.40, 0.60, 2); ang = np.arctan2(V - y, U - x); r = np.hypot(U - x, V - y) * (1 + 0.04 * np.sin(ang * 3 + rng.uniform(0, 6)) + 0.03 * fbm(rng, 30))
    rings = (r * 15) % 1; base = mixc((0.74, 0.56, 0.36), c, 0.60)
    rgb = mixc(light(base, 0.14), dark(base, 0.66), step(rings, 0.35, 0.95)) * (1 + 0.04 * noise(rng, 1.2))[..., None]
    rgb = mixc(rgb, dark(base, 0.5), 0.6 * np.exp(-(r / 0.04) ** 2)); h = step(EDGE, 0, 0.055)
    for _ in range(3):
        a = rng.uniform(-np.pi, np.pi); off = np.abs(np.angle(np.exp(1j * (ang - a)))) * r; crack = np.exp(-(off / (0.003 + 0.014 * r)) ** 2) * step(r, 0.06, 0.12); rgb = rgb * (1 - 0.6 * crack)[..., None]; h = h - 0.3 * crack
    return lit(rgb, h, 0.05, 0.10, 14, 0.52), None

def wood_carved(c, rng):  # folk carving: a frame around a six-petal rosette
    rgb, grain, _ = grain_board(c, rng, 0.66); a, b = U - 0.5, V - 0.5; rad = np.hypot(a, b)
    h = step(EDGE, 0, 0.04) - 0.7 * np.exp(-((EDGE - 0.10) / 0.018) ** 2) + 0.012 * grain; cut = np.zeros((N, N))
    for k in range(6):
        t = k * np.pi / 3 + np.pi / 6; u = a * np.cos(t) + b * np.sin(t); v = -a * np.sin(t) + b * np.cos(t)
        lens = 1 - np.abs(v) / (0.075 * np.sqrt(np.clip(1 - ((u - 0.145) / 0.145) ** 2, 1e-4, 1))); cut = np.maximum(cut, np.clip(lens, 0, 1) * ((u > 0) & (u < 0.29)))
    ring = np.exp(-((rad - 0.325) / 0.014) ** 2); h = h - 1.3 * cut - 0.6 * ring
    rgb = rgb * (1 - 0.34 * cut - 0.25 * ring)[..., None]
    return lit(rgb, h, 0.06, 0.14, 16, 0.48, 1.2), None

MATERIALS = [("clay", clay), ("ceramic", ceramic), ("marble", marble), ("wood", wood), ("metal", metal), ("glass", glass), ("ice", ice),
             ("candy", candy), ("enamel", enamel), ("lacquer", lacquer), ("panel", panel), ("neon", neon), ("pixel", pixel),
             ("std-bevel", std_bevel), ("std-gradient", std_gradient), ("std-round", std_round), ("std-framed", std_framed), ("std-facets", std_facets),
             ("wood-stained", wood_stained), ("wood-toy", wood_toy), ("wood-planks", wood_planks), ("wood-end", wood_end), ("wood-carved", wood_carved)]

def bake(make, tile, variants=4):
    atlas = np.zeros((variants * tile, 7 * tile, 4), np.uint8)
    for v in range(variants):
        for i, c in enumerate(COLORS):
            rgb, a = make(np.array(c) / 255.0, np.random.default_rng(100 * v + i + 1))
            a = np.ones((N, N)) if a is None else np.clip(a, 0, 1)
            img = np.dstack([np.clip(rgb, 0, 1), a]); img[..., :3] *= img[..., 3:]  # premultiplied while scaling
            small = np.dstack([np.asarray(Image.fromarray(img[..., k].astype(np.float32)).resize((tile, tile), Image.BOX)) for k in range(4)])
            small[..., :3] /= np.maximum(small[..., 3:], 1e-4)
            atlas[v * tile:(v + 1) * tile, i * tile:(i + 1) * tile] = np.round(np.clip(small, 0, 1) * 255)
    return Image.fromarray(atlas, "RGBA")

if __name__ == "__main__":
    out = Path(sys.argv[1]); out.mkdir(parents=True, exist_ok=True); tile = int(sys.argv[2]) if len(sys.argv) > 2 else 64
    for name, make in MATERIALS:
        bake(make, tile).save(out / f"{name}.png", optimize=True)
        print(name, (out / f"{name}.png").stat().st_size // 1024, "KB")
