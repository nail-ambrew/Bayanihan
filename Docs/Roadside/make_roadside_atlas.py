#!/usr/bin/env python3
"""Draws the roadside texture sheet: hollow blocks, roofing sheets, concrete, kerb paint, wood.

Everything is computed here from noise, so there is no photograph in it. Usage, from the project folder:
    python3 Docs/Roadside/make_roadside_atlas.py [folder]      (default Assets/Art/Textures)
Writes Roadside_Color.png and Roadside_Normal.png. The width is 3.2 m and repeats; the bands are stacked upwards in the
order of BANDS, each with PAD pixels of itself either side. RoadsideMesh.cs holds the same table: change both together.
"""
import math, random, struct, sys, zlib

W, H, PAD = 1024, 2048, 4
BANDS = [("block", 704), ("blue", 192), ("green", 192), ("zinc", 192), ("rust", 192),
         ("concrete", 192), ("yellow", 96), ("dark", 48), ("wood", 96), ("bark", 64)]
assert sum(h for _, h in BANDS) + 2 * PAD * len(BANDS) == H

rng = random.Random(41)
N = 256
GRID = [[rng.random() for _ in range(N)] for _ in range(N)]


def noise(x, y, px, py):
    """Smooth noise, px cells across the sheet's width (so it tiles); y is in cells, py picks another patch of it."""
    x = x * px / W
    xi, yi = math.floor(x), math.floor(y)
    fx, fy = x - xi, y - yi
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    x0, x1, y0, y1 = xi % px % N, (xi + 1) % px % N, (yi + py) % N, (yi + 1 + py) % N
    a, b = GRID[y0], GRID[y1]
    return (a[x0] * (1 - fx) + a[x1] * fx) * (1 - fy) + (b[x0] * (1 - fx) + b[x1] * fx) * fy


def step(a, b, v):
    t = min(1.0, max(0.0, (v - a) / (b - a)))
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def scale(c, k):
    return tuple(p * k for p in c)


def block(x, y, h):
    """Hollow blocks 40 x 20 cm in running bond, mortar squeezed out of the beds."""
    course = 64
    row = int(y // course)
    ragged = (noise(x, y / 9, 114, 3) - 0.5) * 7
    shift = 64 if row % 2 else 0
    bx = (x + shift) % 128
    by = y - row * course
    col = int(((x + shift) % W) // 128)
    bed = min(by, course - by) + ragged
    head = min(bx, 128 - bx) + ragged * 0.7
    mortar = 1 - min(step(3.0, 6.5, bed), step(2.0, 4.5, head))
    tone = 0.90 + 0.16 * GRID[(row * 7) % N][(col * 13 + 5) % N]
    grain = noise(x, y / 3, 341, 60) * 0.10 + noise(x, y / 40, 32, 90) * 0.14
    pit = step(0.86, 0.94, noise(x, y / 4, 256, 150))
    c = scale((0.69, 0.665, 0.60), tone - 0.12 + grain)
    c = mix(c, scale(c, 0.6), pit * 0.7)
    c = mix(c, scale((0.40, 0.385, 0.35), 0.8 + noise(x, y / 5, 204, 33) * 0.45), mortar)
    damp = step(230, 0, y + noise(x, y / 64, 16, 12) * 150)
    c = mix(c, scale((0.40, 0.40, 0.31), 0.9), damp * 0.55)          # damp and moss at the foot
    streak = step(0.62, 0.9, noise(x, y / 260, 64, 200)) * step(300, 704, y)
    c = mix(c, scale(c, 0.68), streak * 0.6)
    return c, 3.0 * (1 - mortar) - 1.6 * pit + noise(x, y / 5, 204, 33) * 1.3 * mortar


def sheet(paint, waves, wear, off):
    """Roofing sheet, its ribs along the width of the texture. waves = ribs in the 0.85 m of the sheet."""
    def f(x, y, h):
        t = y / h * waves
        if waves > 6:
            r = 0.5 - 0.5 * math.cos(t * 2 * math.pi)
            shade = 0.80 + 0.26 * r
        else:
            u = t % 1.0                                            # a box rib, then a flat pan
            r = step(0.06, 0.16, u) * step(0.40, 0.30, u)
            shade = 0.88 + 0.16 * r - 0.18 * (step(0.02, 0.08, u) * step(0.17, 0.11, u))
        big = noise(x, y / 60, 8, off) * 0.6 + noise(x, y / 22, 32, off + 20) * 0.4
        fine = noise(x, y / 3, 256, off + 40)
        along = noise(x, y / 2.2, 11, off + 60)
        c = scale(paint, shade * (0.86 + 0.24 * big))
        c = mix(c, (0.60, 0.60, 0.57), step(0.72, 0.86, along * 0.55 + fine * 0.45) * wear * 0.8)      # paint worn off
        rust = step(0.60 - wear * 0.10, 0.74, big * 0.72 + fine * 0.28)
        lap = step(14, 2, min(y, h - y)) * step(0.35, 0.7, big)
        c = mix(c, mix((0.30, 0.15, 0.075), (0.47, 0.25, 0.12), fine), max(rust, lap) * 0.85)
        nail = 1.0 if (x % 204) < 5 and abs((y % (h / 3)) - h / 6) < 2.5 else 0.0
        c = mix(c, (0.20, 0.12, 0.08), nail)
        return c, r * (5.0 if waves > 6 else 6.0) + fine * 0.5
    return f


def concrete(x, y, h):
    """Broom-finished pavement: joints every 1.6 m, stains, a few hairline cracks."""
    joint = min(x % 512, 512 - x % 512)
    j = 1 - step(1.5, 4.5, joint)
    broom = noise(x, y / 40, 512, 10)
    big = noise(x, y / 64, 16, 77)
    crack = step(0.028, 0.008, abs(noise(x, y / 48, 16, 130) - 0.5 + (noise(x, y / 8, 128, 140) - 0.5) * 0.12))
    c = scale((0.50, 0.49, 0.455), 0.74 + 0.30 * big + 0.12 * broom)
    c = mix(c, scale(c, 0.5), max(j, crack * 0.55 * step(0.45, 0.7, big)))
    return c, broom * 0.7 - 2.5 * j - 1.2 * crack


def yellow(x, y, h):
    big = noise(x, y / 24, 22, 31)
    fine = noise(x, y / 4, 256, 100)
    chip = step(0.56, 0.68, big * 0.6 + fine * 0.4)
    c = scale((0.86, 0.70, 0.17), 0.80 + 0.28 * noise(x, y / 10, 64, 8))
    c = mix(c, (0.44, 0.43, 0.39), chip * 0.9)
    return c, 1.2 * (1 - chip) + fine * 0.5


def dark(x, y, h):
    return scale((0.055, 0.052, 0.045), 0.6 + 0.8 * noise(x, y / 8, 128, 60)), 0.0


def wood(x, y, h):
    ring = noise(x, y / 5, 8, 170) * 0.6 + noise(x, y / 2.5, 32, 190) * 0.4
    edge = step(0, 5, min(y, h - y))
    c = scale(mix((0.34, 0.25, 0.165), (0.60, 0.47, 0.33), ring), 0.72 + 0.28 * edge)
    grey = step(0.45, 0.8, noise(x, y / 30, 16, 220))
    return mix(c, (0.46, 0.43, 0.38), grey * 0.5), ring * 2.2


def bark(x, y, h):
    ridge = noise(x, y / 5, 26, 205)
    return mix((0.13, 0.095, 0.065), (0.37, 0.28, 0.20), ridge * (0.7 + 0.3 * noise(x, y / 4, 160, 50))), ridge * 4


DRAW = {"block": block, "blue": sheet((0.10, 0.22, 0.46), 4, 0.8, 10), "green": sheet((0.12, 0.30, 0.22), 4, 0.6, 70),
        "zinc": sheet((0.55, 0.56, 0.55), 11, 0.3, 120), "rust": sheet((0.37, 0.185, 0.13), 11, 1.0, 160),
        "concrete": concrete, "yellow": yellow, "dark": dark, "wood": wood, "bark": bark}


def png(path, rows):
    raw = b"".join(b"\0" + r for r in reversed(rows))              # Unity's v runs upwards
    def chunk(k, d): return struct.pack(">I", len(d)) + k + d + struct.pack(">I", zlib.crc32(k + d))
    open(path, "wb").write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", W, H, 8, 2, 0, 0, 0)) +
                           chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


def main():
    folder = sys.argv[1] if len(sys.argv) > 1 else "Assets/Art/Textures"
    colour, normal = [], []
    for name, h in BANDS:
        f = DRAW[name]
        rows = [[f(x, y, h) for x in range(W)] for y in range(h)]
        cb, nb = [], []
        for y in range(h):
            up, down, here = rows[min(h - 1, y + 1)], rows[max(0, y - 1)], rows[y]
            c, n = bytearray(), bytearray()
            for x in range(W):
                c += bytes(int(min(1, max(0, v)) * 255 + 0.5) for v in here[x][0])
                dx = (here[(x + 1) % W][1] - here[x - 1][1]) * 0.28
                dy = (up[x][1] - down[x][1]) * 0.28
                k = 1 / math.sqrt(dx * dx + dy * dy + 1)
                n += bytes((int((-dx * k * 0.5 + 0.5) * 255 + 0.5), int((-dy * k * 0.5 + 0.5) * 255 + 0.5), int((k * 0.5 + 0.5) * 255 + 0.5)))
            cb.append(bytes(c)); nb.append(bytes(n))
        for out, b in ((colour, cb), (normal, nb)):
            out += [b[0]] * PAD + b + [b[-1]] * PAD
    png(folder + "/Roadside_Color.png", colour)
    png(folder + "/Roadside_Normal.png", normal)


if __name__ == "__main__":
    main()
