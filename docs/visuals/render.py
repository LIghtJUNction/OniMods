#!/usr/bin/env python3
"""OniMods, illustrated guide 1.0.0. Python 3 + Pillow + DejaVu Sans.

python render.py OUTPUT_DIR [SCENE ...] renders the requested loops.
These original diagrams illustrate concepts. They use no ONI game assets.
"""

from functools import lru_cache
from math import pi, cos, sin, sqrt
from pathlib import Path
import sys

from PIL import Image, ImageDraw, ImageFont, ImageColor

W, H, S = 1200, 336, 2
BG = "#101115"
PAPER = "#F6F4EC"
MUTE = "#ACADB5"
DIM = "#424550"
ORANGE = "#FF6437"
PEACH = "#FFBB89"
BLUE = "#65E8D2"
NAVY = "#1C414B"
SLATE = "#262735"
LILAC = "#AD92FF"
GOLD = "#FFCF59"
MOSS = "#BAE377"
ROCK = "#594157"
SOIL = "#966156"
TILE = "#CDD1C8"
BRICK = "#512B28"


def unit(x):
    return min(1, max(0, x))


def ease(t, start, end):
    u = unit((t - start) / (end - start))
    return u * u * (3 - 2 * u)


def mix(a, b, u):
    return tuple(
        round(x + (y - x) * unit(u))
        for x, y in zip(ImageColor.getrgb(a), ImageColor.getrgb(b))
    )


def point(x, y):
    return round(S * x), round(S * y)


@lru_cache(None)
def font(size, face):
    name = (
        "DejaVuSans"
        + ("Mono" if "m" in face else "")
        + ("-Bold" if "b" in face else "")
    )
    return ImageFont.truetype(
        name + ".ttf", size * S, layout_engine=ImageFont.Layout.BASIC
    )


class Canvas:
    def __init__(self, bg=BG, w=W, h=H):
        self.image = Image.new("RGB", (w * S, h * S), bg)
        self.pen = ImageDraw.Draw(self.image)

    def label(self, x, y, value, size, color=PAPER, face="mb", anchor="mm"):
        self.pen.text(point(x, y), value, color, font(size, face), anchor=anchor)

    def box(self, x, y, w, h, radius, fill, outline=None, stroke=2):
        self.pen.rounded_rectangle(
            [point(x, y), point(x + w, y + h)],
            round(S * radius),
            fill,
            outline,
            round(stroke * S),
        )

    def line(self, pts, color, width=3):
        self.pen.line(
            [point(x, y) for x, y in pts], color, round(S * width), joint="curve"
        )

    def poly(self, pts, color):
        self.pen.polygon([point(x, y) for x, y in pts], color)

    def dot(self, x, y, r, color):
        if r > 0:
            self.pen.ellipse([point(x - r, y - r), point(x + r, y + r)], color)

    def check(self, x, y, radius, color=BG):
        self.line(
            [
                (x - radius * 0.47, y),
                (x - radius * 0.12, y + radius * 0.34),
                (x + radius * 0.5, y - radius * 0.35),
            ],
            color,
            max(2, radius * 0.15),
        )

    def frame(self):
        w, h = self.image.size
        return self.image.resize((w // S, h // S), Image.Resampling.LANCZOS)

    def ring(self, x, y, r, color, width=3, start=0, end=360):
        self.pen.arc(
            [point(x - r, y - r), point(x + r, y + r)],
            start,
            end,
            color,
            round(width * S),
        )


def stars(c, w, h, n=45):
    for i in range(n):
        x, y = (i * 233 + 17) % w, (i * i * 11 + i * 73 + 32) % h
        if i % 7:
            c.dot(x, y, 1.2 + (i % 3) * 0.38, DIM if i % 3 else MUTE)
        else:
            c.poly(
                [
                    (x - 6, y),
                    (x - 1, y - 1),
                    (x, y - 7),
                    (x + 1, y - 1),
                    (x + 6, y),
                    (x + 1, y + 1),
                    (x, y + 7),
                    (x - 1, y + 1),
                ],
                MUTE,
            )


def sprout(c, x, y, f, k=1):
    # Opposite leaves, tied to one stem.
    def pt(a, b):
        return x + k * (a + b * f * 0.1), y - k * b

    c.line([pt(0, 0), pt(0, 35)], MOSS, 4 * k)
    for a, b in [(-1, 9), (1, 18), (-1, 28)]:
        c.poly(
            [
                pt(0, b),
                pt(a * 14, b + 2),
                pt(a * 24, b + 16),
                pt(a * 11, b + 16),
                pt(a * 4, b + 12),
            ],
            MOSS,
        )


def dome(c, x, y, r, t):
    # Section through a terrarium, with two strata of basalt under the floor.
    c.dot(x, y, r + 8, BG)
    c.dot(x, y, r, NAVY)
    for a, b in [(-0.69, 0.28), (0.49, 0.4), (0.17, 0.54), (-0.43, 0.57)]:
        c.dot(x + a * r, y - b * r, 2.5, PAPER)
    for a, b in [
        (-1, 0),
        (-0.76, -0.17),
        (-0.52, -0.05),
        (-0.4, -0.11),
        (0.05, 0),
        (0.44, -0.17),
        (0.76, -0.12),
        (0.93, 0),
    ]:
        c.dot(x + a * r * 0.91, y + b * r, r * 0.065, BLUE)
    c.poly(
        [(x + r * cos(i * pi / 32), y + r * sin(i * pi / 32)) for i in range(33)], ROCK
    )
    c.poly(
        [(x + r * cos(i * pi / 32), y + r * sin(i * pi / 32)) for i in range(5, 28)],
        BRICK,
    )
    c.line(
        [
            (x - r * 0.89, y + r * 0.38),
            (x - r * 0.33, y + r * 0.29),
            (x + 0.09 * r, y + 0.5 * r),
            (x + 0.48 * r, y + r * 0.41),
            (x + r * 0.78, y + r * 0.58),
        ],
        SOIL,
        7,
    )
    c.line([(x - r, y), (x + r, y)], PAPER, 6)
    c.ring(x, y, r, PAPER, 6)
    c.ring(x, y, r * 0.86, PAPER, 3, 208, 249)
    k = r / 115
    c.box(x - 28 * k, y - 16 * k, 56 * k, 14 * k, 4 * k, ORANGE)
    sprout(c, x, y - 16 * k, sin(2 * pi * t), k * 1.3)
    for i in range(6):
        a = 2 * pi * (t + i / 6)
        c.dot(
            x + r * 0.68 * cos(a),
            y + r * 0.68 * sin(a),
            5 if i % 2 else 3,
            PEACH if sin(a) > 0 else BLUE,
        )


def colony(t):
    c = Canvas()
    stars(c, W, H)
    # A scan travels along the surface and identifies a pocket of breathable gas.
    for i in range(13):
        x = 54 + i * 46
        for j in range([3, 2, 2, 1, 1, 1, 1, 1, 2, 2, 3, 3, 4][i]):
            y = 318 - j * 45
            c.box(x, y - 40, 42, 42, 8, [ROCK, SOIL, BRICK][(i + 2 * j) % 3])
            c.line([(x + 6, y - 30), (x + 12, y - 34), (x + 22, y - 34)], BG, 2)
    c.box(142, 223, 306, 13, 4, PAPER)
    for x in [158, 430]:
        c.line([(x, 237), (x, 276)], PAPER, 5)
    for i in range(3):
        c.box(171 + 58 * i, 202, 48, 20, 4, ORANGE)
        sprout(c, 195 + i * 58, 202, sin(2 * pi * t + i), 0.85 + i * 0.12)
    for x in (365, 410):
        c.line([(x, 79), (x, 221)], PAPER, 5)
    for j in range(7):
        c.line([(365, 88 + j * 20), (410, 88 + j * 20)], PAPER, 4)
    c.box(318, 75, 184, 11, 4, PAPER)
    for x in (466, 506, 546):
        c.line([(x, 181), (x, 133), (x + 17, 116)], MUTE, 4)
    for i in range(26):
        x = 80 + (i * 81) % 270
        u = (i * 0.618 + t) % 1
        y = 43 + 111 * (1 - u)
        c.dot(x, y, 5 * sin(pi * u), BLUE)
    # A vertical sweep couples the air pocket to the meter.
    back = 1 - ease(t, 0.76, 0.96)
    p = ease(t, 0.03, 0.49) * back
    scan = 104 + 453 * p
    c.line([(scan, 29), (scan, 315)], BLUE, 3)
    c.poly([(scan - 8, 24), (scan, 39), (scan + 8, 24)], BLUE)
    for i in range(3):
        c.ring(587, 151, 45 + 21 * i, BLUE if p > 0.66 + 0.1 * i else DIM, 5, -39, 39)
    c.box(754, 47, 346, 242, 39, BG, PAPER, 7)
    c.label(927, 140, "O₂", 116, BLUE, "b")
    for i in range(13):
        a = (0.25 + 0.75 * (sin(i * 0.86 + 2 * pi * t) ** 2)) * (0.2 + p * 0.8) * 44
        c.box(801 + i * 20, 245 - a, 12, a, 4, BLUE if i < 11 else ORANGE)
    return c.frame()


def online(t):
    c = Canvas()
    stars(c, W, H)
    dome(c, 203, 190, 111, t)
    dome(c, 997, 190, 111, t + 0.5)
    for i in range(34):
        c.dot(351 + i * 15, 189, 2.2, DIM)
    for j, (msg, shade, dirn) in enumerate([("Hi!", PAPER, 1), ("o7", GOLD, -1)]):
        u = (t - j * 0.5) % 1
        x = 600 + dirn * (-200 + 400 * ease(u, 0.07, 0.46))
        y = 112 - 27 * sin(pi * ease(u, 0.07, 0.46))
        k = ease(u, 0, 0.066) - ease(u, 0.50, 0.58)
        if k < 0.01:
            continue
        c.box(x - 76 * k, y - 41 * k, 152 * k, 82 * k, 23 * k, shade)
        c.poly(
            [
                (x - dirn * 47 * k, y + 33 * k),
                (x - dirn * 47 * k, y + 62 * k),
                (x - dirn * 11 * k, y + 33 * k),
            ],
            shade,
        )
        c.label(x, y, msg, max(1, round(48 * k)), BG, "b")
        c.dot(x, 189, k * 8, shade)
    c.label(600, 250, "Ctrl + T", 46, PAPER, "mb")
    return c.frame()


def order(t, name):
    c = Canvas(PAPER)
    colors = {"OniMcp": BLUE, "OniOnline": GOLD, "CycleTrim": ORANGE, "Mod": LILAC}
    for i, (label, color) in enumerate([("Jlib", LILAC), (name, colors[name])]):
        y = 104 + 129 * i
        p = ease(t, 0.035 + i * 0.23, 0.17 + i * 0.23) - ease(
            t, 0.81 + 0.08 * (1 - i), 0.91 + 0.08 * (1 - i)
        )
        c.label(133, y, "0" + str(i + 1), 47, BG)
        x = 204 + 18 * p
        c.box(x, y - 53, 538, 106, 15, BG)
        c.label(x + 40, y, label, 54, PAPER, "b", "lm")
        c.ring(x + 476, y, 31, color, 5)
        if p:
            c.dot(x + 476, y, 31 * p, color)
            c.check(x + 476, y, 31 * p)
    # The second item becomes ready before the restart loop.
    p = ease(t, 0.42, 0.72) * (1 - ease(t, 0.83, 0.99))
    c.ring(965, 168, 92, DIM, 12, -66, 210)
    if p > 0:
        c.ring(965, 168, 92, ORANGE, 13, -66, -66 + 276 * p)
    c.poly([(870, 136), (908, 107), (907, 154)], BG)
    c.line([(965, 125), (965, 169)], BG, 11)
    c.ring(965, 172, 44, BG, 10, -56, 237)
    return c.frame()


def connect(t):
    c = Canvas()
    c.label(600, 256, "http://localhost:8788/mcp/", 61, PAPER)
    # Plug follows the cord. A signal reaches the other end only after contact.
    p = ease(t, 0.075, 0.31) - ease(t, 0.805, 0.98)
    for i in range(2):
        left = 200 if i == 0 else 686
        right = 425 + 100 * p if i == 0 else 995
        path = [
            (
                left + (right - left) * j / 128,
                108 + (1 if i == 0 else -1) * 25 * sin(j * pi / 64),
            )
            for j in range(129)
        ]
        c.line(path, DIM, 13)
        size = round(ease(t, 0.34 + i * 0.18, 0.50 + i * 0.18) * 128)
        if size > 0 and p > 0.98:
            c.line(path[: size + 1], BLUE, 10)
    c.box(71, 51, 157, 115, 28, PAPER)
    c.label(149, 108, "AI", 61, BG, "b")
    c.box(975, 51, 166, 115, 28, BLUE if 0.65 < t < 0.81 else PAPER)
    c.label(1058, 108, "ONI", 56, BG, "b")
    x = 396 + 100 * p
    for y in [88, 127]:
        c.box(x + 70, y - 7, 61, 14, 4, GOLD)
    c.box(x, 65, 96, 86, 13, BLUE)
    c.box(x - 17, 85, 29, 46, 7, BLUE)
    c.box(599, 52, 106, 112, 18, ORANGE)
    for i in range(3):
        c.box(625 + i * 17, 85, 6, 46, 3, BG)
    return c.frame()


def circuits(c, x, y, size, t):
    # One bus fans out to three optional consumer sockets.
    for k, col in enumerate([BLUE, GOLD, ORANGE]):
        yy = (k - 1) * size
        for j in range(2):
            path = [
                (x, y),
                (x + size * 0.8, y),
                (x + size * 1.35, y + yy),
                (x + size * 2.5, y + yy),
            ]
            u = ease(t, 0.055 + k * 0.07, 0.48 + k * 0.07) - ease(t, 0.79, 0.99)
            if not j:
                c.line(path, DIM, 7)
            else:
                i = min(2, int(3 * u))
                f = 3 * u - i
                xx = path[i][0] * (1 - f) + path[i + 1][0] * f
                ay = path[i][1] * (1 - f) + path[i + 1][1] * f
                c.line(path[: i + 1] + [(xx, ay)], col, 5)
                c.dot(xx, ay, 7, col)
        c.dot(x + size * 2.5, y + yy, 11, col if u > 0.99 else DIM)


def jlib(t):
    c = Canvas()
    circuits(c, 395, 168, 102, t)
    for i in range(5):
        for x in [112, 390]:
            c.box(x, 92 + i * 34, 50, 14, 4, PAPER)
    c.box(145, 47, 265, 242, 24, LILAC)
    c.box(155, 57, 245, 222, 15, BG)
    c.dot(181, 83, 6, LILAC)
    c.label(277, 166, "Jlib", 71, PAPER, "b")
    for i, (label, color) in enumerate(
        zip(["OniMcp", "OniOnline", "CycleTrim"], [BLUE, GOLD, ORANGE])
    ):
        y = 66 + 102 * i
        p = ease(t, 0.44 + i * 0.07, 0.52 + i * 0.07) - ease(t, 0.79, 0.96)
        c.label(696, y, label, 51, mix(PAPER, color, p), "b", "lm")
    return c.frame()


def gas(c, x, y, size, t, count=21):
    # Two distinct kinds of particles occupy a single highlighted cell.
    for i in range(count):
        a = i * 2.4 + 2 * pi * t * (1 if i % 2 else -1)
        rad = size * (0.085 + 0.35 * sqrt((i + 0.3) / count))
        px = x + rad * cos(a)
        py = y + rad * sin(a)
        b = size * 0.031
        if i % 3:
            c.dot(px, py, b, BLUE)
        else:
            c.ring(px, py, b * 1.28, ORANGE, max(2, b * 0.54))


def mixcell(t):
    c = Canvas()
    for i in range(5):
        for j in range(3):
            x, y = 95 + i * 91, 79 + j * 91
            if (i, j) == (2, 1):
                continue
            c.box(
                x - 41,
                y - 41,
                82,
                82,
                10,
                NAVY if j == 0 or (j == 1 and i < 3) else BRICK,
            )
            c.dot(x, y, 8, BLUE if j == 0 or (j == 1 and i < 3) else ORANGE)
    for dy in [-1, 1]:
        c.line([(317, 168 + dy * 41), (674, 168 + dy * 127)], DIM, 2)
    c.box(231, 124, 92, 92, 10, BG, PAPER, 4)
    c.dot(277, 151, 10, BLUE)
    c.ring(277, 189, 12, ORANGE, 6)
    c.box(638, 33, 270, 270, 29, BG, PAPER, 6)
    gas(c, 773, 168, 247, t, 20)
    for j, (col, label) in enumerate([(BLUE, "O₂"), (ORANGE, "CO₂")]):
        y = 108 + j * 120
        if j:
            c.ring(969, y, 13, col, 6)
        else:
            c.dot(969, y, 12, col)
        c.label(1005, y, label, 57, col, "b", "lm")
    # Magnification callout has a travelling pair of pulses.
    for side in [-1, 1]:
        q = unit((t - 0.01) * 1.60)
        c.dot(320 + 320 * q, 168 + side * (42 + 77 * q), 6 * sin(pi * q), PAPER)
    return c.frame()


def save(t):
    c = Canvas(PAPER)
    p = ease(t, 0.06, 0.6) - ease(t, 0.79, 0.99)
    for i in range(2):
        x = 231 + i * 738
        ink = BG if not i else mix(MUTE, BG, p)
        c.box(x - 77, 43, 154, 154, 14, ink)
        c.box(x - 47, 42, 94, 58, 5, PAPER)
        c.box(x + 16, 46, 19, 44, 1, ink)
        c.box(x - 49, 130, 98, 67, 4, PAPER)
        for j in range(2):
            c.box(x - 31, 147 + j * 20, 62 if not j else 39, 6, 2, ink)
        if i:
            c.dot(x + 73, 177, 32 * p, ORANGE)
            if p > 0.18:
                c.check(x + 73, 177, 32 * p)
        else:
            c.box(x + 47, 137, 43, 61, 22, PAPER, BG, 7)
            c.box(x + 35, 165, 66, 51, 9, GOLD, BG, 5)
            c.dot(x + 68, 189, 7, BG)
        c.label(x, 261, "TEST.sav" if i else "BASE.sav", 50, ink)
    for i in range(5):
        q = unit(1.7 * t - i * 0.095)
        x = 373 + 449 * q
        a = sin(pi * q)
        if a > 0.01:
            c.box(x - 10, 110 - a * 37, 20, 20 + 74 * a, 9, ORANGE)
    c.line([(375, 224), (817, 224)], BG, 5)
    c.line([(791, 202), (817, 224), (791, 246)], BG, 6)
    return c.frame()


def cover(t, mod):
    c = Canvas(BG, 560, 560)
    accent = {"OniMcp": BLUE, "Jlib": LILAC, "OniOnline": GOLD, "CycleTrim": ORANGE}[
        mod
    ]
    stars(c, 560, 356, 25)
    if mod == "OniMcp":
        dome(c, 280, 206, 136, t)
        # Scanner with four indexing corners.
        for a in [-1, 1]:
            for b in [-1, 1]:
                x, y = 280 + 187 * a, 206 + 157 * b
                c.line([(x - 41 * a, y), (x, y), (x, y - 41 * b)], BLUE, 10)
        x = 280 + 166 * sin(2 * pi * t)
        c.line([(x, 45), (x, 367)], BLUE, 5)
        c.dot(x, 206, 9, BLUE)
    elif mod == "Jlib":
        for i in range(6):
            for x in (95, 401):
                c.box(x, 85 + i * 46, 64, 18, 6, PAPER)
        c.box(136, 45, 288, 326, 29, LILAC)
        c.box(148, 57, 264, 302, 19, BG)
        for i, col in enumerate([BLUE, GOLD, ORANGE]):
            y = 119 + i * 87
            c.box(183, y - 23, 194, 46, 8, SLATE)
            p = (1 + sin(2 * pi * t - i * 1.4)) * 0.5
            c.box(183, y - 23, 47 + 147 * p, 46, 8, col)
    elif mod == "OniOnline":
        dome(c, 156, 234, 106, t)
        dome(c, 404, 234, 106, t + 0.5)
        for i, (x, ink) in enumerate([(130, PAPER), (430, GOLD)]):
            u = (t + i * 0.5) % 1
            y = 77 - 9 * sin(2 * pi * u)
            c.box(x - 77, y - 42, 154, 84, 24, ink)
            c.poly([(x - 20, y + 38), (x + 15, y + 61), (x + 14, y + 38)], ink)
            for k in range(3):
                c.dot(x - 35 + k * 35, y - 9 * sin(pi * unit(4 * u - 0.4 * k)), 10, BG)
        c.line([(215, 76), (345, 76)], DIM, 3)
        q = ease(t % 0.5, 0, 0.5)
        c.dot(215 + 130 * (q if t < 0.5 else 1 - q), 76, 9, GOLD)
    elif mod == "CycleTrim":
        c.box(114, 40, 332, 332, 38, BG, PAPER, 10)
        gas(c, 280, 206, 315, t, 21)
        for i in range(3):
            for x, col in [(50, ORANGE), (475, BLUE)]:
                c.box(x, 81 + i * 97, 36, 58, 10, col)
    c.label(
        280,
        456,
        mod,
        {"Jlib": 104, "OniMcp": 93, "OniOnline": 82, "CycleTrim": 81}[mod],
        PAPER,
        "b",
    )
    c.box(205, 531, 150, 7, 3, accent)
    return c.frame()


SCENES = {
    "colony": (colony, 84),
    "connect": (connect, 82),
    "chat": (online, 96),
    "mixture": (mixcell, 90),
    "copy": (save, 77),
    "library": (jlib, 78),
}
for key in ["OniMcp", "OniOnline", "CycleTrim", "Jlib"]:
    label = "Mod" if key == "Jlib" else key
    SCENES["order-" + key] = (lambda t, n=label: order(t, n), 77)
    SCENES["cover-" + key] = (lambda t, n=key: cover(t, n), 80)


def palette():
    shades = [
        PAPER,
        BG,
        BLUE,
        GOLD,
        LILAC,
        ORANGE,
        MOSS,
        ROCK,
        SOIL,
        BRICK,
        SLATE,
        TILE,
        PEACH,
        NAVY,
        MUTE,
        DIM,
    ]
    rgb = [ImageColor.getrgb(color) for color in shades]
    for a, b, n in [
        (BG, PAPER, 26),
        (MUTE, BG, 7),
        (GOLD, PAPER, 5),
        (ORANGE, PAPER, 11),
        (BLUE, PAPER, 7),
        (PAPER, MUTE, 8),
        (NAVY, PAPER, 6),
        (BLUE, NAVY, 7),
        (BG, LILAC, 11),
        (DIM, BLUE, 7),
        (ORANGE, BRICK, 7),
    ] + [(BG, b, 10) for b in shades[2:]]:
        for i in range(1, n):
            v = mix(a, b, i / n)
            if v not in rgb:
                rgb.append(v)
    pal = Image.new("P", (1, 1))
    pal.putpalette([v for col in rgb for v in col])
    return pal


def render(target, name):
    scene, count = SCENES[name]
    pal = palette()
    frames = [
        scene(i / count).quantize(palette=pal, dither=Image.Dither.NONE)
        for i in range(count)
    ]
    path = target / (name + ".gif")
    frames[0].save(
        path,
        save_all=True,
        append_images=frames[1:],
        duration=60,
        disposal=1,
        loop=0,
        optimize=True,
    )
    print(name, path.stat().st_size, flush=True)


if __name__ == "__main__":
    target = Path(sys.argv[1])
    target.mkdir(exist_ok=True, parents=True)
    for key in sys.argv[2:] or SCENES:
        render(target, key)
