"""Unabhängige Gegenprüfung, benutzt weder machen.py noch lib.py.
python3 pixel/pruefen.py basis|zeiten|linien|stellen|aehnlich|zusammen [ordner]"""
import sys, os, json, subprocess, numpy as np, soundfile as sf, pyloudnorm as pyln
from scipy import signal
from scipy.ndimage import uniform_filter1d, median_filter
HIER = os.path.dirname(os.path.abspath(__file__)); D = sys.argv[2] if len(sys.argv) > 2 else HIER; SR = 48000
SOLL = dict(tag=(24, 24, 2, -27), nacht=(24, 24, 2, -28), mine=(8, 8, 1, -23), band=(8, 8, 1, -29), kraftwerk=(8, 8, 1, -22), windrad=(8, 8, 1, -25), leitung=(8, 8, 1, -30), stadt=(24, 24, 2, -27), hacke=(8, 8, 1, -22),
            bauen_1=(.3, .8, 1, -19), bauen_2=(.3, .8, 1, -19), bauen_3=(.3, .8, 1, -19), abreissen=(.5, 1, 1, -20), geht_nicht=(.15, .35, 1, -23), klick=(.03, .12, 1, -26), vertrag=(1, 2.2, 1, -19), stufe=(1.5, 3, 1, -18), forschung=(1.5, 2.5, 1, -19), strom_weg=(2, 3.5, 1, -18), strom_da=(2, 3, 1, -18))
LOOPS = list(SOLL)[:9]
def lies(k): x, sr = sf.read(f'{D}/{k}.wav'); assert sr == SR; return x
def mono(x): return x.mean(1) if x.ndim > 1 else x
def dbv(x): return 20 * np.log10(np.maximum(x, 1e-9))
def awert(f): f = np.maximum(f, 1e-3); return 1.2588 * 12194 ** 2 * f ** 4 / ((f ** 2 + 20.6 ** 2) * np.sqrt((f ** 2 + 107.7 ** 2) * (f ** 2 + 737.9 ** 2)) * (f ** 2 + 12194 ** 2))
def gew(x): return np.fft.irfft(np.fft.rfft(x) * awert(np.fft.rfftfreq(len(x), 1 / SR)), len(x))
def l400(x):
    # K-bewertete Momentanlautheit ohne Gate, selbst gerechnet
    m = pyln.Meter(SR); y = np.concatenate([np.zeros(19200), x if x.ndim == 1 else x, np.zeros(19200)]) if x.ndim == 1 else np.concatenate([np.zeros((19200, 2)), x, np.zeros((19200, 2))])
    y = y if y.ndim > 1 else y[:, None]; p = 0
    for c in range(y.shape[1]):
        z = y[:, c]
        for flt in m._filters.values(): z = signal.lfilter(flt.b, flt.a, z) * flt.passband_gain
        p = p + z ** 2
    C = np.cumsum(np.concatenate([[0], p])); e = (C[19200:] - C[:-19200]) / 19200; return -.691 + 10 * np.log10(e.max())
def basis():
    ok = True
    for k, (a, b, ch, ziel) in SOLL.items():
        x = lies(k); loop = k in LOOPS; m = mono(x); L = pyln.Meter(SR).integrated_loudness(np.concatenate([x, x])) if loop else l400(x); sp = dbv(np.abs(x).max()); f = []
        up = np.abs(signal.resample_poly(x, 4, 1, axis=0)).max()
        if not (a - 1e-4 <= len(x) / SR <= b + 1e-4): f.append('LAENGE')
        if (x.ndim) != ch: f.append('KANAELE')
        if abs(L - ziel) > 1: f.append('LAUTHEIT')
        if sp > -1: f.append('SPITZE')
        # Naht: größter Sprung in 1. und 2. Ableitung an der Naht gegen das übrige Signal
        d1 = np.abs(np.diff(np.concatenate([m, m[:3]]))); d2 = np.abs(np.diff(np.concatenate([m[-50:], m[:50]]), 2)); all2 = np.abs(np.diff(m, 2)); naht = abs(m[0] - m[-1]) / np.percentile(d1, 99); n2 = d2.max() / np.percentile(all2, 99.9)
        if loop and (naht > 1 or n2 > 2): f.append('NAHT')
        an = np.argmax(np.abs(m) > np.abs(m).max() * db_(-34)) / SR * 1000; ende = dbv(np.abs(m[-48:]).max() / np.abs(m).max())
        if not loop and an > 10: f.append('ANFANG')
        if not loop and ende > -45: f.append('ENDE')
        mp3 = f'{D}/{k}.mp3'
        if not os.path.exists(mp3): f.append('MP3 FEHLT'); md = 0
        else:
            r = subprocess.run(['ffmpeg', '-v', 'error', '-i', mp3, '-f', 'f32le', '-ac', '1', '-ar', '48000', '-'], capture_output=True).stdout; y = np.frombuffer(r, np.float32); md = len(y) / SR
            if abs(md - len(x) / SR - (.5 if loop else 0)) > .06: f.append(f'MP3-LAENGE {md:.2f}')
        ok &= not f; print(f"{k:10} {len(x)/SR:6.3f}s k{x.ndim} laut {L:6.1f} (soll {ziel}) spitze {sp:5.1f} true {dbv(up):5.1f} naht {naht:4.2f}/{n2:4.2f} anfang {an:4.1f}ms ende {ende:6.1f}dB mp3 {md:.2f}s", ' '.join(f) or 'ok')
    print('ALLES OK' if ok else 'FEHLER')
def db_(x): return 10 ** (x / 20)
def fluss(m, lo=None, hi=None, sm=2):
    """spektraler Fluss im Ring, 1 ms Raster"""
    H = 48; W = 512; N = len(m) // H; w = np.hanning(W); idx = (np.arange(N)[:, None] * H + np.arange(W) - W // 2) % len(m); S = np.abs(np.fft.rfft(m[idx] * w, axis=1)); f = np.fft.rfftfreq(W, 1 / SR)
    s = (f >= (lo or 60)) & (f <= (hi or 6000)); S = np.log1p(300 * S[:, s] / S.max()); d = np.maximum(S - np.roll(S, 8, 0), 0).sum(1); return uniform_filter1d(d, 3, mode='wrap')
def einsatz(m, erw, weit=.06):
    """Einsatzzeit: steilster Anstieg der kurzen Hüllkurve im Fenster um die erwartete Zeit"""
    F = fluss(m); N = len(F); out = []; bg = np.median(F)
    for e in erw: i = (np.arange(int((e - weit) * 1000), int((e + weit) * 1000))) % N; j = np.argmax(F[i]); out.append((e - weit + j / 1000 - e, F[i[j]] / (np.percentile(F, 90) + 1e-9)))
    return out
def zeiten():
    for k, erw in [('mine', [i * 2 / 3 for i in range(12)]), ('hacke', [.1 + .4 * i for i in range(20)])]:
        m = mono(lies(k)); o = einsatz(m, erw); print(k, 'Abweichung ms', [round(a * 1000) for a, _ in o]); print('   Stärke/90%', [round(float(b), 2) for _, b in o])
        F = fluss(m); per = erw[1] - erw[0]; sc = []
        for off in np.arange(0, per, .005): sc.append(np.mean([F[int((off + erw[0] + i * per) * 1000 - 8) % len(F):][:16].max() if int((off + erw[0] + i * per) * 1000 - 8) % len(F) + 16 < len(F) else 0 for i in range(len(erw))]))
        b = np.argsort(sc)[::-1][:3]; print('   beste Rasterlage (Versatz s)', [round(float(x * .005), 3) for x in b], 'Vorsprung vor Median', round(float(max(sc) / np.median(sc)), 2))
        e = np.sqrt(uniform_filter1d(gew(m) ** 2, 960, mode='wrap')); print('   Hub 20ms-Pegel je Schlag dB', [round(float(dbv(e[(np.arange(int(a * SR), int(a * SR) + 4000)) % len(e)].max() / e[(np.arange(int(a * SR) - 3500, int(a * SR) - 600)) % len(e)].mean())), 1) for a in erw])
    m = gew(mono(lies('windrad'))); e = uniform_filter1d(m ** 2, int(.35 * SR), mode='wrap'); T = np.arange(len(e)) / SR; o = []
    for a in (.3, 2.3, 4.3, 6.3):
        i = np.arange(int((a - .9) * SR), int((a + .9) * SR)) % len(e); w = e[i]; top = w > w.max() * .5; o.append((round(float(np.argmax(w) / SR - .9), 3), round(float((np.arange(len(w))[top] * w[top]).sum() / w[top].sum() / SR - .9), 3), round(float(10 * np.log10(w.max() / w.min())), 1)))
    print('windrad (Maximum, Schwerpunkt der oberen Hälfte, Hub dB):', o)
    E = np.fft.rfft(e - e.mean()); print('   Phase der 0,5-Hz-Welle -> Maximum bei', round(float((-np.angle(E[4]) / (2 * np.pi * .5)) % 2), 3), 's')
def raster():
    """Nachweis der Einsätze je Schlag über drei Bänder: Pegel 0-25 ms nach dem Einsatz gegen 30-10 ms davor, dazu Einsatzzeit aus dem steilsten Anstieg der gefilterten Hüllkurve"""
    for k, erw in [('mine', [i * 2 / 3 for i in range(12)]), ('hacke', [.1 + .4 * i for i in range(20)])]:
        m = np.tile(mono(lies(k)), 3); N0 = len(m) // 3
        for lo, hi in ((90, 300), (300, 900), (900, 3000)):
            y = signal.sosfiltfilt(signal.butter(2, [lo, hi], 'band', fs=SR, output='sos'), m); e = np.sqrt(uniform_filter1d(y ** 2, int(.012 * SR))); ld = dbv(e); z = []; h = []
            for a in erw:
                c = N0 + int(a * SR); w = ld[c - 1440:c + 1680]; g = w[480:] - w[:-480]; z.append(int(round((np.argmax(g) + 240 - 1440) / 48))); h.append(int(round(ld[c:c + 1200].max() - ld[c - 1440:c - 480].mean())))
            print(f'{k:6} {lo:4}-{hi:4} Hz Einsatz ms {z}\n{"":22}Hub dB {h}')
def summenlinien():
    """einzelne Töne, die mehrere Schleifen gemeinsam aufschaukeln"""
    G = dict(tag=1, band=1, kraftwerk=1, windrad=1, leitung=1, stadt=1, hacke=1, mine=1); P = {}
    for k in G: x = mono(lies(k)); f, P[k] = signal.welch(np.tile(x, 6)[:48 * SR], SR, nperseg=48000, window='blackmanharris')
    s = sum(P.values()); L = 10 * np.log10(s * awert(f) ** 2 + 1e-20)
    for i in sorted(signal.find_peaks(L, distance=6)[0], key=lambda i: -L[i])[:9]: u = np.median(L[(f > f[i] / 1.25) & (f < f[i] * 1.25)]); print(int(f[i]), 'Hz', round(float(L[i] - u), 1), 'dB über Umgebung, Anteile', {k: int(100 * P[k][i] / s[i]) for k in G if P[k][i] / s[i] > .08})
    for a, b in ((40, 90), (90, 180), (180, 300), (300, 600), (600, 1200), (1200, 2500), (2500, 6000)):
        w = (f >= a) & (f < b); print(f'{a}-{b} Hz roh {10*np.log10(s[w].sum()):.1f} dB', {k: int(round(100 * P[k][w].sum() / s[w].sum())) for k in G})
def hoch():
    """schmale Linien oberhalb 1,2 kHz, strenger: mehr als 12 dB über Umgebung und höchstens 45 dB unter der Spitze"""
    for k in SOLL:
        m = mono(lies(k)); m = np.tile(m, 3) if k in LOOPS else np.concatenate([m, np.zeros(max(0, 32768 - len(m)))]); f, P = signal.welch(m, SR, nperseg=32768, window='blackmanharris'); L = 10 * np.log10(P * awert(f) ** 2 + 1e-20); o = []
        for i in signal.find_peaks(L, distance=8)[0]:
            if 1200 < f[i] < 9000:
                u = np.median(L[(f > f[i] / 1.12) & (f < f[i] * 1.12)])
                if L[i] - u > 12 and L[i] > L.max() - 45: o.append((int(f[i]), int(L[i] - u), int(L[i] - L.max())))
        o.sort(key=lambda z: -z[2]); print(f'{k:10}', o[:8])
def linien():
    for k in SOLL:
        m = mono(lies(k)); W = min(len(m), 32768 if k in LOOPS else 16384); f, P = signal.welch(np.concatenate([m, m]) if k in LOOPS else m, SR, nperseg=W, window='blackmanharris'); L = 10 * np.log10(P + 1e-20); A = L + 20 * np.log10(awert(f) + 1e-9)
        # Umgebung: Median in +- 1/4 Oktave
        o = []
        for i in signal.find_peaks(L, distance=3)[0]:
            if f[i] < 60 or f[i] > 12000: continue
            s = (f > f[i] / 1.19) & (f < f[i] * 1.19); u = np.median(L[s]); 
            if L[i] - u > 20 and A[i] > A.max() - 35: o.append((round(float(f[i])), round(float(L[i] - u)), round(float(A[i] - A.max()))))
        o.sort(key=lambda z: -z[2]); W2 = P * awert(f) ** 2; an = lambda a, b: 100 * W2[(f >= a) & (f < b)].sum() / W2.sum()
        fl = np.exp(np.mean(np.log(P[(f > 100) & (f < 4000)]))) / np.mean(P[(f > 100) & (f < 4000)]); print(f"{k:10} 2-5k {an(2000,5000):4.1f}% 5k+ {an(5000,24000):4.1f}% flach {fl:.3f} | Linien (Hz, dB über Umgebung, dB unter Spitze):", o[:10])
def stellen():
    """auffällige Einzelstellen in Schleifen: kurzzeitige A-Pegel gegen typischen Wert, je Band"""
    for k in LOOPS:
        m = mono(lies(k)); a = gew(m); e = dbv(np.sqrt(uniform_filter1d(a ** 2, 4800, mode='wrap')))[::480]; med = np.median(e); i = [j for j in signal.find_peaks(e, distance=30)[0]]; i.sort(key=lambda j: -e[j]); X = np.fft.rfft(m); f = np.fft.rfftfreq(len(m), 1 / SR); y = np.fft.irfft(X * ((f > 2000) & (f < 5000)), len(m)); h = dbv(np.sqrt(uniform_filter1d(y ** 2, 2400, mode='wrap')))[::480]; 
        lang = dbv(np.sqrt(uniform_filter1d(a ** 2, 24000, mode='wrap')))[::480]
        print(f"{k:10} Median {med:6.1f} P95-P5 {np.percentile(e,95)-np.percentile(e,5):4.1f} 0,5s-Bewegung {np.percentile(lang,95)-np.percentile(lang,5):4.1f} stärkste:", [(round(j / 100, 2), round(float(e[j] - med), 1)) for j in i[:6]], '| 2-5k höchste', round(h.argmax() / 100, 2), round(float(h.max() - np.median(h)), 1))
def merkmal(x):
    m = mono(x); W = 2048; f = np.fft.rfftfreq(W, 1 / SR); ed = np.geomspace(60, 6000, 25); S = np.abs(np.fft.rfft(np.lib.stride_tricks.sliding_window_view(np.concatenate([m, np.zeros(W)]), W)[::480] * np.hanning(W), axis=1)) ** 2; B = np.stack([S[:, (f >= a) & (f < b + 24)].sum(1) for a, b in zip(ed[:-1], ed[1:])], 1); return 10 * np.log10(B / B.max() + 1e-5)
def aehnlich():
    M = {k: merkmal(lies(k)) for k in SOLL}; sp = {k: (v.mean(0) - v.mean()) for k, v in M.items()}
    print('Schleifen: Korrelation der mittleren Spektren (Oktavform)')
    for g in (LOOPS, list(SOLL)[9:]):
        r = [(round(float(np.corrcoef(sp[a], sp[b])[0, 1]), 2), a, b) for i, a in enumerate(g) for b in g[i + 1:]]; r.sort(reverse=True); print(r[:8])
    for a, b in [('bauen_1', 'bauen_2'), ('bauen_1', 'bauen_3'), ('bauen_2', 'bauen_3'), ('bauen_1', 'abreissen'), ('bauen_1', 'strom_da')]: n = min(len(M[a]), len(M[b])); print(a, b, 'mittlerer Unterschied dB (Zeit x Band)', round(float(np.abs(np.maximum(M[a][:n], -40) - np.maximum(M[b][:n], -40)).mean()), 1))
def zusammen():
    G = dict(tag=1, band=1, kraftwerk=1, windrad=1, leitung=1, stadt=1, hacke=1); sp = {}
    for k in G: x = lies(k); x = x if x.ndim > 1 else np.stack([x, x], 1); sp[k] = np.tile(x, (24 * SR // len(x), 1))
    m = lies('mine'); m = np.tile(m, 3); sp['mine'] = np.stack([sum(np.roll(m, int(v * SR)) for v in (0, 1.7, 3.1)) * db_(-5)] * 2, 1)
    summe = sum(sp.values()); print('Summe LUFS', round(pyln.Meter(SR).integrated_loudness(summe), 1), 'Spitze', round(float(dbv(np.abs(summe).max())), 1))
    def oct_(x): f, P = signal.welch(mono(x), SR, nperseg=8192); c = [63, 125, 250, 500, 1000, 2000, 4000]; return [10 * np.log10(P[(f >= a / 1.414) & (f < a * 1.414)].sum() * (f[1]) * awert(np.array([a]))[0] ** 2 + 1e-12) for a in c]
    print('            A-Pegel je Oktave   63   125   250   500   1k    2k    4k')
    for k, x in list(sp.items()) + [('SUMME', summe)]: print(f'{k:12}', '              ', *[f'{v:6.1f}' for v in oct_(x)])
    # Hörbarkeit: Anteil der Zeit-Band-Felder (Terzen, 50 ms), in denen der Klang höchstens 4 dB unter der Summe der anderen liegt, gewichtet auf seine eigenen lauten Felder
    W = 4096; H = 2400; f = np.fft.rfftfreq(W, 1 / SR); ed = 100 * 2 ** (np.arange(0, 17) / 3)
    def tb(x, hp=0): S = np.abs(np.fft.rfft(np.lib.stride_tricks.sliding_window_view(mono(x), W)[::H] * np.hanning(W), axis=1)) ** 2 * awert(f) ** 2; S = S * (f > hp); return np.stack([S[:, (f >= a) & (f < b)].sum(1) for a, b in zip(ed[:-1], ed[1:])], 1)
    for hp in (0, 250):
        T = {k: tb(x, hp) for k, x in sp.items()}; ges = sum(T.values()); print('Hörbar' + (' am Handy (ab 250 Hz)' if hp else '') + ':  Anteil Zeit, in dem mindestens 2 Terzbänder vor den anderen liegen (0 dB) / nur gegen Schleifen ohne Hacke / Pegelanteil A in %')
        for k in T:
            r = ges - T[k]; laut = T[k] > ges.max() * 1e-5; v = ((T[k] > r) & laut).sum(1) >= 2; r2 = r - (T['hacke'] if k != 'hacke' else 0); v2 = ((T[k] > r2) & laut).sum(1) >= 2; print(f'   {k:10} {100*v.mean():5.0f}%  {100*v2.mean():5.0f}%   {100*T[k].sum()/ges.sum():5.1f}%')
    e = dbv(np.sqrt(uniform_filter1d(gew(mono(summe)) ** 2, 4800, mode='wrap')))[::480]; print('Summe: P98-P50', round(float(np.percentile(e, 98) - np.median(e)), 1), 'höchste bei', round(e.argmax() / 100, 2), '+', round(float(e.max() - np.median(e)), 1), 'dB')
    f, P = signal.welch(mono(summe), SR, nperseg=16384); PA = P * awert(f) ** 2; print('Anteile roh unter 300 Hz', round(100 * P[f < 300].sum() / P.sum()), '% hörbewertet', round(100 * PA[f < 300].sum() / PA.sum()), '%  2-5k hörbewertet', round(100 * PA[(f > 2000) & (f < 5000)].sum() / PA.sum(), 1), '%')
    print('A-Pegelverlust je Klang am Handy (Hochpass 250 Hz, 24 dB/Okt):', {k: round(float(dbv(np.std(gew(signal.sosfilt(signal.butter(4, 250, 'high', fs=SR, output='sos'), mono(lies(k)))))) - dbv(np.std(gew(mono(lies(k)))))), 1) for k in SOLL})
for w in (sys.argv[1] if len(sys.argv) > 1 else 'basis').split(','): print('=====', w); globals()[w]()
