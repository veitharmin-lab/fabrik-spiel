"""Misst eine Aufnahme aus dem Spiel abschnittsweise: Lautheit, Spitze, Links/Rechts, Klangfarbe und wonach es klingt.
Aufruf: python3 spiel/film.py film.wav [Abschnitt in s]"""
import sys, os, numpy as np, soundfile as sf
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import lib, ohr
x, sr = sf.read(sys.argv[1]); step = float(sys.argv[2]) if len(sys.argv) > 2 else 4
print(f'gesamt {lib.lufs(x):.1f} LUFS, Spitze {20*np.log10(np.abs(x).max()+1e-9):.1f} dB')
from scipy import signal
for a in np.arange(0, len(x) / sr - 1, step):
    y = x[int(a * sr):int((a + step) * sr)]; m = y.mean(1); L, R = np.sqrt((y ** 2).mean(0)) + 1e-9
    f, P = signal.welch(m, sr, nperseg=4096); band = lambda lo, hi: 10 * np.log10(P[(f >= lo) & (f < hi)].sum() / P.sum() + 1e-9)
    h = ', '.join(f'{k} {v}' for k, v in list(ohr.hear(y)[0].items())[:4])
    print(f'{a:5.1f} s  {lib.lufs(y):6.1f} LUFS  Spitze {20*np.log10(np.abs(y).max()+1e-9):6.1f}  L-R {20*np.log10(L/R):+4.1f}  <120 {band(0,120):4.0f} mitte {band(120,2000):4.0f} >2k {band(2000,24000):4.0f}  {h}')
