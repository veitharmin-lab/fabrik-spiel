#!/usr/bin/env python3
"""Prüft die Projektlandkarte und die Übersichten in docs/ gegen den Code. Aufruf: python3 tools/karte-pruefen.py

- Jeder relative Link muss auf eine vorhandene Datei zeigen.
- Ein `Name` hinter einem Link auf eine Code-Datei muss in dieser Datei stehen (bis zum nächsten Link oder Tabellenstrich).
- Ein `pfad/datei.cs` in Anführung muss es geben, `tests TEIL` muss tests/Program.cs kennen, `--schalter` muss game/DevTools*.cs kennen.
Ausgabe je Fehler: Datei, Zeile, was fehlt. Rückgabe 1, wenn etwas fehlt."""
import re, subprocess, sys
from pathlib import Path

root = Path(__file__).resolve().parent.parent
pages = [p for p in [root / "PROJECT_MAP.md", *sorted((root / "docs").glob("*.md")), root / "maptool/LIESMICH.md", root / "CLAUDE.md"] if p.exists()]
code = {".cs", ".sh", ".py", ".gdshader", ".yml"}
read = lambda p: p.read_text(encoding="utf-8-sig")
parts = read(root / "tests/Program.cs")
tools = "\n".join(read(p) for p in (root / "game").glob("*.cs"))
bad, seen = [], 0


def known(word, text):
    return re.search(rf"(?<!\w){re.escape(word)}(?!\w)", text) is not None


for page in pages:
    fence = False
    for number, line in enumerate(read(page).splitlines(), 1):
        if line.startswith("```"):
            fence = not fence
        if fence:
            continue
        here, name = None, ""
        for token in re.finditer(r"\[[^\]]+\]\(([^)\s]+)\)|`([^`]+)`|(\|)", line):
            target, tick, bar = token.groups()
            fail = lambda what: bad.append(f"{page.relative_to(root)}:{number}: {what}")
            if bar:
                here = None
            elif target:
                here = None
                if re.match(r"[a-z]+:|#", target):
                    continue
                seen += 1
                file = (page.parent / target.split("#")[0]).resolve()
                if not file.exists():
                    fail(f"Link ohne Ziel: {target}")
                elif file.suffix in code:
                    here, name = read(file), target
            elif tick.startswith("tests ") and len(tick) > 6:
                seen += 1
                part = tick.split()[1]
                if part.islower() and part.isalpha() and f'"{part}"' not in parts:
                    fail(f"Testteil unbekannt: {part}")
            elif tick.startswith("--"):
                seen += 1
                flag = tick.split()[0].split("=")
                start = f"--playtest={flag[1].split(',')[0]}" if flag[0] == "--playtest" and len(flag) > 1 and flag[1].split(",")[0].islower() else flag[0]
                if not known(start, tools) and start not in tools:
                    fail(f"Schalter unbekannt: {start}")
            elif re.fullmatch(r"(sim|game|tests|tools|maptool|docs)/[\w./-]+\.\w+", tick):
                seen += 1
                if not (root / tick).exists():
                    fail(f"Datei fehlt: {tick}")
            elif here and re.fullmatch(r"[A-Za-z_]\w*(\.\w+)*", tick):
                seen += 1
                for word in tick.split("."):
                    if not known(word, here):
                        fail(f"„{word}“ steht nicht in {name}")

print("\n".join(bad) if bad else f"Landkarte stimmt: {seen} Verweise in {len(pages)} Seiten geprüft.")
sys.exit(1 if bad else 0)
