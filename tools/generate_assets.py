#!/usr/bin/env python3
"""Generates every original FruitSlasha art and audio asset.

All output is synthesized from code in this file (no samples, no stock art),
so it is original work released with the project. Fonts used for the logo
are SIL OFL 1.1 (Archivo Black), shipped in Assets/Resources/Fonts.

Usage:  python3 tools/generate_assets.py
Requires: numpy, Pillow
"""
import math
import os
import random
import wave

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ART = os.path.join(ROOT, "Assets", "Resources", "Art")
AUDIO = os.path.join(ROOT, "Assets", "Resources", "Audio")
FONT_DISPLAY = os.path.join(ROOT, "Assets", "Resources", "Fonts", "ArchivoBlack-Regular.ttf")
DOCS = os.path.join(ROOT, "docs")

# ---- Brand palette -------------------------------------------------------
NIGHT_TOP = (16, 52, 66)      # deep lagoon teal
NIGHT_BOTTOM = (40, 18, 66)   # tropical dusk purple
LIME = (182, 242, 74)
MANGO = (255, 138, 31)
MAGENTA = (255, 61, 127)
CREAM = (255, 244, 224)
INK = (22, 14, 34)

random.seed(7)
np.random.seed(7)


# =========================================================================
# Art
# =========================================================================
def vertical_gradient(w, h, top, bottom):
    t = np.linspace(0, 1, h)[:, None]
    arr = np.zeros((h, w, 3), dtype=np.float32)
    for c in range(3):
        arr[:, :, c] = top[c] * (1 - t) + bottom[c] * t
    return arr


def vignette(arr, strength=0.55):
    h, w, _ = arr.shape
    y, x = np.mgrid[0:h, 0:w]
    d = np.sqrt(((x - w / 2) / (w / 2)) ** 2 + ((y - h / 2) / (h / 2)) ** 2)
    f = 1 - strength * np.clip(d - 0.35, 0, 1)
    return arr * f[:, :, None]


def to_img(arr):
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), "RGB")


def palm_leaf(draw, base, angle, length, width, color):
    """Draws a stylised palm frond made of tapered leaflets."""
    bx, by = base
    dx, dy = math.cos(angle), math.sin(angle)
    nx, ny = -dy, dx
    steps = 18
    # spine
    pts = []
    for i in range(steps + 1):
        t = i / steps
        bend = math.sin(t * math.pi * 0.9) * length * 0.12
        pts.append((bx + dx * length * t + nx * bend, by + dy * length * t + ny * bend))
    draw.line(pts, fill=color, width=max(3, int(width * 0.08)))
    for i in range(2, steps):
        t = i / steps
        px, py = pts[i]
        leaf_len = width * (1 - t) * 1.15 + width * 0.15
        for side in (-1, 1):
            a = angle + side * (1.0 - 0.3 * t)
            ex = px + math.cos(a) * leaf_len
            ey = py + math.sin(a) * leaf_len + leaf_len * 0.25
            w2 = max(4, leaf_len * 0.16)
            draw.polygon([(px, py), (ex, ey), (px + dx * w2, py + dy * w2)], fill=color)


def make_menu_background():
    w, h = 1024, 2048
    arr = vertical_gradient(w, h, NIGHT_TOP, NIGHT_BOTTOM)
    img = to_img(vignette(arr, 0.45)).convert("RGBA")
    # soft sun glow
    glow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    gd = ImageDraw.Draw(glow)
    gd.ellipse((w * 0.15, h * 0.22, w * 0.85, h * 0.22 + w * 0.7), fill=(255, 138, 31, 70))
    glow = glow.filter(ImageFilter.GaussianBlur(120))
    img = Image.alpha_composite(img, glow)
    # juice speckles
    dots = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    dd = ImageDraw.Draw(dots)
    for _ in range(140):
        x, y = random.uniform(0, w), random.uniform(0, h)
        r = random.uniform(2, 9)
        col = random.choice([LIME, MANGO, MAGENTA, CREAM])
        dd.ellipse((x - r, y - r, x + r, y + r), fill=col + (random.randint(25, 70),))
    dots = dots.filter(ImageFilter.GaussianBlur(1.2))
    img = Image.alpha_composite(img, dots)
    # palm silhouettes in corners
    leaves = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ld = ImageDraw.Draw(leaves)
    sil = (10, 26, 30, 235)
    for a in (0.15, 0.55, 0.95, -0.25):
        palm_leaf(ld, (-30, h * 0.06), a, 560, 150, sil)
    for a in (math.pi - 0.15, math.pi - 0.55, math.pi - 0.95, math.pi + 0.25):
        palm_leaf(ld, (w + 30, h * 0.10), a, 560, 150, sil)
    for a in (-0.6, -0.25, -1.0):
        palm_leaf(ld, (-20, h + 20), a, 620, 170, sil)
    for a in (math.pi + 0.6, math.pi + 0.25, math.pi + 1.0):
        palm_leaf(ld, (w + 20, h + 20), a, 620, 170, sil)
    img = Image.alpha_composite(img, leaves)
    img.convert("RGB").save(os.path.join(ART, "bg_menu.png"))


def make_game_background():
    w, h = 1024, 2048
    arr = vertical_gradient(w, h, (20, 44, 52), (34, 20, 52))
    # bamboo-slat texture: soft vertical bands
    x = np.arange(w)
    slat = 0.5 + 0.5 * np.cos((x % 128) / 128 * 2 * np.pi)
    arr *= (0.92 + 0.08 * slat)[None, :, None]
    seams = (x % 128 < 3).astype(np.float32)
    arr *= (1 - 0.25 * seams)[None, :, None]
    # bamboo nodes every ~420px, offset per slat
    for col in range(0, w, 128):
        off = random.randint(0, 420)
        for y0 in range(off - 420, h, 420):
            if 0 <= y0 < h - 6:
                arr[y0:y0 + 6, col + 4:col + 124] *= 0.82
    noise = np.random.normal(0, 3.0, (h, w, 1))
    arr = vignette(arr + noise, 0.6)
    to_img(arr).save(os.path.join(ART, "bg_game.png"))


def outlined_text(draw, xy, text, font, fill, outline, width):
    x, y = xy
    draw.text((x, y), text, font=font, fill=fill, stroke_width=width, stroke_fill=outline)


def gradient_text(size, text, font, colors, stroke):
    """Renders text with a vertical gradient fill and dark outline."""
    w, h = size
    mask = Image.new("L", (w, h), 0)
    md = ImageDraw.Draw(mask)
    bbox = md.textbbox((0, 0), text, font=font, stroke_width=stroke)
    tx = (w - (bbox[2] - bbox[0])) // 2 - bbox[0]
    ty = (h - (bbox[3] - bbox[1])) // 2 - bbox[1]
    md.text((tx, ty), text, font=font, fill=255)
    outline = Image.new("L", (w, h), 0)
    od = ImageDraw.Draw(outline)
    od.text((tx, ty), text, font=font, fill=255, stroke_width=stroke, stroke_fill=255)
    grad = vertical_gradient(w, h, colors[0], colors[1])
    fill = to_img(grad).convert("RGBA")
    layer = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    ink = Image.new("RGBA", (w, h), INK + (255,))
    layer.paste(ink, (0, 0), outline)
    # drop shadow
    shadow = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    shadow.paste(Image.new("RGBA", (w, h), (0, 0, 0, 140)), (8, 12), outline)
    shadow = shadow.filter(ImageFilter.GaussianBlur(4))
    out = Image.alpha_composite(shadow, layer)
    out.paste(fill, (0, 0), mask)
    # glossy highlight on top half of glyphs
    hl = Image.new("RGBA", (w, h), (255, 255, 255, 0))
    hmask = mask.copy()
    hd = ImageDraw.Draw(hmask)
    hd.rectangle((0, ty + (bbox[3] - bbox[1]) * 0.45, w, h), fill=0)
    hl.paste(Image.new("RGBA", (w, h), (255, 255, 255, 60)), (0, 0), hmask)
    return Image.alpha_composite(out, hl)


def make_logo():
    w, h = 1024, 512
    logo = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    f1 = ImageFont.truetype(FONT_DISPLAY, 150)
    f2 = ImageFont.truetype(FONT_DISPLAY, 190)
    top = gradient_text((w, 230), "FRUIT", f1, (CREAM, (255, 214, 150)), 16)
    bot = gradient_text((w, 280), "SLASHA", f2, (MANGO, MAGENTA), 18)
    logo.alpha_composite(top, (0, 10))
    logo.alpha_composite(bot, (0, 200))
    # slash streak
    streak = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(streak)
    p0, p1 = (90, 400), (960, 90)
    for i, (wd, a) in enumerate([(34, 60), (20, 140), (9, 255)]):
        sd.line([p0, p1], fill=(255, 255, 255, a), width=wd)
    # taper ends
    sd.polygon([(60, 420), (100, 392), (110, 408)], fill=(255, 255, 255, 200))
    streak = streak.filter(ImageFilter.GaussianBlur(1.5))
    logo = Image.alpha_composite(logo, streak)
    # juice drops
    dd = ImageDraw.Draw(logo)
    for (x, y, r, c) in [(930, 70, 16, LIME), (975, 120, 10, MANGO), (900, 40, 8, MAGENTA),
                         (70, 440, 12, LIME), (40, 470, 7, MANGO)]:
        dd.ellipse((x - r - 4, y - r - 4, x + r + 4, y + r + 4), fill=INK + (255,))
        dd.ellipse((x - r, y - r, x + r, y + r), fill=c + (255,))
    logo.save(os.path.join(ART, "logo.png"))
    return logo


def make_icon():
    s = 1024
    icon = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    bg = to_img(vertical_gradient(s, s, MANGO, MAGENTA)).convert("RGBA")
    mask = Image.new("L", (s, s), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, s, s), radius=220, fill=255)
    icon.paste(bg, (0, 0), mask)
    d = ImageDraw.Draw(icon)
    cx, cy, r = s * 0.5, s * 0.54, s * 0.30
    # two halves of an orange, slightly separated along the slash
    off = 26
    for sign in (-1, 1):
        ox, oy = sign * off * 0.7, sign * off * 0.7
        half = Image.new("RGBA", (s, s), (0, 0, 0, 0))
        hd = ImageDraw.Draw(half)
        hd.ellipse((cx - r - 14 + ox, cy - r - 14 + oy, cx + r + 14 + ox, cy + r + 14 + oy), fill=INK + (255,))
        hd.ellipse((cx - r + ox, cy - r + oy, cx + r + ox, cy + r + oy), fill=(255, 160, 40, 255))
        hd.ellipse((cx - r * 0.82 + ox, cy - r * 0.82 + oy, cx + r * 0.82 + ox, cy + r * 0.82 + oy), fill=(255, 205, 90, 255))
        for k in range(8):
            a = k / 8 * 2 * math.pi
            hd.line([(cx + ox, cy + oy), (cx + ox + math.cos(a) * r * 0.8, cy + oy + math.sin(a) * r * 0.8)],
                    fill=(255, 240, 200, 255), width=10)
        hd.ellipse((cx - 22 + ox, cy - 22 + oy, cx + 22 + ox, cy + 22 + oy), fill=(255, 240, 200, 255))
        hmask = Image.new("L", (s, s), 0)
        # keep only one side of the diagonal (x + y < const) for each half
        poly = [(0, 0), (s, 0), (0, s)] if sign < 0 else [(s, 0), (s, s), (0, s)]
        ImageDraw.Draw(hmask).polygon(poly, fill=255)
        from PIL import ImageChops
        half.putalpha(ImageChops.multiply(half.getchannel("A"), ImageChops_multiply(hmask, mask)))
        icon = Image.alpha_composite(icon, half)
        d = ImageDraw.Draw(icon)
    # leaf
    d.ellipse((cx + r * 0.25, cy - r * 1.45, cx + r * 1.05, cy - r * 0.95), fill=INK)
    d.ellipse((cx + r * 0.30, cy - r * 1.40, cx + r * 1.00, cy - r * 1.00), fill=LIME)
    # slash streak
    d.line([(s * 0.12, s * 0.88), (s * 0.90, s * 0.10)], fill=(255, 255, 255, 255), width=22)
    icon.save(os.path.join(ART, "icon.png"))


def ImageChops_multiply(a, b):
    from PIL import ImageChops
    return ImageChops.multiply(a, b)


def make_ui_sprites():
    # rounded panel 9-slice source (white, tinted at runtime)
    s = 128
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    ImageDraw.Draw(img).rounded_rectangle((0, 0, s - 1, s - 1), radius=40, fill=(255, 255, 255, 255))
    img.save(os.path.join(ART, "ui_round.png"))
    # soft radial dot for particles / glows
    s = 128
    y, x = np.mgrid[0:s, 0:s]
    d = np.sqrt((x - s / 2 + 0.5) ** 2 + (y - s / 2 + 0.5) ** 2) / (s / 2)
    a = np.clip(1 - d, 0, 1) ** 1.6
    arr = np.zeros((s, s, 4), dtype=np.uint8)
    arr[:, :, :3] = 255
    arr[:, :, 3] = (a * 255).astype(np.uint8)
    Image.fromarray(arr, "RGBA").save(os.path.join(ART, "fx_dot.png"))
    # juice splat (white, tinted per fruit)
    s = 256
    splat = Image.new("L", (s, s), 0)
    sd = ImageDraw.Draw(splat)
    sd.ellipse((s * 0.28, s * 0.28, s * 0.72, s * 0.72), fill=255)
    for _ in range(14):
        a = random.uniform(0, 2 * math.pi)
        dist = random.uniform(0.18, 0.42) * s
        r = random.uniform(0.03, 0.08) * s
        x, y = s / 2 + math.cos(a) * dist, s / 2 + math.sin(a) * dist
        sd.ellipse((x - r, y - r, x + r, y + r), fill=255)
        sd.line([(s / 2, s / 2), (x, y)], fill=255, width=int(r * 1.1))
    splat = splat.filter(ImageFilter.GaussianBlur(2))
    out = Image.new("RGBA", (s, s), (255, 255, 255, 0))
    out.putalpha(splat.point(lambda v: int(v * 0.9)))
    out.save(os.path.join(ART, "fx_splat.png"))


# =========================================================================
# Audio
# =========================================================================
SR = 44100


def write_wav(name, samples, sr=SR):
    samples = np.asarray(samples, dtype=np.float64)
    peak = np.max(np.abs(samples)) or 1.0
    samples = samples / peak * 0.89
    data = (samples * 32767).astype(np.int16)
    with wave.open(os.path.join(AUDIO, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sr)
        w.writeframes(data.tobytes())


def t_axis(dur, sr=SR):
    return np.arange(int(dur * sr)) / sr


def env_adsr(n, a=0.005, d=0.05, s=0.6, r=0.1, sr=SR):
    a_n, d_n, r_n = int(a * sr), int(d * sr), int(r * sr)
    s_n = max(0, n - a_n - d_n - r_n)
    e = np.concatenate([
        np.linspace(0, 1, max(a_n, 1)),
        np.linspace(1, s, max(d_n, 1)),
        np.full(s_n, s),
        np.linspace(s, 0, max(r_n, 1)),
    ])
    return e[:n] if len(e) >= n else np.pad(e, (0, n - len(e)))


def lowpass(x, cutoff, sr=SR):
    # one-pole low-pass
    alpha = 1 - math.exp(-2 * math.pi * cutoff / sr)
    y = np.zeros_like(x)
    acc = 0.0
    for i in range(len(x)):
        acc += alpha * (x[i] - acc)
        y[i] = acc
    return y


def highpass(x, cutoff, sr=SR):
    return x - lowpass(x, cutoff, sr)


def sweep_sine(f0, f1, dur, sr=SR):
    t = t_axis(dur, sr)
    f = np.geomspace(f0, f1, len(t))
    return np.sin(2 * np.pi * np.cumsum(f) / sr)


def pluck(freq, dur, bright=1.0, sr=SR):
    """Marimba / steel-pan-ish mallet tone."""
    t = t_axis(dur, sr)
    tone = (np.sin(2 * np.pi * freq * t)
            + 0.45 * bright * np.sin(2 * np.pi * freq * 4.0 * t) * np.exp(-t * 18)
            + 0.25 * np.sin(2 * np.pi * freq * 2.0 * t) * np.exp(-t * 6))
    return tone * np.exp(-t * 5.5) * np.minimum(1, t * 400)


def make_slices():
    for i, (f0, f1, cut) in enumerate([(900, 180, 5200), (1100, 220, 4600), (760, 150, 6000)]):
        dur = 0.32
        n = int(dur * SR)
        noise = np.random.uniform(-1, 1, n)
        swish = highpass(lowpass(noise, cut), 900) * np.exp(-t_axis(dur) * 22)
        squish = sweep_sine(f0, f1, dur) * np.exp(-t_axis(dur) * 12) * 0.55
        wet = lowpass(np.random.uniform(-1, 1, n), 700) * env_adsr(n, 0.01, 0.06, 0.3, 0.2) * 1.4
        write_wav(f"slice_{i + 1}", swish * 0.9 + squish + wet * 0.8)


def make_swipe():
    dur = 0.22
    n = int(dur * SR)
    t = t_axis(dur)
    noise = np.random.uniform(-1, 1, n)
    body = highpass(lowpass(noise, 3500), 600) * np.sin(np.pi * t / dur) ** 2
    write_wav("swipe", body)


def make_combo():
    notes = [523.25, 659.25, 783.99, 1046.5, 1318.5]
    out = np.zeros(int(0.9 * SR))
    for i, f in enumerate(notes):
        tone = pluck(f, 0.6, 1.3)
        s = int(i * 0.07 * SR)
        out[s:s + len(tone)] += tone * (0.7 + i * 0.08)
    sparkle = np.random.uniform(-1, 1, len(out)) * np.exp(-t_axis(0.9) * 6) * 0.05
    write_wav("combo", out + highpass(sparkle, 6000))


def make_bomb_fuse():
    dur = 1.0
    n = int(dur * SR)
    hiss = highpass(np.random.uniform(-1, 1, n), 4000) * 0.5
    crackle = np.zeros(n)
    for _ in range(70):
        p = random.randint(0, n - 400)
        crackle[p:p + 300] += np.random.uniform(-1, 1, 300) * np.exp(-np.arange(300) / 40) * random.uniform(0.4, 1.0)
    # loop seamlessly: crossfade ends
    x = hiss + crackle
    fade = int(0.05 * SR)
    x[:fade] = x[:fade] * np.linspace(0, 1, fade) + x[-fade:] * np.linspace(1, 0, fade)
    write_wav("bomb_fuse", x[:-fade])


def make_bomb_launch():
    # a warning "fwoomp + rising whistle" that is clearly not fruit
    dur = 0.6
    t = t_axis(dur)
    whistle = sweep_sine(500, 1700, dur) * np.exp(-((t - 0.3) ** 2) / 0.03) * 0.6
    thump = np.sin(2 * np.pi * 70 * t) * np.exp(-t * 18)
    write_wav("bomb_launch", whistle + thump)


def make_explosion():
    dur = 1.4
    n = int(dur * SR)
    t = t_axis(dur)
    boom = np.sin(2 * np.pi * np.cumsum(np.geomspace(120, 35, n)) / SR) * np.exp(-t * 3.5)
    noise = lowpass(np.random.uniform(-1, 1, n), 1800) * np.exp(-t * 4) * 1.6
    crack = np.random.uniform(-1, 1, n) * np.exp(-t * 40)
    write_wav("bomb_explode", np.tanh((boom * 1.4 + noise + crack) * 1.6))


def make_launch():
    dur = 0.16
    t = t_axis(dur)
    pop = np.sin(2 * np.pi * np.cumsum(np.geomspace(140, 320, len(t))) / SR) * np.exp(-t * 30)
    air = lowpass(np.random.uniform(-1, 1, len(t)), 2000) * np.exp(-t * 35) * 0.4
    write_wav("launch", pop + air)


def make_miss():
    dur = 0.5
    t = t_axis(dur)
    tone = (np.sign(np.sin(2 * np.pi * np.cumsum(np.geomspace(330, 140, len(t))) / SR)) * 0.4
            + np.sin(2 * np.pi * np.cumsum(np.geomspace(330, 140, len(t))) / SR))
    write_wav("miss", lowpass(tone, 2200) * env_adsr(len(t), 0.005, 0.1, 0.6, 0.25))


def make_gameover():
    out = np.zeros(int(1.6 * SR))
    for i, f in enumerate([392.0, 329.6, 261.6, 196.0]):
        tone = pluck(f, 0.9, 0.6)
        s = int(i * 0.22 * SR)
        out[s:s + len(tone)] += tone
    write_wav("gameover", out)


def make_click():
    dur = 0.06
    t = t_axis(dur)
    write_wav("click", np.sin(2 * np.pi * 1400 * t) * np.exp(-t * 90) + np.sin(2 * np.pi * 700 * t) * np.exp(-t * 60))


def make_tick():
    dur = 0.09
    t = t_axis(dur)
    write_wav("tick", np.sin(2 * np.pi * 1900 * t) * np.exp(-t * 70))


def make_wave_clear():
    out = np.zeros(int(0.8 * SR))
    for f in [523.25, 659.25, 783.99]:
        tone = pluck(f, 0.7, 1.0)
        out[:len(tone)] += tone
    hi = pluck(1567.98, 0.5, 1.5)
    s = int(0.12 * SR)
    out[s:s + len(hi)] += hi * 0.8
    write_wav("wave_clear", out)


def make_start():
    out = np.zeros(int(0.9 * SR))
    for i, f in enumerate([392.0, 523.25, 659.25, 783.99]):
        tone = pluck(f, 0.5, 1.2)
        s = int(i * 0.09 * SR)
        out[s:s + len(tone)] += tone
    write_wav("start", out)


def make_life_lost():
    dur = 0.35
    t = t_axis(dur)
    x = np.sin(2 * np.pi * 220 * t) * np.exp(-t * 9) + 0.6 * np.sin(2 * np.pi * 233 * t) * np.exp(-t * 9)
    write_wav("life_lost", x)


def make_music(name, bpm, scale_root, progression, melody_seed, bars=8, sr=22050):
    """A short, original looping tropical groove: mallet melody, bass, shaker."""
    rng = random.Random(melody_seed)
    beat = 60.0 / bpm
    total = int(bars * 4 * beat * sr)
    out = np.zeros(total + sr)
    pent = [0, 2, 4, 7, 9, 12, 14, 16]

    def add(sig, start):
        s = int(start * sr)
        e = min(len(out), s + len(sig))
        out[s:e] += sig[:e - s]

    for bar in range(bars):
        chord = progression[bar % len(progression)]
        base_t = bar * 4 * beat
        root = scale_root * 2 ** (chord / 12)
        # bass: root on 1, fifth on the "and" of 2, root on 4
        for pos, mult in [(0, 1), (1.5, 1.5), (3, 1)]:
            f = root / 2 * mult
            tt = t_axis(beat * 0.9, sr)
            bass = np.sin(2 * np.pi * f * tt) * np.exp(-tt * 4) * 0.55
            add(bass, base_t + pos * beat)
        # mallet chord stabs on off-beats
        for pos in (0.5, 1.5, 2.5, 3.5):
            for iv in (0, 4, 7):
                add(pluck(root * 2 * 2 ** (iv / 12), beat * 0.8, 0.7, sr) * 0.12, base_t + pos * beat)
        # melody: pentatonic eighth notes with rests
        for step in range(8):
            if rng.random() < 0.62:
                n = rng.choice(pent)
                f = scale_root * 4 * 2 ** ((n + chord % 12 * 0) / 12)
                add(pluck(f, beat * 0.9, 1.0, sr) * 0.28, base_t + step * beat / 2)
        # shaker
        for step in range(8):
            tt = t_axis(0.06, sr)
            sh = np.random.uniform(-1, 1, len(tt)) * np.exp(-tt * 70) * (0.1 if step % 2 else 0.06)
            add(sh, base_t + step * beat / 2)
        # kick on 1 and 3
        for pos in (0, 2):
            tt = t_axis(0.25, sr)
            kick = np.sin(2 * np.pi * np.cumsum(np.geomspace(110, 45, len(tt))) / sr) * np.exp(-tt * 14) * 0.6
            add(kick, base_t + pos * beat)
    # wrap tail into head for a seamless loop
    tail = out[total:]
    out = out[:total]
    out[:len(tail)] += tail
    write_wav(name, np.tanh(out * 1.2), sr)


def main():
    os.makedirs(ART, exist_ok=True)
    os.makedirs(AUDIO, exist_ok=True)
    os.makedirs(DOCS, exist_ok=True)
    make_menu_background()
    make_game_background()
    logo = make_logo()
    make_icon()
    make_ui_sprites()
    # a preview of the logo on the menu background for the README
    bg = Image.open(os.path.join(ART, "bg_menu.png")).convert("RGBA").resize((512, 1024))
    bg.alpha_composite(logo.resize((480, 240)), (16, 180))
    bg.convert("RGB").save(os.path.join(DOCS, "brand_preview.png"))

    make_slices()
    make_swipe()
    make_combo()
    make_bomb_fuse()
    make_bomb_launch()
    make_explosion()
    make_launch()
    make_miss()
    make_gameover()
    make_click()
    make_tick()
    make_wave_clear()
    make_start()
    make_life_lost()
    make_music("music_menu", 96, 261.63, [0, 5, 7, 5, 0, 9, 5, 7], 11)
    make_music("music_game", 118, 293.66, [0, 7, 9, 5, 0, 7, 5, 7], 23)
    print("Assets generated.")


if __name__ == "__main__":
    main()
