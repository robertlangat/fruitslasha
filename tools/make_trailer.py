#!/usr/bin/env python3
"""Renders the FruitSlasha promo trailer (motion graphics) from the game's own art and audio.

Usage: python3 tools/make_trailer.py [landscape|portrait]
Output: store/FruitSlasha-trailer-<orientation>.mp4
Needs numpy, Pillow and ffmpeg.
"""
import math
import os
import random
import subprocess
import sys
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "Assets", "Resources", "Art")
AUDIO = os.path.join(ROOT, "Assets", "Resources", "Audio")
FONT = os.path.join(ROOT, "Assets", "Resources", "Fonts", "ArchivoBlack-Regular.ttf")
BODY_FONT = os.path.join(ROOT, "Assets", "Resources", "Fonts", "Montserrat.ttf")
OUT = os.path.join(ROOT, "store")
WORK = "/tmp/fs_trailer"
FPS = 30

CREAM = (255, 244, 224)
LIME = (182, 242, 74)
MANGO = (255, 138, 31)
MAGENTA = (255, 61, 127)
GOLD = (255, 214, 64)
DANGER = (255, 64, 51)
INK = (22, 14, 34)

ORIENT = sys.argv[1] if len(sys.argv) > 1 else "landscape"
W, H = (1920, 1080) if ORIENT == "landscape" else (1080, 1920)
S = min(W, H) / 1080.0  # size unit
random.seed(3)

# ----------------------------------------------------------------- helpers

def font(size, body=False):
    return ImageFont.truetype(BODY_FONT if body else FONT, int(size))


def cover(img, w, h):
    sc = max(w / img.width, h / img.height)
    img = img.resize((int(img.width * sc + 1), int(img.height * sc + 1)), Image.LANCZOS)
    x, y = (img.width - w) // 2, (img.height - h) // 2
    return img.crop((x, y, x + w, y + h))


def ease_out_back(t):
    t = max(0.0, min(1.0, t))
    c1, c3 = 1.70158, 2.70158
    return 1 + c3 * (t - 1) ** 3 + c1 * (t - 1) ** 2


def ease_out(t):
    t = max(0.0, min(1.0, t))
    return 1 - (1 - t) ** 3


def clamp01(t):
    return max(0.0, min(1.0, t))


def text_img(txt, size, fill, stroke=None, body=False):
    stroke = int(size * 0.09) if stroke is None else stroke
    f = font(size, body)
    tmp = Image.new("RGBA", (10, 10))
    bb = ImageDraw.Draw(tmp).textbbox((0, 0), txt, font=f, stroke_width=stroke)
    w, h = bb[2] - bb[0] + 20, bb[3] - bb[1] + 20
    im = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.text((10 - bb[0] + 6, 10 - bb[1] + 8), txt, font=f, fill=(0, 0, 0, 120), stroke_width=stroke, stroke_fill=(0, 0, 0, 120))
    d.text((10 - bb[0], 10 - bb[1]), txt, font=f, fill=fill, stroke_width=stroke, stroke_fill=INK)
    return im


def paste_center(frame, im, cx, cy, scale=1.0, alpha=1.0, angle=0.0):
    if scale <= 0.01 or alpha <= 0.01:
        return
    if scale != 1.0:
        im = im.resize((max(1, int(im.width * scale)), max(1, int(im.height * scale))), Image.BILINEAR)
    if angle:
        im = im.rotate(angle, resample=Image.BICUBIC, expand=True)
    if alpha < 1.0:
        a = im.getchannel("A").point(lambda v: int(v * alpha))
        im = im.copy()
        im.putalpha(a)
    frame.alpha_composite(im, (int(cx - im.width / 2), int(cy - im.height / 2)))


# ----------------------------------------------------------------- sprites (drawn 2x then downsampled)

FRUITS = {
    "orange": dict(skin=(255, 140, 20), skin2=(225, 105, 10), flesh=(255, 175, 50), pith=(255, 236, 196), r=1.0, pat="dots", cut="seg"),
    "watermelon": dict(skin=(32, 112, 42), skin2=(120, 195, 80), flesh=(240, 52, 66), pith=(235, 248, 205), r=1.35, pat="stripes", cut="seeds"),
    "pineapple": dict(skin=(222, 156, 40), skin2=(120, 80, 22), flesh=(255, 225, 80), pith=(240, 190, 60), r=1.1, pat="diamond", cut="ring", crown=True),
    "apple": dict(skin=(214, 28, 36), skin2=(245, 110, 60), flesh=(255, 246, 210), pith=(255, 250, 225), r=0.95, pat="shine", cut="core", stem=True),
    "kiwi": dict(skin=(130, 92, 52), skin2=(100, 70, 38), flesh=(140, 205, 50), pith=(240, 248, 210), r=0.85, pat="fuzz", cut="seedring"),
    "lemon": dict(skin=(255, 228, 40), skin2=(240, 200, 25), flesh=(255, 240, 120), pith=(255, 250, 220), r=0.9, pat="dots", cut="seg"),
    "coconut": dict(skin=(110, 68, 34), skin2=(70, 42, 20), flesh=(250, 248, 240), pith=(120, 78, 40), r=1.0, pat="fuzz", cut="plain"),
    "mango": dict(skin=(245, 120, 35), skin2=(110, 185, 50), flesh=(255, 185, 25), pith=(255, 205, 80), r=1.0, pat="grad", cut="plain"),
}
BASE_R = 84 * S


def _fruit_skin(name, r):
    p = FRUITS[name]
    k = 2
    R = int(r * k)
    sz = R * 2 + 24 * k
    im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    c = sz // 2
    d.ellipse((c - R - 6 * k, c - R - 6 * k, c + R + 6 * k, c + R + 6 * k), fill=INK)
    d.ellipse((c - R, c - R, c + R, c + R), fill=p["skin"])
    rng = random.Random(name)
    if p["pat"] == "stripes":
        for i in range(-5, 6):
            x = c + i * R * 0.36
            d.line([(x, c - R), (x + R * 0.15, c), (x, c + R)], fill=p["skin2"], width=int(R * 0.14))
    elif p["pat"] == "diamond":
        for i in range(-6, 7):
            d.line([(c + i * R * 0.3 - R, c - R), (c + i * R * 0.3 + R, c + R)], fill=p["skin2"], width=max(2, int(R * 0.05)))
            d.line([(c + i * R * 0.3 + R, c - R), (c + i * R * 0.3 - R, c + R)], fill=p["skin2"], width=max(2, int(R * 0.05)))
    elif p["pat"] in ("dots", "fuzz"):
        for _ in range(140 if p["pat"] == "fuzz" else 70):
            a, rr = rng.uniform(0, 6.283), R * math.sqrt(rng.random())
            x, y = c + math.cos(a) * rr, c + math.sin(a) * rr
            s = R * (0.03 if p["pat"] == "dots" else 0.02)
            d.ellipse((x - s, y - s, x + s, y + s), fill=p["skin2"])
    elif p["pat"] == "grad":
        for i in range(20):
            t = i / 19
            col = tuple(int(p["skin2"][j] * t + p["skin"][j] * (1 - t)) for j in range(3))
            rr = R * (1 - t * 0.0)
            d.chord((c - rr, c - rr, c + rr, c + rr), 90 - 90 * (1 - t), 90 + 90 * (1 - t), fill=col)
    # clip patterns to the circle
    mask = Image.new("L", (sz, sz), 0)
    ImageDraw.Draw(mask).ellipse((c - R, c - R, c + R, c + R), fill=255)
    base = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    ImageDraw.Draw(base).ellipse((c - R - 6 * k, c - R - 6 * k, c + R + 6 * k, c + R + 6 * k), fill=INK)
    base.paste(im, (0, 0), mask)
    # shading + highlight
    sh = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    sd = ImageDraw.Draw(sh)
    sd.ellipse((c - R * 0.2, c - R * 0.1, c + R * 1.3, c + R * 1.4), fill=(0, 0, 0, 70))
    sh = sh.filter(ImageFilter.GaussianBlur(R * 0.25))
    shm = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    shm.paste(sh, (0, 0), mask)
    base.alpha_composite(shm)
    hl = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    ImageDraw.Draw(hl).ellipse((c - R * 0.62, c - R * 0.7, c - R * 0.12, c - R * 0.32), fill=(255, 255, 255, 120))
    base.alpha_composite(hl.filter(ImageFilter.GaussianBlur(R * 0.06)))
    bd = ImageDraw.Draw(base)
    if p.get("crown"):
        for i in range(7):
            a = math.radians(-90 + (i - 3) * 16)
            L = R * (0.9 if i % 2 else 0.7)
            tip = (c + math.cos(a) * (R + L), c + math.sin(a) * (R + L) + R * 0.15)
            b1 = (c + math.cos(a - 0.12) * R * 0.85, c + math.sin(a - 0.12) * R * 0.85)
            b2 = (c + math.cos(a + 0.12) * R * 0.85, c + math.sin(a + 0.12) * R * 0.85)
            bd.polygon([b1, tip, b2], fill=(60, 150, 55), outline=INK)
    if p.get("stem"):
        bd.line([(c, c - R * 0.85), (c + R * 0.12, c - R * 1.25)], fill=(110, 70, 30), width=int(R * 0.1))
        bd.ellipse((c + R * 0.12, c - R * 1.3, c + R * 0.6, c - R * 1.08), fill=(70, 160, 50), outline=INK)
    return base.resize((sz // k, sz // k), Image.LANCZOS)


def _fruit_cut(name, r):
    """Full cut face (flesh disc); halves are this masked to a half-plane."""
    p = FRUITS[name]
    k = 2
    R = int(r * k)
    sz = R * 2 + 24 * k
    c = sz // 2
    im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.ellipse((c - R - 6 * k, c - R - 6 * k, c + R + 6 * k, c + R + 6 * k), fill=INK)
    d.ellipse((c - R, c - R, c + R, c + R), fill=p["skin"])
    rp = R * 0.9
    d.ellipse((c - rp, c - rp, c + rp, c + rp), fill=p["pith"])
    rf = R * 0.8
    d.ellipse((c - rf, c - rf, c + rf, c + rf), fill=p["flesh"])
    cut = p["cut"]
    if cut == "seg":
        for i in range(10):
            a = i / 10 * 6.283
            d.line([(c, c), (c + math.cos(a) * rf, c + math.sin(a) * rf)], fill=p["pith"], width=max(2, int(R * 0.05)))
        d.ellipse((c - R * 0.1, c - R * 0.1, c + R * 0.1, c + R * 0.1), fill=p["pith"])
    elif cut == "seeds":
        for i in range(12):
            a = i / 12 * 6.283
            x, y = c + math.cos(a) * rf * 0.55, c + math.sin(a) * rf * 0.55
            d.ellipse((x - R * 0.05, y - R * 0.08, x + R * 0.05, y + R * 0.08), fill=(30, 20, 15))
    elif cut == "ring":
        d.ellipse((c - R * 0.22, c - R * 0.22, c + R * 0.22, c + R * 0.22), fill=p["pith"])
    elif cut == "core":
        d.ellipse((c - R * 0.25, c - R * 0.25, c + R * 0.25, c + R * 0.25), fill=(235, 220, 160))
        for i in range(5):
            a = i / 5 * 6.283
            x, y = c + math.cos(a) * R * 0.14, c + math.sin(a) * R * 0.14
            d.ellipse((x - R * 0.04, y - R * 0.06, x + R * 0.04, y + R * 0.06), fill=(80, 45, 20))
    elif cut == "seedring":
        d.ellipse((c - R * 0.3, c - R * 0.3, c + R * 0.3, c + R * 0.3), fill=p["pith"])
        for i in range(26):
            a = i / 26 * 6.283
            x, y = c + math.cos(a) * R * 0.42, c + math.sin(a) * R * 0.42
            d.ellipse((x - R * 0.025, y - R * 0.04, x + R * 0.025, y + R * 0.04), fill=(25, 20, 10))
    return im.resize((sz // k, sz // k), Image.LANCZOS)


def half(cut_img, keep_top):
    m = Image.new("L", cut_img.size, 0)
    w, h = cut_img.size
    ImageDraw.Draw(m).rectangle((0, 0, w, h // 2) if keep_top else (0, h // 2, w, h), fill=255)
    out = cut_img.copy()
    out.putalpha(Image.fromarray((np.array(cut_img.getchannel("A")) * (np.array(m) / 255)).astype(np.uint8)))
    return out


def _bomb(r):
    k = 2
    R = int(r * k)
    sz = R * 4
    c = sz // 2
    im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for i in range(10):
        a = i / 10 * 6.283 + 0.3
        tip = (c + math.cos(a) * R * 1.45, c + math.sin(a) * R * 1.45)
        b1 = (c + math.cos(a - 0.22) * R * 0.9, c + math.sin(a - 0.22) * R * 0.9)
        b2 = (c + math.cos(a + 0.22) * R * 0.9, c + math.sin(a + 0.22) * R * 0.9)
        d.polygon([b1, tip, b2], fill=(220, 30, 30), outline=INK)
    d.ellipse((c - R - 5 * k, c - R - 5 * k, c + R + 5 * k, c + R + 5 * k), fill=INK)
    d.ellipse((c - R, c - R, c + R, c + R), fill=(34, 32, 42))
    d.ellipse((c - R * 0.55, c - R * 0.65, c - R * 0.1, c - R * 0.3), fill=(110, 105, 125))
    d.line([(c + R * 0.2, c - R * 0.9), (c + R * 0.45, c - R * 1.45)], fill=(220, 190, 140), width=int(R * 0.14))
    return im.resize((sz // k, sz // k), Image.LANCZOS)


SPR = {}


def fruit_sprites(name):
    if name not in SPR:
        r = BASE_R * FRUITS[name]["r"]
        cut = _fruit_cut(name, r)
        SPR[name] = (_fruit_skin(name, r), half(cut, True), half(cut, False))
    return SPR[name]


BOMB = None


def ring_img(r, alpha):
    sz = int(r * 2 + 20)
    im = Image.new("RGBA", (sz, sz), (0, 0, 0, 0))
    ImageDraw.Draw(im).ellipse((10, 10, sz - 10, sz - 10), outline=(255, 50, 40, int(255 * alpha)), width=int(6 * S))
    return im


# ----------------------------------------------------------------- shared gameplay scene

class Fruit:
    def __init__(self, name, apex, t_apex, g, vx=0.0, cut_dir=None):
        self.name, self.apex, self.ta, self.g, self.vx = name, apex, t_apex, g, vx
        self.cut_dir = cut_dir  # angle (deg) of the blade when cut; None = not cut
        self.rot0 = random.uniform(0, 360)
        self.spin = random.uniform(-200, 200)

    def pos(self, t):
        dt = t - self.ta
        return self.apex[0] + self.vx * dt, self.apex[1] + 0.5 * self.g * dt * dt


class Particle:
    def __init__(self, x, y, col, t0):
        a = random.uniform(0, 6.283)
        sp = random.uniform(150, 650) * S
        self.x, self.y, self.vx, self.vy = x, y, math.cos(a) * sp, math.sin(a) * sp - 200 * S
        self.col, self.t0, self.life = col, t0, random.uniform(0.4, 0.8)
        self.size = random.uniform(5, 14) * S


def draw_blade(frame, pts, t, length=0.16):
    """pts: list of (time, x, y) keyframes; draws the trail of the last `length` seconds."""
    trail = []
    steps = 18
    for i in range(steps + 1):
        tt = t - length + length * i / steps
        p = blade_at(pts, tt)
        if p is not None:
            trail.append(p)
    if len(trail) < 2:
        return
    layer = Image.new("RGBA", frame.size, (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for i in range(1, len(trail)):
        k = i / (len(trail) - 1)
        w = int((4 + 26 * k) * S)
        col = (int(182 + 73 * k), int(242 + 13 * k), int(74 + 181 * k), int(255 * (0.3 + 0.7 * k)))
        d.line([trail[i - 1], trail[i]], fill=col, width=w)
        d.ellipse((trail[i][0] - w / 2, trail[i][1] - w / 2, trail[i][0] + w / 2, trail[i][1] + w / 2), fill=col)
    frame.alpha_composite(layer.filter(ImageFilter.GaussianBlur(1.2)))


def blade_at(pts, t):
    if t < pts[0][0] or t > pts[-1][0]:
        return None
    for i in range(1, len(pts)):
        if t <= pts[i][0]:
            t0, x0, y0 = pts[i - 1]
            t1, x1, y1 = pts[i]
            k = (t - t0) / max(1e-6, t1 - t0)
            k = k * k * (3 - 2 * k)
            return x0 + (x1 - x0) * k, y0 + (y1 - y0) * k
    return None


def gameplay_frame(bg, t, fruits, bombs, blades, popups, particles, splats, sfx_log, explode_at=None):
    frame = bg.copy()
    # splats on the background
    for (sx, sy, col, t0, img) in splats:
        if t >= t0:
            a = 0.4 * (1 - clamp01((t - t0) / 2.5))
            paste_center(frame, img, sx, sy, 1.0, a)
    for f in fruits:
        skin, h1, h2 = fruit_sprites(f.name)
        x, y = f.pos(t)
        if f.cut_dir is None or t < f.ta:
            paste_center(frame, skin, x, y, angle=f.rot0 + f.spin * t)
        else:
            dt = t - f.ta
            n = math.radians(f.cut_dir + 90)
            for sgn, img in ((1, h1), (-1, h2)):
                ox = math.cos(n) * sgn * 230 * S * dt
                oy = math.sin(n) * sgn * 230 * S * dt - 120 * S * dt + 0.5 * f.g * dt * dt
                ang = -f.cut_dir + sgn * 120 * dt
                paste_center(frame, img, f.apex[0] + f.vx * dt + ox, f.apex[1] + oy, angle=ang)
    for b in bombs:
        x, y = b.pos(t)
        if explode_at is not None and t >= explode_at:
            continue
        pulse = 0.5 + 0.5 * abs(math.sin(t * 6))
        paste_center(frame, ring_img(BASE_R * 1.5, 0.4 + 0.5 * pulse), x, y)
        paste_center(frame, BOMB, x, y, angle=math.sin(t * 3) * 12)
        sx, sy = x + BASE_R * 0.55, y - BASE_R * 0.95
        r = (8 + 6 * pulse) * S
        ImageDraw.Draw(frame).ellipse((sx - r, sy - r, sx + r, sy + r), fill=(255, 220, 90, 255))
    # particles
    d = ImageDraw.Draw(frame)
    for p in particles:
        if t < p.t0 or t > p.t0 + p.life:
            continue
        dt = t - p.t0
        x = p.x + p.vx * dt
        y = p.y + p.vy * dt + 0.5 * 1800 * S * dt * dt
        s = p.size * (1 - dt / p.life)
        d.ellipse((x - s, y - s, x + s, y + s), fill=p.col + (255,))
    for bl in blades:
        draw_blade(frame, bl, t)
    for (txt, x, y, t0, col, size) in popups:
        if t0 <= t <= t0 + 1.0:
            k = (t - t0) / 1.0
            sc = 1.4 - 0.4 * ease_out(k / 0.15) if k < 0.15 else 1.0
            a = 1.0 if k < 0.6 else 1 - (k - 0.6) / 0.4
            paste_center(frame, text_img(txt, size, col), x, y - 120 * S * k, sc, a)
    return frame


def caption(frame, txt, t, col=CREAM, size=None, y=None):
    size = size or 96 * S
    y = y if y is not None else 150 * S
    k = ease_out_back(t / 0.45)
    paste_center(frame, text_img(txt, size, col), W / 2, y, max(0.01, k), clamp01(t / 0.2))


# ----------------------------------------------------------------- scenes

def scene_intro(t, d):
    frame = BG_MENU.copy()
    k = ease_out_back(t / 0.7)
    paste_center(frame, LOGO, W / 2, H * 0.44, max(0.01, k * 1.0), clamp01(t / 0.25))
    # slash flash
    if 0.75 <= t <= 1.15:
        p = (t - 0.75) / 0.4
        layer = Image.new("RGBA", frame.size, (0, 0, 0, 0))
        dd = ImageDraw.Draw(layer)
        x0, y0, x1, y1 = W * 0.1, H * 0.7, W * 0.9, H * 0.18
        xe, ye = x0 + (x1 - x0) * min(1, p * 1.6), y0 + (y1 - y0) * min(1, p * 1.6)
        dd.line([(x0, y0), (xe, ye)], fill=(255, 255, 255, int(255 * (1 - p))), width=int(16 * S))
        frame.alpha_composite(layer.filter(ImageFilter.GaussianBlur(2)))
    if t >= 1.3:
        paste_center(frame, text_img("SWIPE.  SLICE.  SURVIVE.", 60 * S, LIME), W / 2, H * 0.78, 1, clamp01((t - 1.3) / 0.3))
    return frame


def build_gameplay(d, spec):
    """spec(t-independent) returns fruits, bombs, blades, popups, cut events."""
    fruits, bombs, blades, popups, cuts = spec
    particles, splats = [], []
    for (t0, x, y, col) in cuts:
        for _ in range(26):
            particles.append(Particle(x, y, col, t0))
        sp = SPLAT.copy()
        tint = Image.new("RGBA", sp.size, col + (255,))
        tint.putalpha(sp.getchannel("A"))
        tint = tint.rotate(random.uniform(0, 360))
        splats.append((x, y, col, t0, tint))
    return lambda t: gameplay_frame(BG_GAME, t, fruits, bombs, blades, popups, particles, splats, None)


def spec_slice():
    g = 1700 * S
    cx, cy = W / 2, H * 0.48
    dx = min(W, H * 1.2) * 0.28
    f = [
        Fruit("orange", (cx - dx, cy), 1.2, g, 40 * S, cut_dir=-20),
        Fruit("watermelon", (cx + dx * 0.1, cy - 60 * S), 2.2, g, -30 * S, cut_dir=25),
        Fruit("pineapple", (cx + dx, cy + 20 * S), 3.2, g, -50 * S, cut_dir=-35),
        Fruit("kiwi", (cx - dx * 0.4, cy + 80 * S), 4.0, g, 60 * S, cut_dir=10),
    ]
    blades, cuts, pops = [], [], []
    for fr in f:
        x, y = fr.pos(fr.ta)
        a = math.radians(fr.cut_dir)
        L = 330 * S
        blades.append([(fr.ta - 0.09, x - math.cos(a) * L, y - math.sin(a) * L), (fr.ta + 0.09, x + math.cos(a) * L, y + math.sin(a) * L)])
        col = FRUITS[fr.name]["flesh"]
        cuts.append((fr.ta, x, y, col))
        pops.append(("+10", x, y - 40 * S, fr.ta, CREAM, 64 * S))
    return f, [], blades, pops, cuts


def spec_bombs():
    g = 1600 * S
    cx, cy = W / 2, H * 0.5
    dx = min(W, H * 1.2) * 0.3
    f = [
        Fruit("apple", (cx - dx, cy), 1.4, g, 30 * S, cut_dir=-15),
        Fruit("lemon", (cx + dx, cy + 10 * S), 1.9, g, -30 * S, cut_dir=-15),
    ]
    b = [Fruit("bomb", (cx, cy - 40 * S), 1.65, g, 0)]
    # one blade that swoops UNDER the bomb between the two fruit
    ax, ay = f[0].pos(1.4)
    bx, by = f[1].pos(1.9)
    blades = [[(1.25, ax - 260 * S, ay - 60 * S), (1.4, ax, ay), (1.65, cx, cy + 230 * S), (1.9, bx, by), (2.05, bx + 260 * S, by - 60 * S)]]
    cuts = [(1.4, ax, ay, FRUITS["apple"]["flesh"]), (1.9, bx, by, FRUITS["lemon"]["flesh"])]
    pops = [("+10", ax, ay - 40 * S, 1.4, CREAM, 64 * S), ("+10", bx, by - 40 * S, 1.9, CREAM, 64 * S)]
    return f, b, blades, pops, cuts


def spec_combo():
    g = 1300 * S
    names = ["mango", "orange", "watermelon", "coconut"]
    cx, cy = W / 2, H * 0.5
    span = min(W * 0.62, 1050 * S)
    tilt = math.radians(-14)
    f, cuts = [], []
    t_cut0 = 1.5
    for i, n in enumerate(names):
        k = i / (len(names) - 1) - 0.5
        x = cx + math.cos(tilt) * span * k
        y = cy + math.sin(tilt) * span * k
        tc = t_cut0 + 0.07 * i
        fr = Fruit(n, (x, y), tc, g, 0, cut_dir=-14)
        f.append(fr)
        cuts.append((tc, x, y, FRUITS[n]["flesh"]))
    x0, y0 = f[0].pos(f[0].ta)
    x1, y1 = f[-1].pos(f[-1].ta)
    blades = [[(t_cut0 - 0.12, x0 - 220 * S, y0 + 50 * S), (t_cut0 + 0.07 * 3 + 0.12, x1 + 220 * S, y1 - 50 * S)]]
    pops = [(f"+{10}", c[1], c[2] - 40 * S, c[0], CREAM, 56 * S) for c in cuts]
    pops.append(("4 FRUIT COMBO!", W / 2, H * 0.8 if ORIENT == "landscape" else H * 0.7, 1.9, GOLD, (110 if ORIENT == "landscape" else 86) * S))
    pops.append(("+40", W / 2, (H * 0.8 if ORIENT == "landscape" else H * 0.7) + 115 * S, 2.0, LIME, 90 * S))
    return f, [], blades, pops, cuts


MODES = [
    ("CLASSIC", "3 lives. Don't drop the fruit.", LIME),
    ("TIME", "60 seconds. Slice everything.", GOLD),
    ("PIPELINE", "Three lanes. Keep the streak.", MANGO),
    ("ONE SHOT", "One swipe per wave.", MAGENTA),
]


def scene_modes(t, d):
    frame = BG_MENU.copy()
    caption(frame, "4 FREE MODES", t, CREAM, 100 * S, 140 * S if ORIENT == "landscape" else 260 * S)
    if ORIENT == "landscape":
        cw, ch = 820 * S, 210 * S
        pos = [(W / 2 - 450 * S, 430 * S), (W / 2 + 450 * S, 430 * S), (W / 2 - 450 * S, 720 * S), (W / 2 + 450 * S, 720 * S)]
    else:
        cw, ch = 900 * S, 230 * S
        pos = [(W / 2, 560 * S + i * 300 * S) for i in range(4)]
    for i, (name, tag, col) in enumerate(MODES):
        k = ease_out_back((t - 0.35 - i * 0.22) / 0.45)
        if k <= 0:
            continue
        card = Image.new("RGBA", (int(cw), int(ch)), (0, 0, 0, 0))
        cd = ImageDraw.Draw(card)
        cd.rounded_rectangle((0, 0, cw - 1, ch - 1), radius=int(40 * S), fill=(14, 46, 60, 240), outline=INK, width=int(6 * S))
        cd.rounded_rectangle((22 * S, 30 * S, 48 * S, ch - 30 * S), radius=int(12 * S), fill=col)
        nm = text_img(name, 72 * S, col)
        card.alpha_composite(nm, (int(70 * S), int(18 * S)))
        tg = text_img(tag, 38 * S, CREAM, stroke=int(5 * S))
        card.alpha_composite(tg, (int(74 * S), int(ch - tg.height - 22 * S)))
        x, y = pos[i]
        paste_center(frame, card, x + (1 - k) * (W * 0.3 if i % 2 else -W * 0.3), y, 1.0, clamp01(k))
    return frame


def scene_outro(t, d):
    frame = BG_MENU.copy()
    k = ease_out_back(t / 0.6)
    ly = H * 0.36
    paste_center(frame, LOGO, W / 2, ly, max(0.01, k * 0.9), clamp01(t / 0.25))
    if t > 0.5:
        a = clamp01((t - 0.5) / 0.3)
        paste_center(frame, ICON, W / 2 - (520 * S if ORIENT == "landscape" else 0), H * (0.74 if ORIENT == "landscape" else 0.6), 1.0, a)
        tx = W / 2 + (140 * S if ORIENT == "landscape" else 0)
        ty = H * (0.70 if ORIENT == "landscape" else 0.74)
        paste_center(frame, text_img("FREE ON ANDROID", 78 * S, LIME), tx, ty, 1.0, a)
        paste_center(frame, text_img("PLAYS OFFLINE  -  NO ACCOUNT", 40 * S, CREAM, stroke=int(5 * S)), tx, ty + 95 * S, 1.0, a)
    return frame


def scene_gameplay(spec_fn, title, col):
    render = None

    def fn(t, d):
        nonlocal render
        if render is None:
            render = build_gameplay(d, spec_fn())
        frame = render(t)
        caption(frame, title, t, col, 92 * S, 120 * S if ORIENT == "landscape" else 300 * S)
        return frame
    return fn


# ----------------------------------------------------------------- render

def fade(frame, t, d, fin=0.25, fout=0.25):
    a = 1.0
    if t < fin:
        a = t / fin
    if t > d - fout:
        a = min(a, (d - t) / fout)
    if a >= 1.0:
        return frame
    black = Image.new("RGBA", frame.size, (0, 0, 0, 255))
    return Image.blend(black, frame, max(0.0, a))


def render_scene(idx, fn, d, fin=0.25, fout=0.25):
    path = os.path.join(WORK, f"{ORIENT}_{idx:02d}.mp4")
    tmp = path + ".part.mp4"
    cmd = ["ffmpeg", "-y", "-loglevel", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(FPS),
           "-i", "-", "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p", "-r", str(FPS), tmp]
    p = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    n = int(round(d * FPS))
    for i in range(n):
        t = i / FPS
        frame = fade(fn(t, d), t, d, fin, fout)
        p.stdin.write(frame.convert("RGB").tobytes())
    p.stdin.close()
    if p.wait() != 0:
        raise SystemExit("ffmpeg failed on scene %d" % idx)
    os.replace(tmp, path)
    return path


def load_wav(name):
    with wave.open(os.path.join(AUDIO, name + ".wav")) as w:
        sr = w.getframerate()
        data = np.frombuffer(w.readframes(w.getnframes()), dtype=np.int16).astype(np.float32) / 32768.0
    if sr != 44100:
        idx = np.arange(0, len(data), sr / 44100.0)
        data = np.interp(idx, np.arange(len(data)), data)
    return data


def build_audio(timeline, total, path):
    sr = 44100
    out = np.zeros(int(total * sr) + sr)
    music = load_wav("music_game")
    reps = int(math.ceil(len(out) / len(music)))
    out += np.tile(music, reps)[:len(out)] * 0.55
    for (t, name, vol) in timeline:
        s = load_wav(name) * vol
        i = int(t * sr)
        e = min(len(out), i + len(s))
        out[i:e] += s[:e - i]
    out = out[:int(total * sr)]
    fade_n = int(1.2 * sr)
    out[-fade_n:] *= np.linspace(1, 0, fade_n)
    out[:int(0.1 * sr)] *= np.linspace(0, 1, int(0.1 * sr))
    out = np.tanh(out * 1.1) * 0.9
    st = np.repeat((out * 32767).astype(np.int16)[:, None], 2, axis=1)
    with wave.open(path, "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(st.tobytes())


def main():
    global BG_MENU, BG_GAME, LOGO, ICON, SPLAT, BOMB
    os.makedirs(WORK, exist_ok=True)
    os.makedirs(OUT, exist_ok=True)
    BG_MENU = cover(Image.open(os.path.join(ART, "bg_menu.png")).convert("RGB"), W, H).convert("RGBA")
    BG_GAME = cover(Image.open(os.path.join(ART, "bg_game.png")).convert("RGB"), W, H).convert("RGBA")
    logo = Image.open(os.path.join(ART, "logo.png")).convert("RGBA")
    lw = int((1100 if ORIENT == "landscape" else 980) * S)
    LOGO = logo.resize((lw, lw // 2), Image.LANCZOS)
    icon = Image.open(os.path.join(ROOT, "store", "icon-512.png")).convert("RGBA")
    isz = int(220 * S)
    icon = icon.resize((isz, isz), Image.LANCZOS)
    m = Image.new("L", (isz, isz), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, isz - 1, isz - 1), radius=int(isz * 0.22), fill=255)
    icon.putalpha(m)
    ICON = icon
    splat = Image.open(os.path.join(ART, "fx_splat.png")).convert("RGBA")
    SPLAT = splat.resize((int(230 * S), int(230 * S)), Image.LANCZOS)
    BOMB = _bomb(BASE_R * 0.95)

    scenes = [
        (scene_intro, 3.2, []),
        (scene_gameplay(spec_slice, "SWIPE TO SLICE", LIME), 5.2,
         [(1.12, "swipe", 0.5), (1.2, "slice_1", 0.9), (2.12, "swipe", 0.5), (2.2, "slice_2", 0.9),
          (3.12, "swipe", 0.5), (3.2, "slice_3", 0.9), (3.92, "swipe", 0.5), (4.0, "slice_1", 0.9)]),
        (scene_gameplay(spec_bombs, "DODGE THE BOMBS", DANGER), 4.4,
         [(0.35, "bomb_launch", 0.7), (1.3, "swipe", 0.5), (1.4, "slice_2", 0.9), (1.9, "slice_3", 0.9)]),
        (scene_gameplay(spec_combo, "CHAIN COMBOS", GOLD), 4.4,
         [(1.4, "swipe", 0.6), (1.5, "slice_1", 0.8), (1.57, "slice_2", 0.8), (1.64, "slice_3", 0.8),
          (1.71, "slice_1", 0.8), (1.9, "combo", 1.0)]),
        (scene_modes, 5.0, [(0.35, "click", 0.6), (0.57, "click", 0.6), (0.79, "click", 0.6), (1.01, "click", 0.6)]),
        (scene_outro, 4.6, [(0.0, "start", 0.8), (0.5, "wave_clear", 0.7)]),
    ]

    # Preview stills of the busiest moments (for checking before the full render).
    if os.environ.get("PREVIEW"):
        checks = [(0, 1.6), (1, 2.25), (2, 1.6), (3, 1.95), (4, 2.0), (5, 1.5)]
        for idx, t in checks:
            fn, d, _ = scenes[idx]
            fn(t, d).convert("RGB").save(os.path.join(WORK, f"preview_{ORIENT}_{idx}.jpg"), quality=85)
        print("previews written to", WORK)
        return

    files, timeline, t0 = [], [], 0.0
    for i, (fn, d, sfx) in enumerate(scenes):
        files.append(render_scene(i, fn, d, 0.2 if i else 0.4, 0.2 if i < len(scenes) - 1 else 0.6))
        timeline += [(t0 + t, n, v) for (t, n, v) in sfx]
        t0 += d
        print(f"scene {i} done")
    lst = os.path.join(WORK, f"{ORIENT}_list.txt")
    with open(lst, "w") as f:
        for p in files:
            f.write(f"file '{p}'\n")
    silent = os.path.join(WORK, f"{ORIENT}_video.mp4")
    subprocess.check_call(["ffmpeg", "-y", "-loglevel", "error", "-f", "concat", "-safe", "0", "-i", lst, "-c", "copy", silent])
    wav = os.path.join(WORK, f"{ORIENT}_audio.wav")
    build_audio(timeline, t0, wav)
    final = os.path.join(OUT, f"FruitSlasha-trailer-{ORIENT}.mp4")
    subprocess.check_call(["ffmpeg", "-y", "-loglevel", "error", "-i", silent, "-i", wav, "-map", "0:v", "-map", "1:a",
                           "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-shortest", "-movflags", "+faststart", final])
    print("wrote", final)


if __name__ == "__main__":
    main()
