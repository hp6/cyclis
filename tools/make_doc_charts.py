#!/usr/bin/env python3
"""Makes the charts in docs/design-decisions.md, each as a light and a dark SVG in docs/charts.

Usage: make_doc_charts.py [survival.csv]
survival.csv is the output of `dotnet run --project tools/DifficultySim -c Release -- 96 300` (approximately 5 minutes).
Without it, the script uses docs/charts/survival.csv.
Needs numpy, matplotlib and ffmpeg. Colors: the validated categorical palette, light and dark steps.
"""
import math
import struct
import subprocess
import sys
from pathlib import Path

import numpy as np
import logging
import matplotlib
matplotlib.use("svg")
logging.getLogger("matplotlib.font_manager").setLevel(logging.ERROR)  # the viewer picks the font; metrics come from DejaVu Sans
import matplotlib.pyplot as plt

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / "docs" / "charts"
SLOTS, RINGS = 48, 12                      # Tuning.Board
V0, LIMIT = 1.85, 14.0                     # Tuning.FallSpeed, Tuning.FallSpeedLimit

THEMES = {
    "light": dict(surface="#fcfcfb", text="#0b0b0b", muted="#52514e", grid="#e6e5e1",
                  series=["#2a78d6", "#eb6834", "#1baf7a", "#eda100"]),
    "dark": dict(surface="#1a1a19", text="#f0efec", muted="#c3c2b7", grid="#333331",
                 series=["#3987e5", "#d95926", "#199e70", "#c98500"]),
}


def figure(t, height=3.6, rows=1):
    plt.rcParams.update({"font.family": ["Inter", "Helvetica", "Arial", "DejaVu Sans", "sans-serif"], "svg.fonttype": "none",
                         "font.size": 10})
    fig, axes = plt.subplots(rows, 1, figsize=(7.2, height), sharex=True, squeeze=False)
    fig.patch.set_facecolor(t["surface"])
    for ax in axes[:, 0]:
        ax.set_facecolor(t["surface"])
        ax.grid(True, axis="y", color=t["grid"], linewidth=0.8)
        ax.set_axisbelow(True)
        for side in ("top", "right", "left"):
            ax.spines[side].set_visible(False)
        ax.spines["bottom"].set_color(t["muted"])
        ax.tick_params(colors=t["muted"], length=0, labelsize=9)
    return fig, axes[:, 0]


def title(fig, t, text, sub):
    fig.text(0.012, 0.975, text, color=t["text"], fontsize=12, fontweight="bold", va="top")
    fig.text(0.012, 0.905, sub, color=t["muted"], fontsize=9.5, va="top")


def legend(ax, t, **kw):
    leg = ax.legend(frameon=False, fontsize=9, labelcolor=t["text"], handlelength=1.6, **kw)
    return leg


def save(fig, name, theme):
    OUT.mkdir(parents=True, exist_ok=True)
    fig.savefig(OUT / f"{name}-{theme}.svg", facecolor=fig.get_facecolor(), metadata={"Date": None})
    plt.close(fig)


# ---- 1. Cell shape: plain polar grid against log-polar ----
def cell_shape(theme):
    t = THEMES[theme]
    a = 2 * math.pi / SLOTS
    hub = math.exp(-RINGS * a)
    rings = np.arange(RINGS)
    depth = (1 - hub) / RINGS
    plain = [(2 * math.pi * (1 - (i + 0.5) * depth) / SLOTS) / depth for i in rings]
    logp = [(2 * math.pi * math.exp(-(i + 0.5) * a) / SLOTS) / (math.exp(-i * a) - math.exp(-(i + 1) * a)) for i in rings]
    fig, (ax,) = figure(t)
    fig.subplots_adjust(left=0.08, right=0.80, top=0.78, bottom=0.15)
    title(fig, t, "Cell shape, from the wall to the hub", "Width ÷ depth of one cell. 1 is a square. Board of 48 slots × 12 rings.")
    for ys, color, name in ((logp, t["series"][0], "Log-polar grid"), (plain, t["series"][1], "Plain polar grid")):
        ax.plot(rings, ys, color=color, linewidth=2, marker="o", markersize=5, markeredgecolor=t["surface"], markeredgewidth=1.5, label=name)
        ax.annotate(name, (rings[-1], ys[-1]), xytext=(10, 0), textcoords="offset points", color=t["text"], fontsize=9, va="center")
    ax.set_xticks(rings, [str(i) for i in rings])
    ax.set_xlabel("Ring (0 = at the wall, 11 = at the hub)", color=t["muted"], fontsize=9)
    ax.set_ylim(0, 2.6)
    ax.set_xlim(-0.4, RINGS - 0.6)
    legend(ax, t, loc="upper right", bbox_to_anchor=(1.3, 1.02))
    ax.annotate(f"wall: {plain[0]:.1f}", (0, plain[0]), xytext=(6, 8), textcoords="offset points", color=t["muted"], fontsize=8.5)
    save(fig, "cell-shape", theme)


# ---- 2. Survival against fall speed (the human limit) ----
def survival(theme, csv):
    t = THEMES[theme]
    rows = [l.split(",") for l in csv.read_text().strip().splitlines()[1:]]
    show = [("top10", "Top 10%, plans ahead"), ("top10 late decision", "Top 10%, decides late"),
            ("average", "Average, plans ahead"), ("average late decision", "Average, decides late")]
    fig, (ax,) = figure(t, height=3.8)
    fig.subplots_adjust(left=0.08, right=0.76, top=0.79, bottom=0.14)
    title(fig, t, "Games completed at each fixed fall speed", "Simulated players, 96 games of 300 pieces at each speed.")
    for k, (key, name) in enumerate(show):
        pts = [(float(r[1]), float(r[2]) * 100) for r in rows if r[0] == key and float(r[1]) <= 25]
        xs, ys = zip(*pts)
        ax.plot(xs, ys, color=t["series"][k], linewidth=2, marker="o", markersize=4, markeredgecolor=t["surface"], markeredgewidth=1, label=name)
    legend(ax, t, loc="upper left", bbox_to_anchor=(1.0, 1.0))
    ax.axvline(LIMIT, color=t["muted"], linewidth=1, linestyle=(0, (4, 3)))
    ax.annotate("Limit in the game: 14", (LIMIT, 104), xytext=(4, 0), textcoords="offset points", color=t["muted"], fontsize=8.5, va="center")
    ax.set_ylim(0, 108)
    ax.set_yticks([0, 25, 50, 75, 100], ["0%", "25%", "50%", "75%", "100%"])
    ax.set_xlabel("Fall speed (rings each second)", color=t["muted"], fontsize=9)
    save(fig, "survival", theme)


# ---- 3. The difficulty curve and its gentleness value ----
def curve(theme):
    t = THEMES[theme]
    n = np.arange(0, 81)
    fig, (ax,) = figure(t)
    fig.subplots_adjust(left=0.08, right=0.82, top=0.78, bottom=0.15)
    title(fig, t, "Fall speed after each ring", "speed = 14 · (1.85 / 14) ^ e^(−rings / value). The game uses 16.")
    for k, tau in enumerate((16, 12, 20)):
        v = LIMIT * (V0 / LIMIT) ** np.exp(-n / tau)
        ax.plot(n, v, color=t["series"][k], linewidth=2.6 if tau == 16 else 2, label=f"Value {tau}")
        name = f"Value {tau}" + (" (selected)" if tau == 16 else "")
        ax.annotate(name, (n[-1], v[-1]), xytext=(8, {16: 0, 12: 10, 20: -10}[tau]), textcoords="offset points",
                    color=t["text"], fontsize=9, va="center")
    legend(ax, t, loc="lower right")
    ax.axhline(LIMIT, color=t["muted"], linewidth=1, linestyle=(0, (4, 3)))
    ax.annotate("Limit: 14", (0, LIMIT), xytext=(0, 6), textcoords="offset points", color=t["muted"], fontsize=8.5)
    ax.set_ylim(0, 15.5)
    ax.set_xlim(0, 80)
    ax.set_xlabel("Rings removed", color=t["muted"], fontsize=9)
    ax.set_ylabel("Rings each second", color=t["muted"], fontsize=9)
    save(fig, "difficulty-curve", theme)


# ---- 4. Music loudness, and the glow level after each band is compared with its own 12 s window ----
def music(theme):
    t = THEMES[theme]
    raw = subprocess.run(["ffmpeg", "-v", "quiet", "-i", str(ROOT / "music/game/music.mp3"), "-ac", "1", "-ar", "22050",
                          "-f", "s16le", "-"], capture_output=True, check=True).stdout
    x = np.frombuffer(raw, dtype=np.int16).astype(float) / 32768
    sr, h = 22050, 22050 // 2
    db = [20 * math.log10(math.sqrt((x[i:i + h] ** 2).mean()) + 1e-9) for i in range(0, len(x) - h, h)]
    td = np.arange(len(db)) * 0.5
    d = (ROOT / "music/game/music.levels").read_bytes()
    bands, fps, frames = struct.unpack("<iii", d[4:16])
    lv = np.frombuffer(d[16:16 + bands * frames], dtype=np.uint8).reshape(frames, bands).mean(1) / 255
    step = fps // 2  # the mean of each half second
    lv = lv[: len(lv) // step * step].reshape(-1, step).mean(1)
    tl = np.arange(len(lv)) * 0.5
    fig, (a1, a2) = figure(t, height=4.4, rows=2)
    fig.subplots_adjust(left=0.09, right=0.97, top=0.82, bottom=0.11, hspace=0.45)
    title(fig, t, "The music, and the light that follows it", "Top: loudness of the track. Bottom: mean light level of the 16 bands.")
    a1.plot(td, db, color=t["series"][0], linewidth=1.6)
    a1.set_ylabel("dBFS", color=t["muted"], fontsize=9)
    a1.set_ylim(-32, -12)
    a1.axvspan(0, 21.5, color=t["grid"], alpha=0.6, linewidth=0)
    a1.annotate("Quiet start", (10.7, -14.5), color=t["muted"], fontsize=8.5, ha="center")
    a2.plot(tl, lv, color=t["series"][0], linewidth=1.6)
    a2.set_ylim(0, 1)
    a2.set_yticks([0, 0.5, 1], ["0", "0.5", "1"])
    a2.set_ylabel("Light", color=t["muted"], fontsize=9)
    a2.axvspan(0, 21.5, color=t["grid"], alpha=0.6, linewidth=0)
    a2.set_xlabel("Time in the loop (seconds)", color=t["muted"], fontsize=9)
    a2.set_xlim(0, td[-1])
    save(fig, "music-light", theme)


if __name__ == "__main__":
    csv = Path(sys.argv[1]) if len(sys.argv) > 1 else OUT / "survival.csv"
    for theme in THEMES:
        cell_shape(theme)
        survival(theme, csv)
        curve(theme)
        music(theme)
    print("charts in", OUT)
