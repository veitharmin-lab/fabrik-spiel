#!/usr/bin/env python3
# Kleine Zeichen der Oberfläche: eine helle Farbe mit dunkler Unterkante, 1 Bildpixel = 2 Einheiten, wie die ersten (schliessen, pause, drehen ...).
#   python3 tools/bilder/zeichen/zeichen.py            schreibt alle nach game/ui
#   python3 tools/bilder/zeichen/zeichen.py schau.png  malt sie zum Ansehen nebeneinander, vergrößert
# „#“ ist hell, „+“ gedämpft, „o“ dunkel (bleibt auch ohne Unterkante ein Loch), „.“ durchsichtig.
import pathlib, sys
from PIL import Image

ZIEL = pathlib.Path(__file__).resolve().parents[3] / 'game' / 'ui'
FARBE = {'#': (0xe2, 0xdf, 0xd2, 255), '+': (0x9a, 0xa9, 0xb2, 255), 'o': (0x14, 0x18, 0x1d, 255)}

ZEICHEN = {
    # Kosten und Voraussetzung
    'geld': ['..#####..', '.#######.', '###ooo###', '##o######', '###ooo###', '######o##', '###ooo###', '.#######.', '..#####..'],
    'lager': ['.#########.', '#+++###+++#', '#+++###+++#', '#####o#####', '#+++ooo+++#', '#+++++++++#', '#+++++++++#', '###########'],
    'schloss': ['..#####..', '.##...##.', '.##...##.', '#########', '####o####', '####o####', '#########', '#########'],
    'haken': ['.......##', '......##.', '##...##..', '.##.##...', '..###....', '...#.....'],
    # Lexikon, Lieblinge, Plätze
    'lexikon': ['.####.####.', '#+++###+++#', '#+++###+++#', '#+++###+++#', '#+++###+++#', '#+++###+++#', '#####.#####'],
    'tag': ['.....#.....', '.#.......#.', '...#####...', '..#######..', '#.#######.#', '..#######..', '...#####...', '.#.......#.', '.....#.....'],
    'sicht': ['...#####...', '.##.....##.', '#...###...#', '#..##+##..#', '#..#+++#..#', '#..##+##..#', '#...###...#', '.##.....##.', '...#####...'],
    'zurueck': ['....##.....', '...###.....', '..####.....', '.##########', '###########', '.##########', '..####.....', '...###.....', '....##.....'],
    'stern': ['.....#.....', '....###....', '....###....', '###########', '.#########.', '..#######..', '..#######..', '.####.####.', '.##.....##.'],
    'stern_leer': ['.....#.....', '....#.#....', '....#.#....', '#####.#####', '.#.......#.', '..#.....#..', '..#..#..#..', '.#.##.##.#.', '.##.....##.'],
    'ansicht': ['####.######', '####.######', '...........', '######.####', '######.####', '...........', '###.#######', '###.#######'],
    'hoch': ['....#....', '...###...', '..#####..', '.#######.', '#########'],
    'runter': ['#########', '.#######.', '..#####..', '...###...', '....#....'],
    # Gruppen im Baukatalog, dazu strom, rohstoffe, forschung und stern
    'werk': ['........##.', '........##.', '..#...#.##.', '.##..##.##.', '##########.', '###########', '#oo#oo#oo##', '#oo#oo#oo##', '###########'],
    'verbindung': ['####.......', '#++#.......', '#++#####...', '####...#...', '.......#...', '.......####', '.......#++#', '.......#++#', '.......####'],
    'bauplan': ['###########', '#+++++++++#', '#+###++##+#', '#+#+#++##+#', '#+###+++++#', '#+++++###+#', '#+##++###+#', '#+++++++++#', '###########'],
    # Anzeigen in der oberen Leiste
    'strom': ['.....###.', '....###..', '...###...', '..######.', '.######..', '...###...', '..###....', '.###.....', '.##......'],
    'rohstoffe': ['....###....', '...#+++#...', '..#++##+#..', '.##+#++###.', '#++##+#+++#', '#+#++##++##', '###########'],
    'speicher': ['.##...##...', '###########', '#ooooooooo#', '#o##o##ooo#', '#o##o##ooo#', '#o##o##ooo#', '#ooooooooo#', '###########'],
    'stadt': ['...####....', '...#oo#....', '...####.###', '####oo#.#o#', '#o######o##', '####oo####o', '#o######o##', '###########'],
    'rucksack': ['...###...', '..#...#..', '.#######.', '#########', '##ooooo##', '#########', '##+++++##', '##+++++##', '.#######.'],
    'frei': ['..##.##..', '..##.##..', '.#######.', '.#######.', '.#######.', '..#####..', '...###...', '....#....', '....##...', '.....###.'],
    'vertrag': ['########.', '#ooooo##.', '########.', '#oooooo#.', '########.', '#ooo####.', '#####+++#', '#####+++#', '#####+++#', '......+..'],
    'forschung': ['..#####..', '...#o#...', '...#o#...', '...#o#...', '..##o##..', '.##ooo##.', '.#+++++#.', '##+++++##', '#+++++++#', '#########'],
    'bauen': ['.#####....', '#######...', '.#####....', '...##.....', '...##.....', '...##.....', '...##.....', '...##.....', '...##.....'],
}


def male(muster):
    im = Image.new('RGBA', (max(map(len, muster)), len(muster) + 1))
    for y, zeile in enumerate(muster):
        for x, c in enumerate(zeile):
            if c in FARBE: im.putpixel((x, y), FARBE[c])
    for y, zeile in enumerate(muster):
        for x, c in enumerate(zeile):
            if c in FARBE and im.getpixel((x, y + 1))[3] == 0: im.putpixel((x, y + 1), FARBE['o'])
    return im


if len(sys.argv) > 1:
    fach, breit = 15, 8
    blatt = Image.new('RGBA', (breit * fach * 6, -(-len(ZEICHEN) // breit) * fach * 6), (0x26, 0x2d, 0x35, 255))
    for i, muster in enumerate(ZEICHEN.values()):
        bild = male(muster).resize((max(map(len, muster)) * 6, (len(muster) + 1) * 6), Image.NEAREST)
        blatt.alpha_composite(bild, (i % breit * fach * 6 + 12, i // breit * fach * 6 + 12))
    blatt.save(sys.argv[1])
else:
    for name, muster in ZEICHEN.items():
        male(muster).save(ZIEL / f'zeichen_{name}.png')
        (ZIEL / f'zeichen_{name}.png.import').write_text('[remap]\n\nimporter="keep"\n')
    print(f'{len(ZEICHEN)} Zeichen in {ZIEL}')
