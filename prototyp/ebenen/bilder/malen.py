#!/usr/bin/env python3
"""Malt die vier Maschinen, die es im Atlas des Spiels noch nicht gibt: Erhitzer, Pumpe, Dampfkessel, Turbine.
Maße, Palette und Licht (von links oben) wie in game/pixel/pixelstil.md, 32 x 25 Bildpunkte je Feld. Aufruf: python3 malen.py
Ein- und Ausgänge erkennt man an der Form: Kupfer und Isolatoren = Strom, Rohrstutzen mit orangen Ringen = Wärme, heller Mantel = Dampf."""
import json, math
from PIL import Image

BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]
STEEL = ['13131a', '262d33', '404653', '595f66', '737980', '8c9393', 'a6aca6']
SAND = ['1a1a20', '393339', '534c46', '73695c', '8c8273', 'a69f8c', 'b9b39f']
TEAL = ['131a20', '1f3336', '2d4c4c', '3f6660', '598073', '73998c', '93b3a0']
COPPER = ['2d1a13', '53392d', '80462d', 'a65933', 'bf7340', 'd99959', 'e6b980']
ORANGE = ['4c2013', '803313', 'a64619', 'c65a20', 'd97333', 'e69950', 'f2bf80']
PALE = ['333339', '59595f', '808079', 'a69f8c', 'bfb59f', 'd2cbb3', 'e6e0cc']
DARK = ['0d0d13', '13131a', '1a2026', '262d33', '333940', '40464c', '535960']

def rgb(h): return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))

class Canvas:
    def __init__(s, w, h, top): s.w, s.h, s.top, s.px = w, h, top, {}   # top = so viel ragt über die Grundfläche hinaus
    def put(s, x, y, c):
        if 0 <= x < s.w and -s.top <= y < s.h: s.px[x, y] = c
    def tone(s, x, y, ramp, v):
        """v von 0 bis 1, gerastert wie im Atlas"""
        v = max(0, min(0.999, v)) * (len(ramp) - 1)
        i = int(v); s.put(x, y, ramp[min(len(ramp) - 1, i + (v - i > (BAYER[(y & 3) * 4 + (x & 3)] + 0.5) / 16))])
    def box(s, x0, y0, x1, y1, ramp, v, shade=0.0):
        for y in range(y0, y1):
            for x in range(x0, x1): s.tone(x, y, ramp, v - shade * ((x - x0) / max(1, x1 - x0) + (y - y0) / max(1, y1 - y0)) / 2)
    def frame(s, x0, y0, x1, y1, c):
        for x in range(x0, x1): s.put(x, y0, c); s.put(x, y1 - 1, c)
        for y in range(y0, y1): s.put(x0, y, c); s.put(x1 - 1, y, c)
    def plate(s, x0=0, y0=0, x1=None, y1=None):
        x1, y1 = x1 or s.w, y1 or s.h
        s.box(x0, y0, x1, y1, SAND, 0.66, 0.26); s.frame(x0, y0, x1, y1, SAND[1])
        for x in range(x0 + 1, x1 - 1): s.put(x, y0 + 1, SAND[4])
    def drop(s, x0, y0, x1, y1, n):
        """Schatten auf der Platte, nach rechts unten"""
        for y in range(y0, y1 + n // 3):
            for x in range(x0 + n // 2, x1 + n):
                if (x, y) in s.px and y >= 0 and (x + y & 1 or x < x1 + n // 2): s.tone(x, y, SAND, 0.22)
    def lying(s, x0, x1, cy, r, ramp, rings=(), ring=ORANGE, cap=None, flat=1.0):
        """Liegender Zylinder, Achse waagerecht. cap: 'r' oder 'l' zeigt dort den Deckel"""
        for x in range(x0, x1):
            for d in range(-r, r + 1):
                y = cy + round(d * flat); t = d / r
                v = 0.30 + 0.62 * math.sqrt(max(0, 1 - (t + 0.42) ** 2)) if t < 0.58 else 0.30 - 0.3 * (t - 0.58)
                use = ring if any(a <= x < a + 2 for a in rings) else ramp
                s.tone(x, y, use, v if abs(d) < r else 0.06)
        if cap:
            cx, e = (x1 if cap == 'r' else x0), max(2, r // 2)
            for d in range(-r, r + 1):
                half = round(e * math.sqrt(max(0, 1 - (d / r) ** 2)))
                for k in range(-half, half + 1): s.tone(cx + k, cy + round(d * flat), ramp, (0.60 if cap == 'l' else 0.36) - 0.18 * d / r if abs(k) < half else 0.1)
    def standing(s, cx, y0, y1, r, ramp, rings=(), ring=ORANGE, top=None):
        """Stehender Zylinder von y0 (Deckelmitte) bis y1 (Bodenmitte)"""
        e = max(2, round(r * 0.55))
        for x in range(cx - r, cx + r + 1):
            t = (x - cx) / r; bow = round(e * math.sqrt(max(0, 1 - t * t)))
            v = 0.22 + 0.70 * math.sqrt(max(0, 1 - (t + 0.45) ** 2)) if t < 0.55 else 0.22 - 0.2 * (t - 0.55)
            for y in range(y0 + bow, y1 + bow + 1):
                use = ring if any(a <= y - bow < a + 2 for a in rings) else ramp
                s.tone(x, y, use, 0.04 if abs(x - cx) == r or y == y1 + bow else v)
        s.disc(cx, y0, r, e, top or ramp, 0.74)
    def disc(s, cx, cy, rx, ry, ramp, v, edge=0.12):
        for y in range(-ry, ry + 1):
            half = round(rx * math.sqrt(max(0, 1 - (y / (ry + 0.3)) ** 2)))
            for x in range(-half, half + 1): s.tone(cx + x, cy + y, ramp, edge if abs(x) == half or abs(y) == ry else v - 0.16 * (x / rx + y / ry) / 2)
    def flange(s, x, cy, side):
        """Rohrstutzen am Rand der Platte, mit orangem Ring: hier geht Wärme hinein oder hinaus"""
        x0, x1 = (0, x) if side == 'l' else (x, s.w)
        s.lying(x0, x1, cy, 4, STEEL, rings=(x0 + 3 if side == 'l' else x1 - 5,))
        for d in range(-6, 7): s.tone(x0 if side == 'l' else x1 - 1, cy + d, STEEL, 0.75 - abs(d + 3) * 0.08); s.tone(x0 + 1 if side == 'l' else x1 - 2, cy + d, STEEL, 0.35)
    def insulator(s, x, y):
        for k, (w, v) in enumerate([(1, .9), (2, .55), (1, .7), (2, .5), (1, .65), (3, .42), (3, .3)]):
            for d in range(-w, w + 1): s.tone(x + d, y - 8 + k, PALE, v - 0.1 * (d > 0))
        for d in (-1, 0, 1): s.put(x + d, y - 9, COPPER[4]); s.put(x + d, y - 10, COPPER[2])
    def wire(s, a, b, sag=3):
        n = max(abs(b[0] - a[0]), abs(b[1] - a[1]), 1)
        for i in range(n + 1):
            t = i / n; x = round(a[0] + (b[0] - a[0]) * t); y = round(a[1] + (b[1] - a[1]) * t + sag * 4 * t * (1 - t))
            s.put(x, y, COPPER[3]); s.put(x, y + 1, COPPER[1])
    def image(s):
        im = Image.new('RGBA', (s.w, s.h + s.top))
        for (x, y), c in s.px.items(): im.putpixel((x, y + s.top), rgb(c) + (255,))
        return im

def heater(glow):
    """Erhitzer, 3 x 3 Felder: links Strom über drei Isolatoren, rechts heißer Stutzen. Durch das Fenster sieht man die Heizstäbe."""
    c = Canvas(96, 75, 22); c.plate()
    c.drop(26, 30, 78, 66, 14)
    c.box(24, 58, 32, 68, DARK, 0.5); c.box(64, 58, 72, 68, DARK, 0.5)
    c.lying(20, 76, 42, 21, PALE, rings=(24, 71), cap='r')
    c.flange(84, 42, 'r')
    for i in range(3):                                  # Fenster mit Heizstäben
        x = 31 + i * 13
        c.box(x, 30, x + 9, 55, DARK, 0.25); c.frame(x - 1, 29, x + 10, 56, STEEL[2])
        for y in range(32, 54, 4):
            for k in range(8):
                hot = ORANGE[min(6, glow + 1 + (k + y // 4) % 2)] if glow else DARK[3]
                c.put(x + k, y, hot); c.put(x + k, y + 1, ORANGE[max(0, glow - 1)] if glow else DARK[2])
    for i in range(3):                                  # Stromanschluss
        x, y = 30 + i * 14, 20
        c.insulator(x, y); c.insulator(8, 28 + i * 16); c.wire((8, 18 + i * 16), (x, 10), 2)
    return c

def pump(turn, on):
    """Pumpe, 2 x 2 Felder: Rohr von links nach rechts durch ein rundes Gehäuse, das Laufrad sieht man durch das Glas."""
    c = Canvas(64, 50, 22); c.plate()
    c.drop(18, 14, 48, 34, 10)
    c.flange(20, 17, 'l'); c.flange(44, 17, 'r')
    c.lying(26, 42, -8, 7, STEEL, cap='r'); c.box(30, -2, 37, 4, DARK, 0.5)            # Motor obendrauf
    for x in range(28, 42, 3): c.box(x, -13, x + 1, -2, DARK, 0.5)
    c.disc(32, 17, 17, 16, TEAL, 0.72); c.disc(32, 17, 13, 12, DARK, 0.5); c.disc(32, 17, 11, 10, DARK, 0.18)
    for a in range(6):                                  # Laufrad
        for r in range(2, 11):
            w = a * math.pi / 3 + turn * math.pi / 12 + r * 0.075
            x, y = 32 + math.cos(w) * r, 17 + math.sin(w) * r * 0.92
            c.tone(round(x), round(y), TEAL if on else STEEL, 0.9 if on else 0.55); c.tone(round(x + 0.7), round(y + 0.5), TEAL if on else STEEL, 0.6 if on else 0.35)
    c.disc(32, 17, 2, 2, COPPER, 0.8)
    for a in range(8): c.put(round(32 + math.cos(a * math.pi / 4 + .39) * 15), round(17 + math.sin(a * math.pi / 4 + .39) * 14), PALE[5])
    c.box(50, 34, 56, 40, DARK, 0.4); c.put(52, 36, '73c67a' if on else '4c2013'); c.put(53, 36, '73c67a' if on else '4c2013'); c.put(52, 37, '59a666' if on else '331a13'); c.put(53, 37, '59a666' if on else '331a13')
    return c

def boiler(glow):
    """Dampfkessel, 3 x 3 Felder: heiß hinein links, Dampf hinaus rechts oben durch das helle Rohr."""
    c = Canvas(96, 75, 40); c.plate()
    c.drop(26, 24, 70, 66, 18)
    c.flange(26, 48, 'l')
    c.standing(44, -14, 50, 22, STEEL, rings=(40, 46), top=PALE)
    c.disc(44, -16, 9, 5, STEEL, 0.5); c.disc(44, -19, 7, 4, PALE, 0.8)
    c.box(36, 30, 53, 46, DARK, 0.2); c.frame(35, 29, 54, 47, STEEL[5])                # Schauglas
    for x in range(37, 52):
        for y in range(31, 45): c.tone(x, y, ORANGE if glow else DARK, (0.25 + 0.2 * glow + 0.25 * (y - 31) / 14 + 0.10 * math.sin(x * 1.3 + y)) if glow else 0.3)
    for y in range(-16, 26):                            # Dampfrohr
        for k in range(7): c.tone(70 + k, y, PALE, 0.9 - 0.13 * k)
    c.lying(48, 74, -18, 4, PALE); c.lying(70, 96, 29, 4, PALE, rings=(90,), ring=STEEL)
    for d in range(-6, 7): c.tone(95, 29 + d, PALE, 0.8 - abs(d + 3) * 0.08); c.tone(94, 29 + d, PALE, 0.3)
    return c

def turbine(turn, on):
    """Turbine mit Generator, 3 x 3 Felder: Dampf von links in das helle Gehäuse, Kupfer und Isolatoren rechts heißt Strom."""
    c = Canvas(96, 75, 14); c.plate()
    c.drop(18, 30, 82, 62, 12)
    c.box(16, 52, 84, 62, DARK, 0.55); c.frame(16, 52, 84, 62, DARK[0])
    c.lying(0, 20, 29, 4, PALE)
    for d in range(-6, 7): c.tone(0, 29 + d, PALE, 0.8 - abs(d + 3) * 0.08); c.tone(1, 29 + d, PALE, 0.3)
    for i, r in enumerate([10, 12, 14, 16, 18]): c.lying(16 + i * 6, 23 + i * 6, 36, r, PALE, rings=(21 + i * 6,), ring=STEEL)   # wird nach hinten weiter
    c.disc(50, 36, 3, 17, DARK, 0.2)
    c.lying(48, 54, 36, 5, STEEL, rings=(48 + turn % 4,) if on else (), ring=PALE)     # Welle
    c.lying(54, 80, 36, 15, TEAL, cap='r')
    for x in range(57, 78, 4): c.box(x, 24, x + 1, 46, DARK, 0.5)
    for y in range(28, 46, 3):
        for x in range(60, 74): c.tone(x, y, COPPER, 0.75 if on else 0.4)
    c.insulator(88, 20); c.insulator(88, 40); c.insulator(88, 60); c.wire((76, 22), (88, 10)); c.wire((78, 36), (88, 30)); c.wire((76, 50), (88, 50), 1)
    return c

all_ = {}
def add(name, c): all_[name] = (c.image(), 0, -c.top)
for i in range(3): add(f'erhitzer_{i}', heater([0, 3, 5][i])); add(f'dampfkessel_{i}', boiler(i))
for i in range(5): add(f'pumpe_{i}', pump(max(0, i - 1), i > 0)); add(f'turbine_{i}', turbine(i, i > 0))

if __name__ == '__main__':
    import os
    here = os.path.dirname(os.path.abspath(__file__)); W = 400; x = y = row = 0; index = {}
    sheet = Image.new('RGBA', (W, 1200))
    for n, (im, ox, oy) in all_.items():
        if x + im.width + 2 > W: x, y, row = 0, y + row + 2, 0
        sheet.paste(im, (x, y)); index[n] = [x, y, im.width, im.height, ox, oy]; x += im.width + 2; row = max(row, im.height)
    sheet.crop((0, 0, W, y + row)).save(f'{here}/teile.png', optimize=True)
    with open(f'{here}/teile.json', 'w') as f: f.write('{\n' + ',\n'.join(f'  "{k}": {json.dumps(v)}' for k, v in index.items()) + '\n}\n')
