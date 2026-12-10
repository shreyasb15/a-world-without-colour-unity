"""
Generates the prototype's UI sprites, FX textures and sound effects.

    python3 Tools/generate_ui_assets.py

Needs Pillow (pip install pillow). Writes into Assets/_Project/UI/Sprites,
Assets/_Project/FX/Textures and Assets/_Project/Audio. The outputs are ordinary
PNG / WAV files, so they can also be edited or replaced by hand in any tool.
"""
import math
import os
import random
import struct
import wave

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "_Project")
SPRITES = os.path.join(ROOT, "UI", "Sprites")
FX = os.path.join(ROOT, "FX", "Textures")
AUDIO = os.path.join(ROOT, "Audio")
SS = 4  # supersampling for smooth edges
WHITE = (255, 255, 255, 255)


def canvas(size):
    return Image.new("RGBA", (size * SS, size * SS), (255, 255, 255, 0))


def save(img, size, folder, name):
    os.makedirs(folder, exist_ok=True)
    img.resize((size, size), Image.LANCZOS).save(os.path.join(folder, name))


# ----------------------------------------------------------------------------- UI sprites

def rounded(size, radius, name):
    img = canvas(size)
    ImageDraw.Draw(img).rounded_rectangle([0, 0, size * SS - 1, size * SS - 1], radius * SS, fill=WHITE)
    save(img, size, SPRITES, name)


def circle(size, name):
    img = canvas(size)
    ImageDraw.Draw(img).ellipse([0, 0, size * SS - 1, size * SS - 1], fill=WHITE)
    save(img, size, SPRITES, name)


def ring(size, thickness, name):
    img = canvas(size)
    d = ImageDraw.Draw(img)
    d.ellipse([0, 0, size * SS - 1, size * SS - 1], fill=WHITE)
    t = thickness * SS
    d.ellipse([t, t, size * SS - 1 - t, size * SS - 1 - t], fill=(255, 255, 255, 0))
    save(img, size, SPRITES, name)


def soft_glow(size, name, folder=SPRITES):
    img = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    px = img.load()
    c = (size - 1) / 2
    for y in range(size):
        for x in range(size):
            r = math.hypot(x - c, y - c) / c
            a = max(0.0, 1.0 - r) ** 2
            px[x, y] = (255, 255, 255, int(a * 255))
    img.save(os.path.join(folder, name))


def rotated_icon(draw_fn, size, angle, name):
    img = canvas(size)
    draw_fn(ImageDraw.Draw(img), size * SS)
    img = img.rotate(angle, resample=Image.BICUBIC, expand=True)
    img = img.crop(img.getbbox())
    # Fit the rotated drawing into the square with a little padding.
    pad = int(size * SS * 0.06)
    side = size * SS - 2 * pad
    scale = side / max(img.width, img.height)
    img = img.resize((max(1, int(img.width * scale)), max(1, int(img.height * scale))), Image.LANCZOS)
    out = canvas(size)
    out.alpha_composite(img, ((size * SS - img.width) // 2, (size * SS - img.height) // 2))
    save(out, size, SPRITES, name)


def draw_brush(d, s):
    cx = s / 2
    # handle
    d.rounded_rectangle([cx - s * 0.055, s * 0.42, cx + s * 0.055, s * 0.95], s * 0.05, fill=WHITE)
    # ferrule
    d.rounded_rectangle([cx - s * 0.12, s * 0.30, cx + s * 0.12, s * 0.43], s * 0.02, fill=WHITE)
    # bristles with a soft tapered tip
    d.polygon([(cx - s * 0.13, s * 0.29), (cx + s * 0.13, s * 0.29), (cx + s * 0.10, s * 0.10), (cx, s * 0.04), (cx - s * 0.10, s * 0.10)], fill=WHITE)
    # gap between ferrule and bristles
    d.rectangle([cx - s * 0.14, s * 0.285, cx + s * 0.14, s * 0.305], fill=(255, 255, 255, 0))


def draw_roller(d, s, sleeve_w=0.30, handle_len=0.42):
    cx = s / 2
    top = s * 0.10
    # sleeve
    d.rounded_rectangle([cx - s * sleeve_w, top, cx + s * sleeve_w, top + s * 0.17], s * 0.07, fill=WHITE)
    # frame: from sleeve end down and back to the centre
    w = s * 0.035
    right = cx + s * sleeve_w + s * 0.06
    d.rectangle([cx + s * sleeve_w - s * 0.02, top + s * 0.07, right, top + s * 0.07 + w], fill=WHITE)
    d.rectangle([right - w, top + s * 0.07, right, top + s * 0.30], fill=WHITE)
    d.rectangle([cx - w / 2, top + s * 0.30 - w, right, top + s * 0.30], fill=WHITE)
    d.rectangle([cx - w / 2, top + s * 0.30 - w, cx + w / 2, top + s * 0.40], fill=WHITE)
    # handle
    d.rounded_rectangle([cx - s * 0.06, top + s * 0.38, cx + s * 0.06, top + s * (0.38 + handle_len)], s * 0.05, fill=WHITE)


def draw_wide_roller(d, s):
    draw_roller(d, s, sleeve_w=0.40, handle_len=0.5)


def draw_drop(d, s):
    cx = s / 2
    d.ellipse([cx - s * 0.30, s * 0.38, cx + s * 0.30, s * 0.92], fill=WHITE)
    d.polygon([(cx, s * 0.06), (cx + s * 0.27, s * 0.55), (cx - s * 0.27, s * 0.55)], fill=WHITE)


def draw_coin(d, s):
    d.ellipse([s * 0.06, s * 0.06, s * 0.94, s * 0.94], fill=WHITE)
    t = s * 0.13
    d.ellipse([t, t, s - t, s - t], fill=(255, 255, 255, 0))
    d.ellipse([t + s * 0.04, t + s * 0.04, s - t - s * 0.04, s - t - s * 0.04], fill=(255, 255, 255, 150))
    # a little paint-drop emboss in the middle
    cx = s / 2
    d.ellipse([cx - s * 0.13, s * 0.44, cx + s * 0.13, s * 0.70], fill=WHITE)
    d.polygon([(cx, s * 0.26), (cx + s * 0.12, s * 0.52), (cx - s * 0.12, s * 0.52)], fill=WHITE)


def draw_lock(d, s):
    cx = s / 2
    w = s * 0.09
    d.rounded_rectangle([cx - s * 0.24, s * 0.12, cx + s * 0.24, s * 0.62], s * 0.24, fill=WHITE)
    d.rounded_rectangle([cx - s * 0.24 + w, s * 0.12 + w, cx + s * 0.24 - w, s * 0.62], s * 0.15, fill=(255, 255, 255, 0))
    d.rounded_rectangle([s * 0.16, s * 0.44, s * 0.84, s * 0.92], s * 0.08, fill=WHITE)
    d.ellipse([cx - s * 0.06, s * 0.58, cx + s * 0.06, s * 0.70], fill=(255, 255, 255, 0))
    d.rectangle([cx - s * 0.025, s * 0.66, cx + s * 0.025, s * 0.78], fill=(255, 255, 255, 0))


def draw_bucket(d, s):
    d.polygon([(s * 0.18, s * 0.30), (s * 0.82, s * 0.30), (s * 0.74, s * 0.92), (s * 0.26, s * 0.92)], fill=WHITE)
    d.rounded_rectangle([s * 0.12, s * 0.24, s * 0.88, s * 0.36], s * 0.05, fill=WHITE)
    d.arc([s * 0.22, s * 0.02, s * 0.78, s * 0.58], 200, 340, fill=WHITE, width=int(s * 0.05))
    d.rectangle([s * 0.24, s * 0.50, s * 0.76, s * 0.58], fill=(255, 255, 255, 0))


def draw_reach(d, s):
    w = s * 0.09
    d.rectangle([s * 0.12, s / 2 - w / 2, s * 0.70, s / 2 + w / 2], fill=WHITE)
    d.polygon([(s * 0.62, s * 0.26), (s * 0.92, s / 2), (s * 0.62, s * 0.74)], fill=WHITE)
    d.rectangle([s * 0.08, s * 0.28, s * 0.14, s * 0.72], fill=WHITE)


def draw_width(d, s):
    w = s * 0.08
    d.rectangle([s * 0.22, s / 2 - w / 2, s * 0.78, s / 2 + w / 2], fill=WHITE)
    d.polygon([(s * 0.30, s * 0.30), (s * 0.06, s / 2), (s * 0.30, s * 0.70)], fill=WHITE)
    d.polygon([(s * 0.70, s * 0.30), (s * 0.94, s / 2), (s * 0.70, s * 0.70)], fill=WHITE)
    d.rounded_rectangle([s * 0.36, s * 0.14, s * 0.64, s * 0.30], s * 0.06, fill=WHITE)
    d.rounded_rectangle([s * 0.36, s * 0.70, s * 0.64, s * 0.86], s * 0.06, fill=WHITE)


def draw_coins_stack(d, s):
    for i, y in enumerate([0.62, 0.46, 0.30]):
        d.ellipse([s * 0.16, s * y, s * 0.84, s * (y + 0.22)], fill=WHITE)
        d.ellipse([s * 0.16, s * (y - 0.05), s * 0.84, s * (y + 0.17)], fill=(255, 255, 255, 0) if i < 2 else WHITE)
        d.ellipse([s * 0.16, s * (y - 0.06), s * 0.84, s * (y + 0.16)], fill=WHITE)
    d.ellipse([s * 0.30, s * 0.22, s * 0.70, s * 0.36], fill=(255, 255, 255, 0))


def draw_bolt(d, s):
    d.polygon([(s * 0.58, s * 0.04), (s * 0.20, s * 0.56), (s * 0.46, s * 0.56), (s * 0.38, s * 0.96), (s * 0.80, s * 0.40), (s * 0.54, s * 0.40)], fill=WHITE)


def icon(draw_fn, size, name):
    img = canvas(size)
    draw_fn(ImageDraw.Draw(img), size * SS)
    save(img, size, SPRITES, name)


# ----------------------------------------------------------------------------- FX textures

def splat(size, name, seed):
    rnd = random.Random(seed)
    img = canvas(size)
    d = ImageDraw.Draw(img)
    s = size * SS
    c = s / 2
    # main blob from a noisy polygon
    pts = []
    n = 28
    for i in range(n):
        a = i / n * math.tau
        r = s * (0.28 + rnd.uniform(-0.04, 0.06))
        pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
    d.polygon(pts, fill=WHITE)
    # satellite droplets
    for _ in range(7):
        a = rnd.uniform(0, math.tau)
        dist = s * rnd.uniform(0.33, 0.46)
        r = s * rnd.uniform(0.025, 0.06)
        x, y = c + math.cos(a) * dist, c + math.sin(a) * dist
        d.ellipse([x - r, y - r, x + r, y + r], fill=WHITE)
    img = img.filter(ImageFilter.GaussianBlur(SS * 0.8))
    save(img, size, FX, name)


def sparkle(size, name):
    img = canvas(size)
    d = ImageDraw.Draw(img)
    s = size * SS
    c = s / 2
    pts = []
    for i in range(8):
        a = i / 8 * math.tau - math.pi / 2
        r = s * (0.48 if i % 2 == 0 else 0.10)
        pts.append((c + math.cos(a) * r, c + math.sin(a) * r))
    d.polygon(pts, fill=WHITE)
    img = img.filter(ImageFilter.GaussianBlur(SS * 0.6))
    save(img, size, FX, name)


# ----------------------------------------------------------------------------- audio

RATE = 44100


def write_wav(name, samples):
    os.makedirs(AUDIO, exist_ok=True)
    peak = max(1e-6, max(abs(x) for x in samples))
    scale = 0.85 / peak
    with wave.open(os.path.join(AUDIO, name), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(RATE)
        w.writeframes(b"".join(struct.pack("<h", int(max(-1, min(1, x * scale)) * 32767)) for x in samples))


def lowpass(samples, cutoff):
    rc = 1.0 / (2 * math.pi * cutoff)
    a = (1.0 / RATE) / (rc + 1.0 / RATE)
    out, y = [], 0.0
    for x in samples:
        y += a * (x - y)
        out.append(y)
    return out


def highpass(samples, cutoff):
    low = lowpass(samples, cutoff)
    return [x - l for x, l in zip(samples, low)]


def paint_loop():
    """A soft, wet swish: band-passed noise with a slow wobble, seamless when looped."""
    rnd = random.Random(3)
    n = int(RATE * 1.6)
    noise = [rnd.uniform(-1, 1) for _ in range(n)]
    band = highpass(lowpass(noise, 2400), 300)
    out = []
    for i, x in enumerate(band):
        t = i / RATE
        wobble = 0.75 + 0.25 * math.sin(t * math.tau * 2.5) * math.sin(t * math.tau * 0.625)
        out.append(x * wobble)
    # crossfade the tail into the head so the loop has no click
    fade = int(RATE * 0.2)
    for i in range(fade):
        k = i / fade
        out[i] = out[i] * k + out[n - fade + i] * (1 - k)
    write_wav("sfx_paint_loop.wav", out[: n - fade])


def refill():
    rnd = random.Random(5)
    n = int(RATE * 0.9)
    out = [0.0] * n
    for b in range(6):
        start = int(RATE * (0.02 + b * 0.12 + rnd.uniform(0, 0.03)))
        f0, f1 = rnd.uniform(380, 520), rnd.uniform(170, 240)
        length = int(RATE * 0.11)
        phase = 0.0
        for i in range(length):
            if start + i >= n:
                break
            k = i / length
            f = f0 + (f1 - f0) * k
            phase += f / RATE * math.tau
            env = math.sin(math.pi * k) ** 2
            out[start + i] += math.sin(phase) * env * (0.9 - b * 0.08)
    write_wav("sfx_refill.wav", out)


def tool_switch():
    n = int(RATE * 0.12)
    out, phase = [], 0.0
    for i in range(n):
        t = i / RATE
        f = 980 - 3200 * t
        phase += f / RATE * math.tau
        out.append(math.sin(phase) * math.exp(-t * 38))
    write_wav("sfx_tool_switch.wav", out)


def bell(freq, t, decay):
    return (math.sin(t * freq * math.tau) + 0.35 * math.sin(t * freq * 2.01 * math.tau) * math.exp(-t * 6)) * math.exp(-t * decay)


def object_done():
    n = int(RATE * 0.8)
    out = []
    for i in range(n):
        t = i / RATE
        s = bell(1318.5, t, 7)
        t2 = t - 0.07
        if t2 > 0:
            s += 0.8 * bell(1975.5, t2, 6)
        out.append(s)
    write_wav("sfx_object_done.wav", out)


def area_complete():
    notes = [523.25, 659.25, 783.99, 1046.5, 1318.5]
    n = int(RATE * 2.4)
    out = [0.0] * n
    for k, f in enumerate(notes):
        start = int(RATE * k * 0.11)
        for i in range(n - start):
            t = i / RATE
            out[start + i] += bell(f, t, 2.2) * (0.8 if k < 4 else 1.0)
    # a soft chord underneath
    for i in range(n):
        t = i / RATE
        env = min(1.0, t * 3) * math.exp(-t * 1.1)
        out[i] += 0.25 * env * sum(math.sin(t * f * math.tau) for f in (261.63, 329.63, 392.0))
    write_wav("sfx_area_complete.wav", out)


def empty():
    rnd = random.Random(9)
    n = int(RATE * 0.35)
    out = []
    phase = 0.0
    for i in range(n):
        t = i / RATE
        f = 150 - 80 * t
        phase += f / RATE * math.tau
        out.append(math.sin(phase) * math.exp(-t * 14) + rnd.uniform(-0.2, 0.2) * math.exp(-t * 40))
    write_wav("sfx_empty.wav", lowpass(out, 1800))


def purchase():
    """Two bright coin dings."""
    n = int(RATE * 0.6)
    out = [0.0] * n
    for start, f in ((0.0, 1568.0), (0.08, 2093.0)):
        s0 = int(RATE * start)
        for i in range(n - s0):
            t = i / RATE
            out[s0 + i] += (math.sin(t * f * math.tau) + 0.4 * math.sin(t * f * 2.76 * math.tau) * math.exp(-t * 20)) * math.exp(-t * 9)
    write_wav("sfx_purchase.wav", out)


def denied():
    """A soft low double-buzz for 'can't do that'."""
    n = int(RATE * 0.3)
    out = []
    for i in range(n):
        t = i / RATE
        gate = 1.0 if (t < 0.11 or 0.15 < t < 0.26) else 0.0
        out.append(gate * (math.sin(t * 180 * math.tau) + 0.5 * math.sin(t * 360 * math.tau)) * math.exp(-t * 6))
    write_wav("sfx_denied.wav", lowpass(out, 1200))


def main():
    rounded(64, 16, "ui_rounded_16.png")
    rounded(128, 40, "ui_rounded_40.png")
    circle(128, "ui_circle.png")
    ring(128, 16, "ui_ring.png")
    soft_glow(256, "ui_glow.png")
    rotated_icon(draw_brush, 128, -40, "icon_brush.png")
    rotated_icon(draw_roller, 128, -30, "icon_roller.png")
    rotated_icon(draw_wide_roller, 128, -30, "icon_wide_roller.png")
    icon(draw_drop, 128, "icon_paint_drop.png")
    icon(draw_coin, 128, "icon_coin.png")
    icon(draw_lock, 128, "icon_lock.png")
    icon(draw_bucket, 128, "icon_tank.png")
    icon(draw_reach, 128, "icon_reach.png")
    icon(draw_width, 128, "icon_width.png")
    icon(draw_coins_stack, 128, "icon_coins.png")
    icon(draw_bolt, 128, "icon_speed.png")

    os.makedirs(FX, exist_ok=True)
    splat(128, "fx_splat.png", 11)
    sparkle(128, "fx_sparkle.png")
    soft_glow(64, "fx_soft_dot.png", FX)

    paint_loop()
    refill()
    tool_switch()
    object_done()
    area_complete()
    empty()
    purchase()
    denied()
    print("UI sprites, FX textures and sounds written to", os.path.normpath(ROOT))


if __name__ == "__main__":
    main()
