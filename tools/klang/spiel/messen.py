"""Misst den Klangsatz des Spiels: Länge und Naht der fertigen Ogg-Dateien, Lautheit, Anteile, und wonach es für das Hörmodell klingt.
Aufruf: python3 spiel/messen.py [name ...]   (Hörmodell nach ohr/ laden, siehe ohr.py; ohne geht es auch, dann fehlt die letzte Spalte)"""
import sys, os
HIER = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(HIER)); sys.path.insert(0, HIER)
import numpy as np, soundfile as sf, lib, ohr
import machen
def zeile(name):
    f, ziel, ring = machen.ALLE[name]; a, _ = sf.read(f'{HIER}/wav/{name}.wav'); x, sr = sf.read(f'{machen.ZIEL}/{name}.ogg'); m = x.mean(1) if x.ndim > 1 else x; F = []
    if len(x) != len(a): F.append(f'LÄNGE {len(x)} statt {len(a)}')
    if ring:   # Sprung am Rand, verglichen mit den größten Sprüngen im Klang
        q = np.concatenate([m[-4800:], m[:4800]]); d = np.abs(np.diff(q, 2)); s = d[4780:4820].max() / (np.percentile(np.abs(np.diff(m, 2)), 99.5) + 1e-9)
        if s > 3: F.append(f'NAHT {s:.1f}')
        e = lib.lufs(x, True); h = np.array([np.sqrt((m[i:i + 24000] ** 2).mean()) for i in range(0, len(m), 24000)]); schwank = 20 * np.log10(h.max() / (h.min() + 1e-9))
    else: e = lib.loud(x); schwank = 0
    r = ohr.measure(f'{machen.ZIEL}/{name}.ogg') if len(x) > 19200 else None; A = r['anteile_hoerbewertet'] if r else {}
    try: k1, k2 = ohr.hear(x if len(x) > 48000 else np.concatenate([x, np.zeros((48000 - len(x),) + x.shape[1:])]), top=5)
    except Exception: k1 = k2 = {}
    return f"{name:13s} {len(x) / sr:5.2f}s L{e:6.1f} sp{20 * np.log10(np.abs(x).max()):6.1f} schwankt{schwank:5.1f} | " + ' '.join(f'{v:5.1f}' for v in A.values()) + f" | {', '.join(f'{a} {b}' for a, b in k1.items())} | max {', '.join(f'{a} {b}' for a, b in list(k2.items())[:4])} {' '.join(F)}"
if __name__ == '__main__':
    namen = [q for q in machen.ALLE if not sys.argv[1:] or any(q == a or q.rsplit('_', 1)[0] == a for a in sys.argv[1:])]
    from multiprocessing import Pool
    with Pool(4) as p: [print(z, flush=True) for z in p.imap(zeile, namen)]
