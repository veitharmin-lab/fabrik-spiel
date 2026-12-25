"""Misst wie ohr.py, nur dass auch Klänge unter 0,2 s gehen (klick): lib.lufs verlangt mindestens 0,4 s, darum wird hier für die Messung Stille angehängt.
ohr.py und lib.py bleiben unverändert. Aufruf: python3 pixel/messen.py [name ...]"""
import sys, os, json, glob
HIER = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(HIER))
import numpy as np, lib, ohr
_alt = lib.lufs
def lufs(x, loop=False): return _alt(np.concatenate([x, np.zeros((lib.n(.41) - len(x),) + x.shape[1:])]), False) if len(x) * 2 <= lib.n(.4) else _alt(x, loop)
lib.lufs = lufs
if __name__ == '__main__':
    names = sys.argv[1:] or sorted(os.path.basename(p)[:-4] for p in glob.glob(f'{HIER}/*.wav')); out = f'{HIER}/messung.json'; R = json.load(open(out)) if os.path.exists(out) else {}
    for k in names:
        R[k] = m = ohr.measure(f'{HIER}/{k}.wav'); ohr.picture(f'{HIER}/{k}.wav', f'{HIER}/bild_{k}.png'); a = m['anteile_hoerbewertet']
        print(f"{k:10} {m['dauer']:6} s  spitze {m['spitze_db']:6} lufs {m['lufs']:6} max400 {m['lauteste_400ms']:6} schwer {m['schwerpunkt_hz']:5} ton {m['staerkster_ton_hz']:6} anteile", *a.values(), f"dyn {m['dynamik_db']} naht {m['naht']}", dict(list(m['klingt_wie'].items())[:4]), '|', dict(list(m['staerkste_stelle'].items())[:3]))
    json.dump(R, open(out, 'w'), ensure_ascii=False, indent=1)
