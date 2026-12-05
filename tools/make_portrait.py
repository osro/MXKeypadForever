#!/usr/bin/env python3
"""Paint the round window portrait: a WoW-icon-style MX Keypad.

Our own drawing. The shape follows the real device (rounded graphite body,
3x3 LCD keys, two page buttons under the left two columns, a low stand),
but no Logitech photo or logo is used, and the wordmark is left off.

Needs Pillow. Set up once from the project folder:

    python3 -m venv .venv && .venv/bin/pip install Pillow

Then:

    .venv/bin/python tools/make_portrait.py

With --logo it writes docs/curseforge-logo.png (400x400) and
docs/curseforge-logo-512.png instead: the same painting, square, with a gold ring.

Writes addon/MXKeypadForever/Media/KeypadPortrait.tga (256x256, 32-bit) and
docs/portrait-preview.png (the portrait at full size, at ~60 px as in the
game, and inside a gold ring). After changing the TGA, restart WoW fully:
/reload does not load new textures.
"""
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageFilter

S = 1024            # work canvas; downscaled to OUT at the end for smooth edges
OUT = 256
HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
TGA = os.path.join(ROOT, "addon", "MXKeypadForever", "Media", "KeypadPortrait.tga")
PREVIEW = os.path.join(ROOT, "docs", "portrait-preview.png")

# Device geometry on the work canvas, measured from product photos as ratios:
# body ~0.85 wide:tall, keys ~21% of body width, gaps ~3%, page buttons under
# columns 1-2, stand lip below.
BODY_W, BODY_H, BODY_R = 640, 734, 104
KEY, PITCH = 160, 182
KEY_TOP = 56                       # from body top to first key row
BTN_W, BTN_H, BTN_GAP = 164, 64, 18

# Spell colours per key (row by row) and the glyph drawn on each.
KEYS = [
    ((88, 214, 96), "leaf"),       # nature
    ((176, 92, 255), "star"),      # arcane
    ((92, 186, 255), "snow"),      # frost
    ((255, 132, 40), "flame"),     # fire
    ((255, 226, 90), "bolt"),      # lightning
    ((64, 220, 210), "drop"),      # water
    ((255, 200, 70), "sun"),       # holy
    ((150, 110, 255), "moon"),     # shadow / balance
    ((255, 80, 80), "diamond"),    # blood
]


def lerp(a, b, t):
    return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(len(a)))


def rrect_mask(size, box, radius, blur=0):
    m = Image.new("L", size, 0)
    ImageDraw.Draw(m).rounded_rectangle(box, radius=radius, fill=255)
    return m.filter(ImageFilter.GaussianBlur(blur)) if blur else m


def vgradient(size, top, bottom):
    w, h = size
    g = Image.new("RGBA", (1, h))
    for y in range(h):
        g.putpixel((0, y), lerp(top, bottom, y / max(1, h - 1)))
    return g.resize((w, h))


def radial(size, centre, radius, inner, outer, power=1.0):
    w, h = size
    img = Image.new("RGBA", size)
    px = img.load()
    cx, cy = centre
    for y in range(h):
        for x in range(w):
            t = min(1.0, math.hypot(x - cx, y - cy) / radius) ** power
            px[x, y] = lerp(inner, outer, t)
    return img


def noise(size, amount, seed=7):
    rnd = random.Random(seed)
    small = Image.new("L", (size[0] // 8, size[1] // 8))
    small.putdata([128 + rnd.randint(-amount, amount) for _ in range(small.width * small.height)])
    return small.resize(size, Image.BICUBIC).filter(ImageFilter.GaussianBlur(3))


def paste_masked(dst, colour_img, mask):
    dst.alpha_composite(Image.composite(colour_img, Image.new("RGBA", dst.size, (0, 0, 0, 0)), mask))


def fill(size, colour):
    return Image.new("RGBA", size, colour)


# ---- Glyphs (drawn white on a key-sized canvas) ------------------------------

def glyph(name, k):
    g = Image.new("L", (k, k), 0)
    d = ImageDraw.Draw(g)
    c = k / 2
    r = k * 0.30
    if name == "leaf":
        d.ellipse((c - r * 0.55, c - r, c + r * 0.55, c + r), fill=255)
        g = g.rotate(-35, resample=Image.BICUBIC, center=(c, c))
        d = ImageDraw.Draw(g)
        d.line((c - r * 0.6, c + r * 0.8, c + r * 0.45, c - r * 0.65), fill=0, width=max(2, k // 30))
    elif name == "star":
        pts = []
        for i in range(10):
            a = -math.pi / 2 + i * math.pi / 5
            rr = r if i % 2 == 0 else r * 0.42
            pts.append((c + rr * math.cos(a), c + rr * math.sin(a)))
        d.polygon(pts, fill=255)
    elif name == "snow":
        w = max(3, k // 18)
        for i in range(3):
            a = i * math.pi / 3
            dx, dy = r * math.cos(a), r * math.sin(a)
            d.line((c - dx, c - dy, c + dx, c + dy), fill=255, width=w)
            for s in (-1, 1):
                ex, ey = c + s * dx * 0.65, c + s * dy * 0.65
                for b in (-1, 1):
                    bb = a + b * math.pi / 4 + (0 if s > 0 else math.pi)
                    d.line((ex, ey, ex + r * 0.3 * math.cos(bb), ey + r * 0.3 * math.sin(bb)), fill=255, width=w)
    elif name == "flame":
        d.polygon([(c, c - r * 1.05), (c + r * 0.62, c + r * 0.1), (c + r * 0.45, c + r * 0.85),
                   (c - r * 0.45, c + r * 0.85), (c - r * 0.62, c + r * 0.1)], fill=255)
        d.ellipse((c - r * 0.62, c - r * 0.1, c + r * 0.62, c + r * 0.95), fill=255)
        d.ellipse((c - r * 0.25, c + r * 0.25, c + r * 0.25, c + r * 0.8), fill=90)
    elif name == "bolt":
        d.polygon([(c + r * 0.25, c - r), (c - r * 0.55, c + r * 0.1), (c - r * 0.05, c + r * 0.1),
                   (c - r * 0.3, c + r), (c + r * 0.55, c - r * 0.15), (c + r * 0.05, c - r * 0.15)], fill=255)
    elif name == "drop":
        d.ellipse((c - r * 0.6, c - r * 0.1, c + r * 0.6, c + r * 0.95), fill=255)
        d.polygon([(c, c - r), (c + r * 0.55, c + r * 0.25), (c - r * 0.55, c + r * 0.25)], fill=255)
    elif name == "sun":
        d.ellipse((c - r * 0.45, c - r * 0.45, c + r * 0.45, c + r * 0.45), fill=255)
        for i in range(8):
            a = i * math.pi / 4
            d.line((c + r * 0.62 * math.cos(a), c + r * 0.62 * math.sin(a),
                    c + r * math.cos(a), c + r * math.sin(a)), fill=255, width=max(3, k // 16))
    elif name == "moon":
        d.ellipse((c - r * 0.85, c - r * 0.85, c + r * 0.85, c + r * 0.85), fill=255)
        d.ellipse((c - r * 0.45, c - r * 1.05, c + r * 1.05, c + r * 0.55), fill=0)
    elif name == "diamond":
        d.polygon([(c, c - r), (c + r * 0.7, c), (c, c + r), (c - r * 0.7, c)], fill=255)
        d.polygon([(c, c - r * 0.45), (c + r * 0.3, c), (c, c + r * 0.45), (c - r * 0.3, c)], fill=110)
    return g


# ---- The device ----------------------------------------------------------------

def draw_device():
    """Returns the device (body, keys, buttons, stand) on a transparent canvas, plus a glow layer."""
    size = (S, S)
    dev = Image.new("RGBA", size, (0, 0, 0, 0))
    glow = Image.new("RGBA", size, (0, 0, 0, 0))
    bx0 = (S - BODY_W) // 2
    by0 = (S - BODY_H - 40) // 2
    bx1, by1 = bx0 + BODY_W, by0 + BODY_H

    # Stand: a low cradle wider than the body, seen under its bottom edge.
    stand_box = (bx0 + 30, by1 - 40, bx1 - 30, by1 + 34)
    paste_masked(dev, vgradient(size, (70, 66, 66), (26, 24, 26)), rrect_mask(size, stand_box, 30))
    lip = rrect_mask(size, (stand_box[0] + 10, by1 + 6, stand_box[2] - 10, by1 + 16), 6, blur=3)
    paste_masked(dev, fill(size, (230, 170, 110, 110)), lip)

    # Body: graphite gradient, darker rim, top-left bevel highlight, warm rim light on the right.
    body = rrect_mask(size, (bx0, by0, bx1, by1), BODY_R)
    paste_masked(dev, vgradient(size, (74, 76, 84), (30, 31, 36)), body)
    inner = rrect_mask(size, (bx0 + 14, by0 + 14, bx1 - 14, by1 - 14), BODY_R - 14, blur=6)
    paste_masked(dev, vgradient(size, (58, 60, 67), (24, 25, 29)), inner)
    # painterly brush noise on the face
    n = noise(size, 36)
    tex = Image.merge("RGBA", (n, n, n, Image.new("L", size, 40)))
    paste_masked(dev, tex, ImageChops.multiply(inner, Image.new("L", size, 255)))
    # bevel highlight (top-left) and warm rim light (right edge)
    hl = ImageChops.subtract(body, rrect_mask(size, (bx0 + 7, by0 + 9, bx1 + 7, by1 + 9), BODY_R))
    paste_masked(dev, fill(size, (190, 196, 210, 150)), hl.filter(ImageFilter.GaussianBlur(2)))
    rim = ImageChops.subtract(body, rrect_mask(size, (bx0 - 12, by0 - 4, bx1 - 12, by1 - 4), BODY_R))
    paste_masked(dev, fill(size, (255, 170, 90, 200)), rim.filter(ImageFilter.GaussianBlur(3)))

    # Keys: recessed dark bezel, glowing LCD face with a spell glyph, glass shine.
    grid_w = KEY + 2 * PITCH
    kx0 = bx0 + (BODY_W - grid_w) // 2
    ky0 = by0 + KEY_TOP
    for i, (colour, name) in enumerate(KEYS):
        x = kx0 + (i % 3) * PITCH
        y = ky0 + (i // 3) * PITCH
        bez = rrect_mask(size, (x - 9, y - 9, x + KEY + 9, y + KEY + 9), 26)
        paste_masked(dev, fill(size, (10, 10, 13, 255)), bez)
        face_box = (x, y, x + KEY, y + KEY)
        face = rrect_mask(size, face_box, 20)
        # radial light on the LCD face, brightest a little above centre
        tile = Image.new("RGBA", (KEY, KEY))
        tp = tile.load()
        for ty in range(KEY):
            for tx in range(KEY):
                t = min(1.0, math.hypot(tx - KEY * 0.45, ty - KEY * 0.40) / (KEY * 0.78)) ** 1.3
                tp[tx, ty] = lerp(lerp(colour, (255, 255, 255), 0.06), lerp(colour, (6, 4, 10), 0.72), t) + (255,)
        layer = Image.new("RGBA", size, (0, 0, 0, 0))
        layer.paste(tile, (x, y))
        paste_masked(dev, layer, face)
        # glyph: soft dark halo, then bright symbol
        gm = glyph(name, KEY)
        halo = Image.new("L", size, 0)
        halo.paste(gm.filter(ImageFilter.GaussianBlur(7)), (x, y))
        paste_masked(dev, fill(size, lerp(colour, (0, 0, 0), 0.7) + (200,)), ImageChops.multiply(halo, face))
        sym = Image.new("L", size, 0)
        sym.paste(gm, (x, y))
        paste_masked(dev, fill(size, lerp(colour, (255, 255, 255), 0.75) + (255,)), ImageChops.multiply(sym, face))
        # glass shine across the top of the key
        shine = rrect_mask(size, (x + 8, y + 6, x + KEY - 8, y + KEY * 0.42), 16, blur=5)
        paste_masked(dev, fill(size, (255, 255, 255, 55)), ImageChops.multiply(shine, face))
        # glow spill
        paste_masked(glow, fill(size, colour + (255,)), face)

    # Two page buttons under the first two columns.
    btn_y = ky0 + 3 * PITCH - 4
    for j in range(2):
        x = kx0 + j * (BTN_W + BTN_GAP)
        box = (x, btn_y, x + BTN_W, btn_y + BTN_H)
        paste_masked(dev, fill(size, (8, 8, 10, 255)), rrect_mask(size, (box[0] - 4, box[1] - 4, box[2] + 4, box[3] + 4), 26))
        paste_masked(dev, vgradient(size, (66, 68, 76), (30, 31, 36)), rrect_mask(size, box, 22))
        paste_masked(dev, fill(size, (200, 205, 220, 70)), rrect_mask(size, (box[0] + 8, box[1] + 5, box[2] - 8, box[1] + 18), 8, blur=3))

    return dev, glow


def tilt(img, amount=0.07):
    """Lean the top back a little (top edge narrower) for a 3/4 feel."""
    w, h = img.size
    d = w * amount
    # PIL perspective coefficients map output -> input; solve from 4 point pairs.
    src = [(0, 0), (w, 0), (w, h), (0, h)]
    dst = [(d, 0), (w - d, 0), (w, h), (0, h)]
    return img.transform(img.size, Image.PERSPECTIVE, _coeffs(dst, src), Image.BICUBIC)


def _coeffs(pa, pb):
    rows = []
    for (x, y), (u, v) in zip(pa, pb):
        rows.append([x, y, 1, 0, 0, 0, -u * x, -u * y, u])
        rows.append([0, 0, 0, x, y, 1, -v * x, -v * y, v])
    # Gaussian elimination for 8 unknowns
    n = 8
    for col in range(n):
        piv = max(range(col, len(rows)), key=lambda r: abs(rows[r][col]))
        rows[col], rows[piv] = rows[piv], rows[col]
        for r in range(len(rows)):
            if r != col and rows[r][col]:
                f = rows[r][col] / rows[col][col]
                rows[r] = [a - f * b for a, b in zip(rows[r], rows[col])]
    return [rows[i][8] / rows[i][i] for i in range(n)]


def paint(logo=False):
    size = (S, S)
    c = S / 2

    # Background: dark, warm arcane glow behind the device, strong vignette.
    bg = radial((S // 4, S // 4), (S / 8, S / 8 - 8), S / 8, (150, 92, 48, 255), (14, 10, 12, 255), 0.9).resize(size, Image.BICUBIC)
    swirl = radial((S // 4, S // 4), (S / 8 + 30, S / 8 + 34), S / 9, (110, 60, 190, 255), (0, 0, 0, 255), 1.3).resize(size, Image.BICUBIC)
    bg = ImageChops.screen(bg, swirl.point(lambda v: int(v * 0.5)))
    n = noise(size, 26, seed=3)
    bg = ImageChops.overlay(bg.convert("RGB"), Image.merge("RGB", (n, n, n))).convert("RGBA")

    dev, glow = draw_device()
    dev, glow = tilt(dev), tilt(glow)

    # Shadow under the device
    alpha = dev.split()[3]
    shadow = Image.new("L", size, 0)
    shadow.paste(alpha, (0, 30))
    shadow = shadow.filter(ImageFilter.GaussianBlur(34)).point(lambda v: int(v * 0.45))
    bg.paste((0, 0, 0, 255), (0, 0), shadow)

    # Warm halo behind the device, like spell light from behind
    halo = alpha.filter(ImageFilter.GaussianBlur(60))
    bg = ImageChops.screen(bg, Image.merge("RGBA", (halo.point(lambda v: int(v * 0.75)), halo.point(lambda v: int(v * 0.42)),
                                                    halo.point(lambda v: int(v * 0.18)), Image.new("L", size, 255))))

    # Coloured glow from the keys onto the surroundings
    g = glow.filter(ImageFilter.GaussianBlur(40))
    bg = ImageChops.screen(bg, Image.merge("RGBA", (*g.split()[:3], Image.new("L", size, 255))).point(lambda v: int(v * 0.8)))
    bg.alpha_composite(dev)
    # a little bloom on the keys themselves
    bloom = glow.filter(ImageFilter.GaussianBlur(10))
    bg = ImageChops.screen(bg, Image.merge("RGBA", (*bloom.split()[:3], Image.new("L", size, 255))).point(lambda v: int(v * 0.45)))

    # Vignette and round cut-out (the game's gold ring sits on top of the edge).
    vig = radial((S // 4, S // 4), (S / 8, S / 8), S / 8, (255, 255, 255, 255), (60, 50, 50, 255), 2.8).resize(size, Image.BICUBIC)
    bg = ImageChops.multiply(bg, vig)
    if logo:
        return logo_frame(bg)
    mask = Image.new("L", size, 0)
    ImageDraw.Draw(mask).ellipse((4, 4, S - 4, S - 4), fill=255)
    bg.putalpha(mask)

    # Final: shrink with a slight sharpen so it reads at ~60 px.
    out = bg.resize((OUT, OUT), Image.LANCZOS)
    rgb = out.convert("RGB").filter(ImageFilter.UnsharpMask(radius=1.2, percent=60, threshold=2))
    rgb.putalpha(out.split()[3])
    return rgb


def logo_frame(bg):
    """Square project logo (CurseForge): the full-bleed painting with darker
    corners and a gold ring, like the game's portrait frames. Our own art only."""
    size = (S, S)
    out = bg.convert("RGB")
    corners = radial((S // 4, S // 4), (S / 8, S / 8), S / 8, (255, 255, 255, 255), (20, 16, 16, 255), 2.2).resize(size, Image.BICUBIC)
    out = ImageChops.multiply(out, corners.convert("RGB"))
    d = ImageDraw.Draw(out)
    m = S * 0.035
    d.ellipse((m - 10, m - 10, S - m + 10, S - m + 10), outline=(40, 28, 12), width=30)
    d.ellipse((m, m, S - m, S - m), outline=(212, 170, 72), width=18)
    d.ellipse((m + 16, m + 16, S - m - 16, S - m - 16), outline=(120, 86, 34), width=6)
    d.ellipse((m + 4, m + 4, S - m - 4, S - m - 4), outline=(255, 228, 150), width=3)
    return out


def write_logos():
    big = paint(logo=True)
    for px, name in ((400, "curseforge-logo.png"), (512, "curseforge-logo-512.png")):
        img = big.resize((px, px), Image.LANCZOS).filter(ImageFilter.UnsharpMask(radius=1.0, percent=50, threshold=2))
        path = os.path.join(ROOT, "docs", name)
        img.save(path)
        print("wrote", path)


def preview(img):
    """Full size, game size (~60 px) and a mock gold ring, side by side."""
    pad = 24
    sheet = Image.new("RGBA", (OUT + 120 + 160 + pad * 4, OUT + pad * 2), (34, 28, 24, 255))
    sheet.alpha_composite(img, (pad, pad))
    small = img.resize((60, 60), Image.LANCZOS)
    sheet.alpha_composite(small, (OUT + pad * 2, pad + OUT // 2 - 30))
    ring = img.resize((140, 140), Image.LANCZOS)
    rx, ry = OUT + 120 + pad * 3, pad + OUT // 2 - 80
    d = ImageDraw.Draw(sheet)
    d.ellipse((rx - 4, ry - 4, rx + 156, ry + 156), fill=(60, 44, 20, 255))
    sheet.alpha_composite(ring, (rx + 10, ry + 10))
    d.ellipse((rx, ry, rx + 152, ry + 152), outline=(212, 170, 72, 255), width=8)
    d.ellipse((rx + 6, ry + 6, rx + 146, ry + 146), outline=(110, 80, 30, 255), width=3)
    return sheet


def write_tga(path, img):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.convert("RGBA").save(path, format="TGA", compression=None)


def main():
    if "--logo" in __import__("sys").argv:
        write_logos()
        return
    img = paint()
    write_tga(TGA, img)
    os.makedirs(os.path.dirname(PREVIEW), exist_ok=True)
    preview(img).save(PREVIEW)
    print("wrote", TGA)
    print("wrote", PREVIEW)


if __name__ == "__main__":
    main()
