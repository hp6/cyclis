"""Turns a TrueType font into the letter sheet the game draws its text from.

Usage: python3 tools/make_font.py fonts/DaysOne-Regular.ttf fonts/days-one.font

The game has no content pipeline, so the letters are drawn here once, white on a
see-through sheet, and stored with their sizes, spacing and kerning.

File layout (little-endian):
  "CYFT", version (int32), sheet width, sheet height (int32), cap height in pixels (float)
  glyph count (int32), then per glyph: code (int32), advance (float),
      x, y, width, height on the sheet (int16 each), left, top offset (float)
      (offsets from the pen position on the baseline, in sheet pixels; top is negative above it)
  kerning pair count (int32), then per pair: left code, right code (int32), adjustment (float)
  the sheet's coverage, one byte per pixel, zlib-compressed, to the end of the file
Pixel (0..WHITE-1, 0..WHITE-1) of the sheet is fully covered, for drawing plain shapes.
"""
import struct
import sys
import zlib

from fontTools.ttLib import TTFont
from PIL import Image, ImageDraw, ImageFont

CAP = 80      # cap height on the sheet, in pixels: sharp up to that size on screen
PAD = 8       # space around each letter, so smaller copies (mipmaps) do not bleed into neighbours
WHITE = 8     # size of the covered block in the corner
CHARS = "".join(chr(c) for c in range(32, 96)) + "".join(chr(c) for c in range(0x410, 0x430)) + "Ё"


def main(src, dst):
    tt = TTFont(src)
    cap_units = tt["OS/2"].sCapHeight
    size = CAP * tt["head"].unitsPerEm / cap_units
    font = ImageFont.truetype(src, round(size))
    scale = round(size) / tt["head"].unitsPerEm
    cap = cap_units * scale
    cmap = tt.getBestCmap()

    glyphs = []
    for ch in CHARS:
        if ord(ch) not in cmap:
            print("missing", repr(ch))
            continue
        advance = tt["hmtx"][cmap[ord(ch)]][0] * scale
        box = font.getbbox(ch, anchor="ls")  # relative to the pen on the baseline
        if box[2] <= box[0] or box[3] <= box[1]:
            glyphs.append((ch, advance, None, 0, 0))
            continue
        w, h = box[2] - box[0], box[3] - box[1]
        image = Image.new("L", (w, h), 0)
        ImageDraw.Draw(image).text((-box[0], -box[1]), ch, font=font, fill=255, anchor="ls")
        ink = image.getbbox()  # the box above spans the whole advance; keep only the ink
        glyphs.append((ch, advance, image.crop(ink), box[0] + ink[0], box[1] + ink[1]))

    # Shelf packing into the smallest power-of-two sheet that fits (mipmaps need power-of-two on WebGL 1).
    def pack(width, height):
        x, y, shelf, places = WHITE + 2 * PAD, PAD, 0, {}
        for ch, _, image, _, _ in sorted(glyphs, key=lambda g: -(g[2].height if g[2] else 0)):
            if image is None:
                continue
            w, h = image.width + 2 * PAD, image.height + 2 * PAD
            if x + w > width:
                x, y, shelf = 0, y + shelf, 0
            if y + h > height:
                return None
            places[ch] = (x + PAD, y + PAD)
            x += w
            shelf = max(shelf, h)
        return places

    width = height = 256
    while (places := pack(width, height)) is None:
        if width == height:
            width *= 2
        else:
            height *= 2
    sheet = Image.new("L", (width, height), 0)
    sheet.paste(255, (0, 0, WHITE, WHITE))
    for ch, _, image, _, _ in glyphs:
        if image is not None:
            sheet.paste(image, places[ch])

    codes = {ord(g[0]) for g in glyphs}
    names = {cmap[c]: c for c in codes}
    pairs = []
    for table in tt["kern"].kernTables if "kern" in tt else []:
        for (a, b), value in table.kernTable.items():
            if a in names and b in names and value:
                pairs.append((names[a], names[b], value * scale))

    out = bytearray(b"CYFT")
    out += struct.pack("<iiif", 1, width, height, cap)
    out += struct.pack("<i", len(glyphs))
    for ch, advance, image, left, top in glyphs:
        x, y = places.get(ch, (0, 0))
        w, h = (image.width, image.height) if image else (0, 0)
        out += struct.pack("<if4hff", ord(ch), advance, x, y, w, h, left, top)
    out += struct.pack("<i", len(pairs))
    for a, b, value in sorted(pairs):
        out += struct.pack("<iif", a, b, value)
    out += zlib.compress(sheet.tobytes(), 9)
    with open(dst, "wb") as f:
        f.write(out)
    print(f"{len(glyphs)} letters, {len(pairs)} kerning pairs, sheet {width}x{height}, cap {cap:.1f} px, {len(out) // 1024} KB")


if __name__ == "__main__":
    main(*sys.argv[1:])
