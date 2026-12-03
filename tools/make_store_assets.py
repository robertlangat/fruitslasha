#!/usr/bin/env python3
"""Creates Google Play listing graphics from the game's own generated art.

Outputs (store/):
  icon-512.png          512x512 high-res icon (full-bleed square; Play applies its own mask)
  feature-graphic.png   1024x500 feature graphic (no transparency)
Usage: python3 tools/make_store_assets.py   (run generate_assets.py first)
"""
import math
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "Assets", "Resources", "Art")
OUT = os.path.join(ROOT, "store")

MANGO = (255, 138, 31)
MAGENTA = (255, 61, 127)
INK = (22, 14, 34)


def gradient(w, h, top, bottom):
    t = np.linspace(0, 1, h)[:, None, None]
    arr = np.array(top)[None, None, :] * (1 - t) + np.array(bottom)[None, None, :] * t
    arr = np.repeat(arr, w, axis=1)
    return Image.fromarray(arr.astype(np.uint8), "RGB")


def make_icon():
    icon = Image.open(os.path.join(ART, "icon.png")).convert("RGBA")
    bg = gradient(icon.width, icon.height, MANGO, MAGENTA).convert("RGBA")
    bg.alpha_composite(icon)
    bg.convert("RGB").resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "icon-512.png"))


def fruit(draw, cx, cy, r, skin, flesh, cut=False):
    draw.ellipse((cx - r - 6, cy - r - 6, cx + r + 6, cy + r + 6), fill=INK)
    draw.ellipse((cx - r, cy - r, cx + r, cy + r), fill=skin)
    if cut:
        draw.ellipse((cx - r * 0.8, cy - r * 0.8, cx + r * 0.8, cy + r * 0.8), fill=flesh)
        for k in range(8):
            a = k / 8 * 2 * math.pi
            draw.line([(cx, cy), (cx + math.cos(a) * r * 0.75, cy + math.sin(a) * r * 0.75)], fill=(255, 240, 210), width=4)
    else:
        draw.ellipse((cx - r * 0.55, cy - r * 0.7, cx - r * 0.1, cy - r * 0.35), fill=(255, 255, 255, 90))


def make_feature():
    w, h = 1024, 500
    bg = Image.open(os.path.join(ART, "bg_menu.png")).convert("RGB")
    scale = w / bg.width
    bg = bg.resize((w, int(bg.height * scale)), Image.LANCZOS)
    top = (bg.height - h) // 2
    img = bg.crop((0, top, w, top + h)).convert("RGBA")

    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    fruit(d, 120, 380, 70, (40, 120, 45), (240, 52, 66), cut=True)
    fruit(d, 905, 120, 58, (255, 140, 20), (255, 175, 50), cut=True)
    fruit(d, 940, 360, 46, (214, 28, 36), (255, 246, 210))
    fruit(d, 80, 110, 40, (255, 228, 40), (255, 240, 120))
    # bomb
    d.ellipse((790, 300, 870, 380), fill=(30, 28, 36))
    d.ellipse((780, 290, 880, 390), outline=(255, 50, 40), width=5)
    d.line([(845, 305), (860, 275)], fill=(220, 190, 140), width=6)
    d.ellipse((852, 262, 872, 282), fill=(255, 210, 80))
    # slash streak
    d.line([(60, 470), (980, 40)], fill=(255, 255, 255, 120), width=10)
    layer = layer.filter(ImageFilter.GaussianBlur(0.6))
    img.alpha_composite(layer)

    logo = Image.open(os.path.join(ART, "logo.png")).convert("RGBA")
    lw = 640
    logo = logo.resize((lw, lw // 2), Image.LANCZOS)
    img.alpha_composite(logo, ((w - lw) // 2, (h - lw // 2) // 2))
    img.convert("RGB").save(os.path.join(OUT, "feature-graphic.png"))


def main():
    os.makedirs(OUT, exist_ok=True)
    make_icon()
    make_feature()
    print("Store graphics written to", OUT)


if __name__ == "__main__":
    main()
