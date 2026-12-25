"""ruft ohr.py unverändert auf und druckt eine kurze Tabelle. Einziger Unterschied: Klänge unter 0,2 s (klick) werden für die Lautheitsmessung mit Stille
verlängert, weil pyloudnorm sonst abbricht."""
import sys, os, json, glob
H = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(H)); sys.path.insert(0, H)
import numpy as np, lib, ohr
_l = lib.lufs
def lufs(x, loop=False): return _l(np.concatenate([x, np.zeros((lib.n(.41) - len(x),) + x.shape[1:])]) if len(x) < lib.n(.21) else x, loop and len(x) >= lib.n(.21))
lib.lufs = lufs
from machen import ALLE
out = f'{H}/messung.json'; R = json.load(open(out)) if os.path.exists(out) else {}; mit = '-b' not in sys.argv
for k in [a for a in sys.argv[1:] if a[0] != '-'] or list(ALLE):
    r = R[k] = ohr.measure(f'{H}/{k}.wav'); a = r['anteile_hoerbewertet']
    if mit: ohr.picture(f'{H}/{k}.wav', f'{H}/bild_{k}.png')
    print(f"{k:10s}{r['dauer']:6.2f}s pk{r['spitze_db']:6.1f} L{r['lufs']:6.1f} 400:{r['lauteste_400ms']:6.1f} sp{r['schwerpunkt_hz']:5d} top{r['staerkster_ton_hz']:6.0f} | {a['bis_120']:3.0f} {a['bis_500']:3.0f} {a['bis_2000']:3.0f} S{a['scharf_2k_5k']:3.0f} {a['ueber_5k']:3.0f} | dyn{r['dynamik_db']:5.1f} naht{r['naht']:4.1f}\n      {r['klingt_wie']}\n      {r['staerkste_stelle']}")
json.dump({k: R[k] for k in ALLE if k in R}, open(out, 'w'), ensure_ascii=False, indent=1)
