"""Richtung „Pixel“: ein erfundener alter Handheld, unter einer Decke gehört.
Alles kommt aus denselben Kanälen: Dreieck (32 Schritte, 4 Bit), Puls, gezeichnete Welle (32 Schritte, 4 Bit), Rauschkanal (Zufallsbits an einem Takt)
und Blech (kurze Zufallsfolge, die sich wiederholt). Lautstärke und Tonhöhe ändern sich nur im Takt des Geräts, Lautstärke in 16 Stufen.
Danach läuft jeder Klang durch dasselbe Gerät: 12 kHz Abtastung, weicher Filter, Gehäuse, Bandwackeln, kleiner Raum.
Aufruf: python3 pixel/machen.py [name ...]"""
import sys, os
HIER = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(HIER))
import numpy as np
from scipy import signal
from scipy.ndimage import uniform_filter1d
import lib
from lib import SR, n, t, rng, db, band, cnoise, cenv, creverb, place, save
TAKT = 64          # Gerätetakt: so oft pro Sekunde darf sich Lautstärke oder Tonhöhe ändern
FEIN = 128         # doppelter Takt für kurze Schläge und Körner
# Töne der Welt: alles Tonale liegt auf G, D und Verwandten, damit Maschinen und Belohnungen zusammenpassen
G1, D2, G2, C3, D3, E3, G3, A3, H3, C4, D4, E4, FIS4, G4, A4, H4, CIS5, D5 = 49., 73.5, 98., 130.8, 147., 165., 196., 220., 247., 261.6, 293.7, 329.6, 370., 392., 440., 493.9, 554.4, 587.3

# ---------- Kanäle ----------
def vier(w): w = np.asarray(w, float); w = np.round((w / np.abs(w).max() + 1) * 7.5) / 7.5 - 1; return w - w.mean()
def welle(*h): x = np.arange(32) / 32; return vier(sum(a * np.sin(2 * np.pi * (k + 1) * (x + .5 / 32) + .7 * k) for k, a in enumerate(h)))
DREIECK = vier(1 - 2 * np.abs(2 * ((np.arange(32) + 8.5) / 32 % 1) - 1))
def puls(anteil): x = np.where(np.arange(16) < 16 * anteil, 1., -1.); return x - x.mean()
P50, P25, P12 = puls(.5), puls(.25), puls(.125)
def blech(bits, seed=1):
    """kurze Zufallsfolge aus einem Schieberegister, klingt nach dünnem Metall. Länge 2**bits-1"""
    a = {4: 3, 5: 3, 6: 5, 7: 6}[bits]; r = (seed % (2 ** bits - 1)) + 1; y = []
    for _ in range(2 ** bits - 1): b = ((r >> (bits - 1)) ^ (r >> (a - 1))) & 1; r = ((r << 1) | b) & (2 ** bits - 1); y.append(1. if b else -1.)
    y = np.array(y); return y - y.mean()
B4, B5, B7 = blech(4), blech(5), blech(7)
def lese(folge, phase):
    """liest eine Stufenfolge wie die Hardware, aber über jede Abtastung gemittelt, darum ohne Aliasing. phase in Schritten, N+1 Werte"""
    L = len(folge); C = np.concatenate([[0], np.cumsum(folge)]); q = np.floor(phase / L); I = q * C[-1] + np.interp(phase - q * L, np.arange(L + 1), C)
    return np.diff(I) / np.maximum(np.diff(phase), 1e-9)
def halte(werte, takt, laenge): return np.asarray(werte, float)[np.minimum((np.arange(laenge) * takt / SR).astype(int), len(werte) - 1)]
def huelle(vol, takt, laenge, glatt=.0012):
    v = np.clip(np.round(np.asarray(vol, float)), 0, 15) / 15; e = halte(v, takt, laenge); k = max(1, n(glatt))
    e = np.convolve(np.concatenate([np.full(k, 0.), e]), np.ones(k) / k)[k:k + laenge]; m = min(k, laenge); e[-m:] *= np.linspace(1, 0, m); return e
def ton(folge, f, vol, takt=TAKT, tief=None, glatt=.0012, start=0.):
    """ein Ton des Geräts: f und vol als Liste je Takt (f darf eine Zahl sein)"""
    N = int(len(vol) * SR / takt); f = halte(np.atleast_1d(f), takt, N); p = start * len(folge) + np.concatenate([[0], np.cumsum(f * len(folge) / SR)])
    y = lese(folge, p) * huelle(vol, takt, N, glatt); return lib.lp(y, tief) if tief else y
def rausch(clock, vol, seed, takt=FEIN, tief=None, hoch=None):
    """Rauschkanal: Zufallsbits, clock = Bits pro Sekunde (hoch = hell und fein, niedrig = grob und bröckelig)"""
    N = int(len(vol) * SR / takt); c = halte(np.atleast_1d(clock), takt, N); p = np.concatenate([[0], np.cumsum(c / SR)]); s = rng(seed).choice([-1., 1.], int(p[-1]) + 2)
    y = lese(s, p) * huelle(vol, takt, N, .0006); y = lib.lp(y, tief) if tief else y; return lib.hp(y, hoch, 1) if hoch else y
def fall(v, takte, k=3.2): return np.maximum(np.round(v * np.exp(-k * np.arange(takte) / takte)), 0)
def gleit(a, b, takte, k=3.): u = np.arange(takte) / max(1, takte - 1); return b + (a - b) * np.exp(-k * u)

# ---------- Ring-Kanäle für Schleifen ----------
def ringstufen(sec, x, takt=16, glatt=.02, stufen=15):
    """Bewegung im Ring auf 4 Bit und Gerätetakt vergröbert (x = fertige Kurve 0..1)"""
    N = n(sec); s = SR // takt; v = np.round(np.clip(x[::s], 0, 1) * stufen) / stufen; return uniform_filter1d(np.repeat(v, s)[:N], n(glatt), mode='wrap')
def rington(folge, sec, f):
    N = n(sec); f = np.full(N, f) if np.isscalar(f) else f; p = np.concatenate([[0], np.cumsum(f / SR)]); p *= max(1, round(p[-1])) / p[-1]; return lese(folge, p * len(folge))
def ringrausch(sec, clock, seed, takt=16):
    N = n(sec); s = SR // takt; c = np.full(N, float(clock)) if np.isscalar(clock) else np.repeat(clock[::s], s)[:N]
    p = np.concatenate([[0], np.cumsum(c / SR)]); K = round(p[-1]); return lese(rng(seed).choice([-1., 1.], K), p * K / p[-1])
def ringsos(x, sos):
    """echter (kausaler) Filter, aber im Ring gerechnet, darum nahtlos"""
    w, h = signal.sosfreqz(sos, np.fft.rfftfreq(len(x), 1 / SR), fs=SR); return np.fft.irfft(np.fft.rfft(x) * h, len(x))
def rtief(x, f, o=2): return ringsos(x, signal.butter(o, f, fs=SR, output='sos'))
def rhoch(x, f, o=2): return ringsos(x, signal.butter(o, f, 'high', fs=SR, output='sos'))
def rband(x, a, b, o=2): return ringsos(x, signal.butter(o, [a, b], 'band', fs=SR, output='sos'))
def eins(x): return x / (np.sqrt(np.mean(x ** 2)) + 1e-12)
def irr(sec, rate, seed, mitte=.5, hub=.5):
    """langsame Zufallsbewegung im Ring um mitte"""
    x = cnoise(sec, lambda f: (f > 0) * np.exp(-(f / rate) ** 2), seed); return mitte + hub * x / np.abs(x).max()

def pegel(x, dbwert, art=95):
    """bringt eine Schicht auf einen hörbewerteten Pegel (A-Kurve, lauteste Zehntelsekunden), damit man Schichten nach Gehör-Verhältnis mischt statt nach Ausschlag"""
    m = x if x.ndim == 1 else x.mean(1) * 1.2; f = np.fft.rfftfreq(len(m), 1 / SR); A = 1.2588 * 12194 ** 2 * f ** 4 / ((f ** 2 + 20.6 ** 2) * np.sqrt((f ** 2 + 107.7 ** 2) * (f ** 2 + 737.9 ** 2)) * (f ** 2 + 12194 ** 2))
    e = uniform_filter1d(np.fft.irfft(np.fft.rfft(m) * A, len(m)) ** 2, n(.1), mode='wrap'); return x * db(dbwert) / np.sqrt(np.percentile(e, art) + 1e-20)

# ---------- das Gerät ----------
def wackeln(x, sec, staerke, seed):
    """Bandwackeln: langsames Eiern um 0,7 Hz und feines Flattern um 6 Hz, im Ring"""
    N = len(x); f = np.fft.rfftfreq(N, 1 / SR); r = rng(seed)
    a = .0022 * eins(np.fft.irfft((f > 0) * np.exp(-((f - .7) / .4) ** 2) * np.exp(2j * np.pi * r.random(len(f))), N)) + .0005 * eins(np.fft.irfft(np.exp(-((f - 6.3) / 1.2) ** 2) * np.exp(2j * np.pi * r.random(len(f))), N))
    X = np.fft.rfft(a); X[1:] /= 2j * np.pi * f[1:]; X[0] = 0; d = np.fft.irfft(X, N) * SR * staerke; i = np.arange(N) + d; return np.interp(i % N, np.arange(N + 1), np.append(x, x[0]))
def geraet(x, decke=4200, raum=.12, wackel=1., seed=5, hall=.45, dunkel=1800):
    if x.ndim > 1: return np.stack([geraet(x[:, i], decke, raum, wackel, seed, hall + .03 * i, dunkel) if i == 0 else geraet(x[:, i], decke, raum, wackel, seed, hall + .05, dunkel) for i in range(2)], 1)
    N = len(x); g = np.percentile(np.abs(x), 99.9) * 1.5 + 1e-9; x = np.tanh(x / g)
    x = rtief(x, 5000, 4)[::4]; x = np.repeat(x, 4)[:N]; x = rtief(x, decke, 4)
    f = np.fft.rfftfreq(N, 1 / SR); s = 2j * np.pi * f; w0 = 2 * np.pi * 620; A = db(3) ** .5; H = (s * s + s * A * w0 / .8 + w0 * w0) / (s * s + s / A * w0 / .8 + w0 * w0); x = np.fft.irfft(np.fft.rfft(x) * H, N)
    x = rhoch(x, 38, 2); x = wackeln(x, N / SR, wackel, seed) if wackel else x
    return creverb(x, hall, dunkel, raum, seed=11 + int(hall * 100), pre=.009) if raum else x
def einzel(teile, sec, decke=4200, raum=.14, wackel=1., seed=5, aus=.06, hall=.45):
    """Einzelklang: Teile (Klang, Beginn, Pegel) mischen, durchs Gerät, sauber ausklingen"""
    N = n(sec + .8); y = np.zeros(N - N % 4)
    for x, s, g in teile: i = n(s); y[i:i + len(x)] += x[:len(y) - i] * g
    y = geraet(y, decke, raum, wackel, seed, hall)[:n(sec)]; return lib.fade(y, .0002, aus)

# ---------- wiederkehrende kleine Zeichnungen ----------
def korn(r, hell=1., gross=.5):
    """ein Kohlebröckchen: grobes Rauschen, bei größeren ein kurzer dumpfer Ton dazu"""
    k = int(2 + 3 * gross + r.integers(0, 2)); c = r.uniform(1500, 3000) * hell; y = rausch(gleit(c, c * .55, k), fall(8 + 7 * gross, k, 2.6), r.integers(1 << 30), FEIN, tief=2600 * min(1.2, hell) + 300, hoch=260)
    f = r.uniform(260, 460) * (1.15 - .5 * gross); z = ton(DREIECK, gleit(f, f * .7, k + 1), fall(5 + 9 * gross, k + 1, 2.4), FEIN); m = np.zeros(max(len(y), len(z))); m[:len(y)] += y * .7; m[:len(z)] += z * .8; return m

# ================= SCHLEIFEN =================
def mine():
    S = 8.; N = n(S); r = rng(41); x = t(S); hoehe = [1., .93, 1.03, .96, 1.06, .9]; kraft = [15, 11, 13, 10, 14, 11]
    # Motorhaus: tiefer Puls, der ruhig tuckert (36 mal in 8 s)
    tuck = .55 + .45 * np.cos(2 * np.pi * 4.5 * x) * irr(S, .5, 3, .8, .2)
    motor = rtief(rington(P25, S, D2), 420) * ringstufen(S, tuck, 64, .006) + .4 * rington(DREIECK, S, 2 * D2 + .125) * ringstufen(S, .35 + .3 * tuck, 64, .006)
    # Seilrad: Klinke hebt sich, fällt, dann läuft der Zahnkranz hörbar weiter und wird langsamer
    rad, lauf = np.zeros(N), np.zeros(N)
    for i in range(12):
        z = i % 6; at = i * 2 / 3; h = hoehe[z] * r.uniform(.985, 1.015); v = kraft[z] - r.integers(0, 2)
        place(lauf, at - .066, rausch([2600, 1700], [9, 4], 500 + i, FEIN, tief=2200, hoch=500), .8)
        place(rad, at, rausch(gleit(3000, 900, 6), fall(v, 6, 3.4), 520 + i, FEIN, tief=2300, hoch=300), .42)
        place(rad, at, ton(B5, gleit(330 * h, 262 * h, 5), fall(v * .8, 5, 3.), FEIN, tief=1500), .36)
        place(rad, at, ton(DREIECK, np.array([330, 247, 212, 200, 196, 196, 196]) * h, fall(v, 7, 2.8)), .5)
        place(rad, at, rausch(gleit(1500 * h, 520 * h, 8), fall(v, 8, 2.8), 540 + i, FEIN, tief=1100, hoch=150), .5)                  # tonloser Körper, Holz und Eisen
        if z == 0: place(rad, at, ton(DREIECK, [110, 92, 80, 73.5, 73.5, 73.5, 73.5], [13, 12, 10, 7, 5, 3, 1]), .8)                    # einmal je Umdrehung schwer
        zahn = .05
        for j in range(8): place(lauf, at + zahn, rausch(1500 - 80 * j, [9 - j, 3 - j // 3], 600 + 20 * i + j, FEIN, tief=1500, hoch=250), 1.); place(lauf, at + zahn, ton(DREIECK, 262 * h * (1 - .035 * j), [6 - j // 2, 1], FEIN), .7); zahn += .034 + .009 * j
    # Kohle auf der Blechrutsche: fünf Ladungen. Erst löst sich ein Schwall, dann einzelne Brocken, die springen, unten schlägt es dumpf auf
    kohle, bett = np.zeros(N), np.zeros(N)
    for k, (at, menge, lang, hell, brocken) in enumerate([(.44, 17, .92, 1., 3), (2.09, 10, .66, 1.12, 2), (3.66, 22, 1.12, .88, 4), (5.36, 12, .74, 1.06, 1), (6.88, 15, .86, .95, 3)]):
        q = rng(700 + k); ticks = int(lang * 32); u = np.arange(ticks) / ticks; form = np.minimum(1, u / .1) * (1 - u) ** 1.5
        v = np.clip(13 * form + q.normal(0, 2.2, ticks) * (form > .05), 0, 15) * (q.random(ticks) > .22); place(bett, at, rausch(gleit(2500 * hell, 900 * hell, ticks, 1.8), v, 720 + k, 32, tief=1800, hoch=380), 1.)
        place(bett, at + .02, ton(B7, gleit(118 * hell, 92 * hell, ticks, 1.), np.clip(v * .8 - 1, 0, 15), 32, tief=1300), .5)              # das Blech schnarrt mit
        for w in np.sort(q.beta(1.1, 1.7, menge)): place(kohle, at + w * lang, korn(q, hell * (1.3 - .55 * w), q.random() ** 2.5), (1 - .35 * w) * q.uniform(.35, 1.))
        for j in range(brocken):                                                                                                          # große Brocken springen zwei- bis dreimal
            s, d, f, w = at + lang * q.uniform(.12, .5), q.uniform(.1, .15), q.uniform(240, 390) * hell, 13
            for _ in range(3): place(kohle, s, ton(DREIECK, [f, f * .82, f * .72, f * .7], fall(w, 4, 2.4), FEIN), 1.); place(kohle, s, ton(B5, [f * 1.5, f * 1.4], [w * .5, 2], FEIN, tief=1600), .5); s += d; d *= q.uniform(.6, .8); f *= q.uniform(.9, 1.06); w -= 3.5
        for j in range(2 + brocken // 2): place(kohle, at + lang * (.74 + .15 * j) + q.uniform(-.03, .03), ton(DREIECK, gleit(q.uniform(150, 215), 100, 5), fall(14 - 2 * j, 5)), 1.1)
    b = pegel(rad, 0) + pegel(lauf, -11) + pegel(kohle, -2.5) + pegel(bett, -10) + pegel(motor, -15)
    save(HIER, 'mine', geraet(b, 3600, .13, 1., 21), -23, True)

def band_():
    S = 8.; x = t(S); r = rng(8); rolle = np.zeros(n(S))
    rippe = ringstufen(S, .62 + .30 * np.cos(2 * np.pi * 5.5 * x) * irr(S, .6, 63, .75, .25), 64, .012)                                   # die Rippen des Gurts laufen über die Rollen
    gummi = rband(ringrausch(S, 1100, 61), 170, 430) * rippe * (.8 + .2 * ringstufen(S, irr(S, .5, 62), 16, .05))
    summ = rtief(rington(DREIECK, S, 110.25) + .8 * rington(welle(1, .4, .5, .2), S, D3), 420) * (.5 + .5 * rippe)
    for i in range(20): place(rolle, i * .4 + r.uniform(-.07, .07), ton(DREIECK, gleit(r.uniform(200, 250), 170, 4), fall(r.uniform(6, 13), 4), TAKT, glatt=.004), 1.)
    save(HIER, 'band', geraet(pegel(gummi, 0) + pegel(summ, -5) + pegel(rolle, -8), 1300, .1, .8, 22), -29, True)

def kraftwerk():
    S = 8.; x = t(S); r = rng(76)
    # Generator: das Brummen atmet in groben Stufen, sechs ungleiche Züge in 8 s. Die Welle ist von Hand gezeichnet: viel um 200 bis 600 Hz, damit auch ein Handy sie spielt
    zug = .5 + .5 * np.cos(2 * np.pi * .75 * x - .6) * irr(S, .4, 70, .8, .2); gang = ringstufen(S, .34 + .66 * zug, 12, .012, 8)
    H, L = welle(1, .55, .42, .5, .18, .3, .1, .16), welle(.5, 1, .35, .6, .25, .3); sub = rington(DREIECK, S, G1)
    brumm = rtief(rington(H, S, G2), 1300) * gang + .55 * rtief(rington(L, S, G2 + .375), 900) * (.55 + .3 * gang)
    quinte = rtief(rington(P25, S, D3 + .125), 800) * ringstufen(S, irr(S, .45, 71, .6, .4), 16, .03)
    # Turbine: singt leise mit, eine Spur unruhig
    f = D4 * (1 + .003 * np.sin(2 * np.pi * .25 * x)); turb = (rington(DREIECK, S, f) + .35 * rington(DREIECK, S, f * 1.5)) * ringstufen(S, irr(S, .4, 72, .6, .4), 16, .03)
    # Feuer: grobes Rauschen, dessen Lautstärke in Stufen flackert, dazu Glut, die knackt und in sich zusammenfällt
    fl = ringstufen(S, np.clip(irr(S, 6, 73, .45, .55) * .65 + irr(S, 1, 74, .5, .5) * .5, 0, 1), 32, .005); feuer = rband(ringrausch(S, 900 + 700 * fl, 75, 32), 170, 520) * (.15 + .85 * fl)
    fl2 = ringstufen(S, np.clip(irr(S, 7, 77, .4, .6), 0, 1) ** 1.5, 32, .004); boller = rhoch(rtief(ringrausch(S, 260 + 380 * fl2, 78, 32), 850), 110) * (.1 + .9 * fl2)
    glut = np.zeros(n(S))
    for _ in range(34): place(glut, r.uniform(0, S), korn(r, .6, r.random() ** 3), r.uniform(.25, 1.) ** 1.5)
    for at in (2.7, 5.55): place(glut, at, ton(DREIECK, gleit(150, 92, 6), [6, 11, 9, 6, 3, 1]), .9)
    # Dampf: drei ungleiche, weiche Züge aus dem Rauschkanal
    dampf = np.zeros(n(S))
    for k, (at, la, v) in enumerate([(1.35, 26, 13), (3.95, 40, 10), (6.5, 20, 14)]): u = np.arange(la) / la; place(dampf, at, rausch(gleit(7200, 3600, la, 1.5), v * np.minimum(1, (u + .03) / .12) * (1 - u) ** 1.4, 80 + k, 32, tief=2300, hoch=750), 1.)
    b = pegel(brumm, 0) + pegel(quinte, -9) + pegel(turb, -10) + pegel(feuer, -4) + pegel(boller, -4) + pegel(glut, -3) + pegel(dampf, -5.5) + .9 * np.std(brumm) * db(0) * eins(sub) * pegel(brumm, 0).std() / np.std(brumm)
    save(HIER, 'kraftwerk', geraet(b, 3300, .1, 1.1, 23), -22, True)

def windrad():
    S = 8.; x = t(S); staerke = [1., .86, .95, .8]
    def blatt(auf, ab, scharf, vor=0.):
        y = np.zeros(n(S))
        for i in range(4): d = (x - .3 + vor - i * 2. + S / 2) % S - S / 2; y += staerke[i] * np.exp(-(np.abs(d) / np.where(d < 0, auf, ab)) ** scharf)
        return y
    weit, nah = blatt(.50, .60, 1.5), blatt(.22, .30, 1.5)
    # Rauschkanal, dessen Takt mit dem Blatt steigt und fällt, so wie Wind auf alten Geräten gemacht wurde
    luft = rband(ringrausch(S, 700 + 3300 * blatt(.46, .5, 1.6, .05), 91, 12), 330, 1700) * (.05 + .95 * ringstufen(S, weit ** 1.15, 12, .016, 10))
    kante = rband(ringrausch(S, 2600 + 2200 * nah, 92, 32), 900, 2400) * ringstufen(S, blatt(.20, .26, 1.4, .02), 32, .012)
    druck = rtief(ringrausch(S, 420, 93), 210) * ringstufen(S, nah, 16, .02)
    for i in range(4): place(druck, .3 + 2 * i - .06, ton(DREIECK, gleit(98, 58, 14), [5, 9, 12, 14, 13, 11, 9, 7, 5, 4, 3, 2, 1, 1], TAKT, glatt=.006), 1.4 * staerke[i])
    # Generator oben in der Gondel, wird mit jedem Blatt eine Stufe voller
    g = ringstufen(S, .45 + .45 * np.roll(weit, n(.22)), 16, .03); gen = (rington(DREIECK, S, D3) + .5 * rtief(rington(P25, S, D3 + .25), 650) + .3 * rington(DREIECK, S, 2 * D3 + .125)) * g
    b = pegel(luft, 0) + pegel(kante, -8) + pegel(druck, -13) + pegel(gen, -13)
    save(HIER, 'windrad', np.roll(geraet(b, 3200, .14, .9, 24), -n(.055)), -25, True)

def leitung():
    S = 8.; W = welle(.5, 1, .35, .75, .1, .4, 0, .2); r = rng(12); k = np.zeros(n(S))
    a = ringstufen(S, irr(S, .45, 101, .7, .2), 16, .04); c = ringstufen(S, irr(S, .45, 102, .7, .25), 16, .04)
    summ = .5 * rtief(rington(W, S, G2), 1300) * a + .26 * rtief(rington(W, S, G2 + .375), 1000) * c + .20 * rington(DREIECK, S, 2 * G2 + .125) + .08 * rington(DREIECK, S, G4 + .375) * c
    for at, m in [(1.92, 4), (4.71, 2), (6.63, 6)]:
        s = at
        for j in range(m): place(k, s, rausch(r.uniform(3000, 5200), [r.integers(5, 12), 2], r.integers(1 << 30), 256, tief=2600, hoch=700), r.uniform(.3, 1)); s += r.exponential(.035) + .008
    save(HIER, 'leitung', geraet(pegel(summ, 0) + pegel(k, -8, 99.3), 2800, .1, .7, 25), -30, True)

def hacke():
    S = 8.; b = np.zeros(n(S)); r = rng(131)
    for k in range(20):
        at = .1 + .4 * k; stark = k % 2 == 1; h = r.uniform(.88, 1.12); v = r.integers(13, 16) if stark else r.integers(8, 11)
        # Spitze trifft: kurzes Eisen, sofort gedämpft
        place(b, at, ton(B4, gleit(r.uniform(600, 760), 520, 3), fall(v * .75, 3, 3.5), FEIN, tief=2100), .26 * r.uniform(.7, 1.1))
        place(b, at, rausch(gleit(r.uniform(3300, 4300), 1200, 5), fall(v, 5, 3.6), 1300 + k, FEIN, tief=2500, hoch=280), .5 * r.uniform(.8, 1.1))
        # Kohle gibt nach: dumpfer, fallender Ton
        if stark: place(b, at, ton(DREIECK, np.array([236, 172, 132, 112, 101, 96, 92, 90]) * h, [v, v - 1, v - 3, v - 6, 6, 4, 2, 1]), .78)
        else: place(b, at, ton(DREIECK, np.array([285, 222, 186, 170, 163]) * h, [v, v - 2, v - 5, 2, 1]), .62)
        place(b, at, rausch(gleit(1300 * h, 420 * h, 9 if stark else 6), fall(v, 9 if stark else 6, 2.8), 1400 + k, FEIN, tief=950), .62 if stark else .5)                      # tonloser Bruch
        # Bröckeln
        for _ in range(r.integers(6, 12) if stark else r.integers(0, 4)): place(b, at + .035 + r.beta(1.1, 2.4) * (.33 if stark else .2), korn(r, r.uniform(.75, 1.15), r.random() ** 2.5), r.uniform(.16, .5) * (1 if stark else .6))
        if stark:                                                                                                                        # das Stück fällt und kullert aus
            d, s, f, w = r.uniform(.085, .13), at + r.uniform(.1, .14), r.uniform(300, 420), 8
            for j in range(r.integers(2, 5)): place(b, s, ton(DREIECK, [f, f * .84, f * .76, f * .74], fall(w, 4, 2.6), FEIN), .62); place(b, s, rausch(1700, [w * .7, 2], r.integers(1 << 30), FEIN, tief=1700, hoch=300), .4); s += d; d *= r.uniform(.6, .78); f *= r.uniform(.94, 1.12); w -= 2
    save(HIER, 'hacke', geraet(b, 3800, .13, .8, 26), -22, True)

def legen(b, at, snd, g, pan):
    """Ereignis in eine Stereoschleife legen, pan -1..1"""
    p = (pan + 1) * np.pi / 4; place(b[:, 0], at, snd, g * np.cos(p)); place(b[:, 1], at + .0004 * pan, snd, g * np.sin(p))
def vogel(art, r):
    if art == 0: y = [ton(DREIECK, gleit(2150 * r.uniform(.96, 1.04), 1750, 7), [4, 9, 12, 11, 8, 5, 2], FEIN) for _ in range(2)]; return lib.mix((y[0], 0, 1), (y[1], .17, .8))
    if art == 1: f = 1480 * r.uniform(.95, 1.05); return lib.mix(*[(ton(DREIECK, f * q, [3, 8, 11, 10, 7, 3], TAKT, glatt=.004), s, g) for q, s, g in [(1, 0, .8), (1.189, .12, 1), (.944, .27, .7)]])
    if art == 2: f = 1700; return ton(DREIECK, np.repeat([f, f * 1.122] * 4, 3), np.round(np.repeat([5, 8, 11, 12, 11, 9, 6, 3], 3) * np.tile([.6, 1, .5], 8)), TAKT, glatt=.004)
    return ton(DREIECK, gleit(1950, 1380, 14, 2), [2, 5, 8, 10, 11, 11, 10, 9, 8, 6, 5, 3, 2, 1], TAKT, glatt=.004)
def fern(b, dunkel, wet, seed): return np.stack([creverb(rtief(b[:, i], dunkel, 2), 1.3, dunkel, wet, seed + i, .03) for i in range(2)], 1)
def wiese(S, seed, takt, lo, hi, rate, grund, takte=8):
    """Wind: je Seite ein eigener Rauschkanal, gemeinsame Böen. Lautstärke und Rauschtakt gehen in Stufen mit der Böe. Gibt Wind und Böe zurück"""
    boe = np.clip(irr(S, rate, seed) * .8 + irr(S, rate * 3, seed + 3) * .25 - .03, 0, 1); y = []
    for i in range(2):
        e = np.clip(.8 * boe + .2 * irr(S, .8, seed + 5 + i), 0, 1); y.append(eins(rband(ringrausch(S, takt * (.5 + 1.1 * e), seed + 10 + i, takte), lo, hi, 1)) * (grund + (1 - grund) * ringstufen(S, e ** 2, takte, .09)))
    return np.stack(y, 1), boe
def halme(S, boe, lo, hi, takt, seed):
    """Gras: heller Rauschkanal, der der Böe ein wenig hinterherläuft (einzelne Striche klangen wie ferne Schüsse, darum ein weiches Band)"""
    return np.stack([eins(rband(ringrausch(S, takt, seed + i), lo, hi, 1)) * (.06 + ringstufen(S, np.clip(np.roll(boe, n(.3 + .2 * i)) ** 1.6 * (.5 + .5 * irr(S, 2., seed + 10 + i)), 0, 1), 16, .05)) for i in range(2)], 1)
def tag():
    S = 24.; w, boe = wiese(S, 201, 1700, 220, 700, .15, .22); b = np.zeros_like(w); r = rng(202); halm = halme(S, boe, 900, 2200, 6500, 230)
    for at, art, pan, lv in [(2.2, 1, -.6, 1.), (6.9, 0, .5, .75), (8.1, 0, .55, .5), (13.4, 3, -.2, .7), (17.0, 2, .75, .55), (21.6, 1, -.75, .65)]: legen(b, at, vogel(art, r), lv, pan)
    save(HIER, 'tag', geraet(pegel(w, 0) + pegel(halm, -8) + pegel(fern(b, 2400, .5, 240), -1.5, 99.5), 3000, .08, .6, 27), -27, True)
def nacht():
    S = 24.; w, boe = wiese(S, 301, 1100, 170, 450, .13, .24); b = np.zeros_like(w); g = np.zeros_like(w); r = rng(302); halm = halme(S, boe, 600, 1400, 4200, 330)
    for at, zahl, pan, lv in [(3.4, 3, .6, 1.), (11.4, 2, -.7, .75), (13.3, 3, -.7, .9), (20.6, 2, .35, .7)]:                            # Grillen: kurze Gruppen, sehr weit weg
        s = at
        for j in range(zahl): legen(g, s, ton(DREIECK, 2230 * r.uniform(.985, 1.015), [7, 0, 11, 0, 12, 0, 8, 0], 48, glatt=.005), lv * r.uniform(.8, 1), pan); s += r.uniform(.42, .66)
    def ruf(f, v): u = lambda q, vol: ton(DREIECK, f * np.array(q), np.array(vol) * v, 32, glatt=.012); return lib.mix((u([1, 1.03, 1.03, 1.02, 1, .97, .95, .94, .93], [3, 7, 10, 11, 10, 8, 6, 3, 1]), 0, 1), (u([.97, 1, 1], [4, 7, 3]), .62, .7), (u([1, 1.03, 1.02, 1.01, 1, .99, .97, .95, .94, .93], [4, 8, 11, 12, 11, 10, 8, 5, 3, 1]), .80, .9))
    legen(b, 7.3, ruf(370, 1.), 1., -.35); legen(b, 17.3, ruf(330, .8), .7, .65)
    save(HIER, 'nacht', geraet(pegel(w, 0) + pegel(halm, -10) + pegel(fern(b, 1700, .6, 340), 3, 99.5) + pegel(fern(g, 2400, .5, 350), -4, 99.5), 2700, .08, .7, 28), -28, True)
def stadt():
    S = 24.; r = rng(401); w, _ = wiese(S, 402, 800, 170, 380, .2, .4); stimmen, punkte, dinge, wagen, glocke = (np.zeros_like(w) for _ in range(5)); f_ = (ringstufen(S, irr(S, .3, 403, .65, .35), 16, .04), ringstufen(S, irr(S, .3, 404, .65, .35), 16, .04))
    strom = np.stack([rtief(rington(P25, S, G2 + .125 * i) + .8 * rington(DREIECK, S, 2 * G2 + .125 - .25 * i), 520) * f_[i] for i in range(2)], 1)                                           # Straßenlampen und Wohnungen am Netz
    # Stimmen hinter Fenstern: Pulstöne, die durch Silben stolpern, stark gedämpft
    for at, silben, f, pan, lv, sd in [(1.6, 9, 128, -.55, 1., 1), (4.1, 6, 196, -.45, .8, 2), (9.3, 11, 116, .6, 1., 3), (15.2, 7, 208, .15, .8, 4), (17.0, 8, 139, .25, 1., 5), (21.4, 6, 185, -.7, .7, 6)]:
        q = rng(410 + sd); s = at
        for j in range(silben):
            k = q.integers(5, 11); g = f * q.uniform(.9, 1.18) * (1.08 - .02 * j); y = ton((P25, P50)[q.integers(2)], gleit(g, g * q.uniform(.88, 1.06), k, 1), np.minimum(np.arange(k) * 5 + 4, 11) * np.linspace(1, .45, k), TAKT, glatt=.006)
            z = q.uniform(330, 640); legen(stimmen, s, lib.bp(y, z * .7, z * 1.35, 1), lv * q.uniform(.7, 1), pan); s += k / TAKT + q.choice([.02, .05, .14])
    # ein paar warme Punkte: Fenster, die angehen
    for at, f, pan in [(.7, G3, .4), (6.4, D4, -.2), (7.0, H3, -.3), (12.9, G3, .7), (13.7, D4, .65), (19.7, A3, -.5), (23.0, G3, .1)]: legen(punkte, at, ton(DREIECK, f, fall(12, 34, 3.), 32, glatt=.012) + .25 * ton(P50, f, fall(9, 34, 5.), 32, tief=700, glatt=.012), r.uniform(.75, 1), pan)
    legen(dinge, 11.4, lib.mix((rausch([1700, 900, 700], [9, 5, 2], 420, TAKT, tief=1200), 0, .6), (ton(DREIECK, [150, 112, 96, 92], [12, 9, 5, 2]), 0, 1), (ton(DREIECK, [210, 160], [6, 3]), .16, .6)), 1., -.65)       # Tür fällt zu
    for j, s in enumerate([0, .43, .83, 1.27, 1.69]): legen(dinge, 11.75 + s, rausch([1500, 900], [7 - j, 3], 425 + j, FEIN, tief=1300, hoch=300) , .55, -.6 + .1 * j)                                                # Schritte gehen weg
    for at, lang, a, z, lv in [(3.0, 5., -.9, .8, 1.), (18.2, 4.2, .9, -.8, .8)]:                                                          # ein Wagen fährt vorbei
        k = int(lang * 16); u = np.arange(k) / k; v = 13 * np.sin(np.pi * u) ** 2; f = 74 * (1.06 - .12 * u); y = ton(P25, f, v, 16, tief=380, glatt=.03) + rausch(700 + 500 * v / 13, v, 430, 16, tief=520) * .55
        pp = (np.linspace(a, z, len(y)) + 1) * np.pi / 4; place(wagen[:, 0], at, y * np.cos(pp), lv); place(wagen[:, 1], at, y * np.sin(pp), lv)
    for j, lv in enumerate([1., .85]):                                                                                                     # ferne Glocke, zwei Schläge
        legen(glocke, 14.0 + 1.75 * j - 6.2, lib.mix((ton(DREIECK, D4, fall(12, 44, 3.4), 32, glatt=.01), 0, 1), (ton(DREIECK, D4 * 2.4, fall(8, 20, 3.6), 32, glatt=.01), 0, .4), (ton(DREIECK, D3, fall(8, 48, 3.), 32, glatt=.01), 0, .6)), lv, -.1)
    b = pegel(w, -9) + pegel(strom, -8) + pegel(fern(stimmen, 1000, .5, 440), -1.5, 98) + pegel(fern(punkte, 1200, .4, 450), 0, 99) + pegel(fern(dinge, 1200, .5, 460), -1, 99.6) + pegel(wagen, -5) + pegel(fern(glocke, 1200, .7, 470), -1.5, 99)
    save(HIER, 'stadt', geraet(b, 2400, .1, .8, 29), -27, True)

# ================= EINZELKLÄNGE =================
def bau(nr):
    r = rng(500 + nr); q, q2, spaet, klang = [(1., 392, .098, (G3, D3)), (.92, 349, .082, (D3 * 1.26, D3 * .84)), (1.09, 440, .112, (A3, D3))][nr - 1]
    T = [(rausch(gleit(3400, 700, 7), fall(14, 7, 3.4), 510 + nr, FEIN, tief=2200, hoch=220), 0, .55),                                   # Kante setzt auf
         (ton(DREIECK, np.array([225, 150, 108, 86, 74, 67, 62, 59, 57, 56, 55]) * q, [15, 15, 14, 13, 11, 9, 7, 5, 3, 2, 1]), 0, 1.25),      # Gewicht
         (rausch(gleit(1000, 330, 11), fall(13, 11, 2.6), 520 + nr, FEIN, tief=800), 0, .6),                                                  # Kies unter der Platte
         (ton(P25, klang[0], fall(13, 12, 2.8), TAKT, tief=1000), .004, .5), (ton(P50, klang[1], fall(13, 15, 2.6), TAKT, tief=800), .004, .42),  # der Stahl darin
         (ton(B5, gleit(q2, q2 * .8, 4), fall(11, 4, 3.), FEIN, tief=1700), spaet, .42), (rausch(gleit(2600, 1100, 4), fall(13, 4, 3.), 530 + nr, FEIN, tief=2000, hoch=300), spaet, .5),   # Riegel fällt ein
         (ton(DREIECK, np.array([185, 138, 112, 100, 98]) * q, [13, 10, 6, 3, 1]), spaet, .95)]
    for w in np.sort(r.beta(1., 2.2, [8, 10, 7][nr - 1])): T.append((korn(r, .95 - .3 * w, .5 * r.random() ** 3), spaet + .03 + .27 * w, .26 * (1 - w) ** 1.2 * r.uniform(.5, 1)))      # Staub
    save(HIER, f'bauen_{nr}', einzel(T, [.56, .6, .52][nr - 1], 3800, .16, .6, 50 + nr), -19, False)
def bauen_1(): bau(1)
def bauen_2(): bau(2)
def bauen_3(): bau(3)
def abreissen():
    r = rng(560); T = [(ton(B5, [392, 440, 494, 523], [10, 6, 3, 1], FEIN, tief=1700), 0, .3), (rausch(gleit(1500, 3000, 5), fall(11, 5, 2.6), 561, FEIN, tief=2100, hoch=300), 0, .42),        # Riegel springt auf
        (ton(DREIECK, [98, 92, 88, 92, 100, 112, 126, 141, 156, 170], [10, 12, 12, 11, 10, 8, 6, 4, 2, 1]), .03, 1.05),                 # hebt sich vom Boden, wird leichter
        (ton(P50, [D3, D3, D3, D3, D3 * 1.06, D3 * 1.12, D3 * 1.19, D3 * 1.26], [9, 8, 7, 5, 4, 3, 2, 1], TAKT, tief=800), .03, .28),
        (rausch(gleit(1700, 520, 20, 2), np.round(9 * np.sin(np.pi * np.linspace(.12, 1, 20)) ** 1.2), 562, 32, tief=1200, hoch=200), .06, .42)]
    for j in range(15): w = r.beta(1.2, 1.9); T.append((korn(r, 1.05 - .45 * w, r.random() ** 2), .07 + .6 * w, .55 * (1 - .75 * w)))
    T.append((ton(DREIECK, gleit(130, 82, 6), [7, 6, 4, 3, 2, 1]), .52, .6)); save(HIER, 'abreissen', einzel(T, .86, 3600, .16, .8, 56), -20, False)
def geht_nicht():
    T = [(ton(DREIECK, [175, 156, 149, 147, 147], [11, 13, 10, 5, 1], TAKT, glatt=.004), 0, 1), (ton(P50, D3, [6, 7, 5, 2], TAKT, tief=520, glatt=.004), 0, .45), (rausch(900, [8, 4, 1], 571, FEIN, tief=700), 0, .4),
         (ton(DREIECK, [147, 131, 125, 123.5, 123.5, 123.5], [9, 12, 9, 5, 2, 1], TAKT, glatt=.004), .118, 1), (ton(P50, 123.5, [5, 7, 5, 3, 1], TAKT, tief=460, glatt=.004), .118, .45), (rausch(700, [6, 3, 1], 572, FEIN, tief=600), .118, .4)]
    save(HIER, 'geht_nicht', einzel(T, .32, 1500, .1, .5, 57), -23, False)
def klick():
    T = [(ton(B4, [588, 523, 494], [12, 6, 2], FEIN, tief=2300), 0, .55), (rausch([3800, 1700], [12, 4], 581, 256, tief=2700, hoch=500), 0, .55), (ton(DREIECK, [440, 392, 370], [12, 7, 2], FEIN), 0, .6), (ton(DREIECK, [196, 175], [6, 2], FEIN), .012, .5), (ton(B4, [440, 392], [5, 1], FEIN, tief=1800), .031, .4)]
    save(HIER, 'klick', einzel(T, .085, 3800, .08, 0, 58, .02), -26, False)

def stimme(f, lang, v=13, an=2, weich=1400, kern=P25, vib=0., ab=2.2, seed=0):
    """Melodiestimme der Belohnungen: Dreieck, darüber ein gedämpfter Puls, der früher ausklingt, und eine leicht verstimmte zweite Lage"""
    k = int(lang * TAKT); u = np.arange(k) / k; e = np.minimum(1, (np.arange(k) + 1) / an) * np.exp(-ab * u) * np.minimum(1, (1 - u) / .12); w = 1 + vib * .006 * np.sin(2 * np.pi * 4.6 * np.arange(k) / TAKT) * np.clip(u * 3 - .6, 0, 1)
    return ton(DREIECK, f * w, v * e, glatt=.004) + .38 * ton(kern, f * w * 1.0015, v * e * np.exp(-1.6 * u), glatt=.004, tief=weich) + .22 * ton(kern, f * w * .996, v * e * np.exp(-1. * u), glatt=.004, tief=weich * .7, start=.4)
def echo(y, abstand, *stufen):
    """Echo wie früher: dieselbe Note leiser noch einmal, jedes Mal dumpfer"""
    T = [(y, 0, 1.)]; z = y
    for i, g in enumerate(stufen): z = lib.lp(z, 1300 - 350 * i, 1); T.append((z, abstand * (i + 1), g))
    return lib.mix(*T)
def stempel(g=1.): return lib.mix((rausch(gleit(2400, 600, 6), fall(12, 6, 3.4), 590, FEIN, tief=1500, hoch=200), 0, .4 * g), (ton(DREIECK, [190, 130, 98, 82, 75, 73.5, 73.5, 73.5], [15, 14, 12, 9, 6, 4, 2, 1]), 0, 1.1 * g))
def vertrag():
    T = []; r = rng(600)
    for s, l in [(0, 5), (.052, 4), (.098, 7), (.172, 4), (.215, 9)]: T.append((rausch(np.linspace(2300, 3300, l) * r.uniform(.85, 1.1), np.round(np.linspace(7, 3, l)), r.integers(1 << 30), FEIN, tief=2200, hoch=600), s, .40))     # Unterschrift
    T.append((stempel(.95), .40, 1))
    for f, v in [(C3, 11), (G3, 8), (C4, 8), (E4, 9)]: T.append((stimme(f, .52, v, 2, 1100, P50, 0, 1.6), .42 + .012 * (f > 200) + .01 * (f > 300), .34))
    for f, v in [(G2, 12), (D3, 9), (H3, 9), (D4, 10), (G4, 5)]: T.append((stimme(f, 1.15, v, 2, 1100, P50, .5, 2.4), .86 + .012 * (f > 200) + .012 * (f > 270), .34))
    save(HIER, 'vertrag', einzel(T, 2.1, 3200, .2, 1., 60, .2, .7), -19, False)
def stufe():
    # Auftakt, Schritt, Ankunft im tiefen G, und erst dort hebt sich die Melodie noch einmal: ein Horn aus Dreieck und Puls. Mit der Ankunft setzt sich das neue Haus.
    T = [(echo(stimme(D4, .22, 11, 1, 1500), .30, .2), 0, .5), (echo(stimme(G4, .46, 13, 2, 1500), .30, .24, .1), .20, .5), (echo(stimme(A4, .52, 15, 2, 1700, P25, .5, .9), .30, .2), .64, .66), (echo(stimme(H4, 1.6, 13, 4, 1400, P25, 1.1, 2.1), .40, .2, .09), 1.10, .52)]
    for f, v in [(C3, 11), (G3, 8), (E4, 8)]: T.append((stimme(f, .47, v, 3, 900, P50, 0, 1.), .20 + .010 * (f > 180), .34))
    for f, v, l, s in [(G2, 14, 2.0, 0), (D3, 11, 1.95, .014), (G3, 10, 1.9, .028), (D4, 6, 1.85, .042), (C4, 6, .46, .042), (H3, 9, 1.45, .46)]: T.append((stimme(f, l, v, 3, 900, P50, .6, 1.9), .64 + s, .34))      # C4 löst sich nach H3
    T.append((stempel(.8), .635, 1)); save(HIER, 'stufe', einzel(T, 2.9, 3600, .22, 1., 61, .3, .8), -18, False)
def forschung():
    # gestapelte Quinten, die offen stehen bleiben, der letzte Ton kommt später als erwartet
    T = [(ton(B4, [523, 440], [7, 2], FEIN, tief=1800), 0, .2)]
    for f, s, l, v in [(A3, 0, .5, 11), (E4, .13, .5, 11), (H4, .26, .75, 12), (CIS5, .72, 1.15, 10)]: T.append((echo(stimme(f, l, v, 1, 1300, P12, .7 * (f > 500), 2.6), .195, .30, .14), s, .46))
    for f, s, v in [(D3, .26, 11), (FIS4 / 2, .74, 7), (A3, .74, 7)]: T.append((stimme(f, 2.2 - s - .1, v, 6, 700, P50, .5, 1.8), s, .36))
    save(HIER, 'forschung', einzel(T, 2.3, 3400, .22, 1.2, 62, .3, .8), -19, False)

def szene(S):
    """eine kleine laufende Fabrik zum Anhalten: Brummen, Turbine, etwas Lüfterrauschen"""
    lagen = [(rtief(rington(welle(1, .6, .5, .5, .2, .3), S, G2), 1400), 0), (rington(DREIECK, S, D4) + .4 * rtief(rington(P25, S, D4 + .4), 1500), -4), (rington(DREIECK, S, H4) + .3 * rtief(rington(P25, S, H4 - .5), 1800), -8), (rtief(rington(P25, S, G3 + .3), 1000), -5), (rband(ringrausch(S, 2400, 620), 300, 1100), -10)]
    return sum(pegel(a, b) for a, b in lagen)
def zaehlwerk(v, rate, grund, laut_):
    """ein Zählwerk, das an derselben Geschwindigkeit hängt: die Schläge rücken auseinander und werden tiefer"""
    ph = np.cumsum(v) / SR * rate; T = []
    for k in range(1, int(ph[-1]) + 1):
        i = int(np.searchsorted(ph, k)); q = .3 + .7 * min(1, v[i]); a = laut_ * (.55 + .45 * min(1, v[i] * 1.5)); T.append((lib.mix((rausch([2800 * q, 1100 * q, 700], [12, 6, 2], 630 + k, FEIN, tief=2000, hoch=250), 0, .35), (ton(DREIECK, np.array([300, 235, 205, 196, 196]) * grund * q, [14, 10, 6, 3, 1], FEIN if q > .6 else TAKT), 0, .8)), i / SR, a))
    return T
def tempo(b, v):
    """spielt b mit wechselnder Geschwindigkeit ab, so läuft das ganze Gerät langsamer: Tonhöhe, Takt und Rauschen zusammen"""
    p = np.cumsum(v); return np.interp(p, np.arange(len(b)), b)
def treppe(y, takt=32, glatt=.006): N = len(y); s = SR // takt; return uniform_filter1d(np.repeat(y[::s], s)[:N], n(glatt), mode='nearest')
def strom_weg():
    S = 3.; x = t(S); w = np.clip((x - .10) / 2.75, 0, 1); v = treppe(np.maximum(.012, (1 - w) ** 1.55), 32, .012); laut_ = np.round(15 * (1 - w) ** .6) / 15
    y = tempo(szene(3.), v) * treppe(laut_, 32, .006); uhr = zaehlwerk(v, 8.6, 1., 1.5)
    T = [(y, 0, .30), (rausch(gleit(2200, 500, 7), fall(13, 7, 3.2), 641, FEIN, tief=1500, hoch=200), .085, .55), (ton(DREIECK, [200, 140, 104, 84, 74, 68, 64], [14, 13, 10, 7, 4, 2, 1]), .085, 1.)] + uhr[:-1]      # der Schalter fällt, alles läuft aus
    s = uhr[-1][1]; T += [(ton(DREIECK, [104, 82, 68, 60, 55, 52], [12, 11, 8, 5, 3, 1]), s, 1.), (rausch([1000, 700, 500], [8, 4, 1], 642, TAKT, tief=800), s, .4)]                                                  # das Rad bleibt stehen
    save(HIER, 'strom_weg', einzel(T, s + .55, 3600, .16, 1.4, 64, .15, .6), -18, False)
def strom_da():
    S = 2.75; x = t(S); w = np.clip((x - .12) / 1.12, 0, 1); v = treppe(.05 + .95 * (1 - (1 - w) ** 1.9) + .04 * np.exp(-((x - 1.30) / .12) ** 2), 32, .012)
    laut_ = np.clip((x - .1) / .5, 0, 1) ** .7 * np.where(x < 1.35, 1, np.clip(1 - (x - 1.35) / 1.2, 0, 1) ** 1.3); y = tempo(szene(3.), v) * treppe(np.round(15 * laut_) / 15, 32, .006)
    T = [(rausch(gleit(3000, 800, 6), fall(14, 6, 3.2), 651, FEIN, tief=1900, hoch=250), 0, .55), (ton(DREIECK, [240, 165, 120, 96, 84, 78], [15, 13, 9, 6, 3, 1]), 0, 1.05), (ton(B5, [330, 262], [10, 3], FEIN, tief=1500), .06, .35), (y, 0, .20)]
    T += [(a, b, g) for a, b, g in zaehlwerk(v, 8.5, 1., .6) if b < 1.3]
    for f, s, v_ in [(G3, 1.24, 11), (D4, 1.37, 11), (H4, 1.55, 10)]: T.append((echo(stimme(f, .95, v_, 1, 1200, P50, 0, 2.2), .22, .25), s, .46))           # Fenster gehen an
    T += [(stimme(G2, 1.4, 14, 4, 800, P50, 0, 1.8), 1.24, .55), (stimme(D3, 1.35, 9, 6, 700, P50, .4, 1.8), 1.30, .4)]; save(HIER, 'strom_da', einzel(T, 2.85, 3600, .2, 1.2, 65, .3, .8), -18, False)
ALLE = dict(tag=tag, nacht=nacht, mine=mine, band=band_, kraftwerk=kraftwerk, windrad=windrad, leitung=leitung, stadt=stadt, hacke=hacke, bauen_1=bauen_1, bauen_2=bauen_2, bauen_3=bauen_3,
            abreissen=abreissen, geht_nicht=geht_nicht, klick=klick, vertrag=vertrag, stufe=stufe, forschung=forschung, strom_weg=strom_weg, strom_da=strom_da)
def eins_bauen(k): ALLE[k](); return k
if __name__ == '__main__':
    import multiprocessing as mp, time
    a = time.time(); namen = sys.argv[1:] or list(ALLE)
    with mp.Pool(min(2, len(namen))) as p:
        for k in p.imap_unordered(eins_bauen, namen): print('fertig', k, round(time.time() - a, 1), 's', flush=True)
