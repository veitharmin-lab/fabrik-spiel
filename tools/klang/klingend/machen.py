"""Klingende Fabrik: alles in D-Dorisch (Kern D F G A C, a' = 440 Hz), gemeinsames 8-s-Raster, Rad 90 Schläge pro Minute.
Aufruf: python3 klingend/machen.py [name ...]
Aufbau: erst die Klangkörper (Holz, Stein, Filzklavier, Kalimba, Glas, Pfeife, Kohle), dann die 20 Klänge, die nur diese Körper benutzen."""
import os, sys
os.environ.setdefault('OMP_NUM_THREADS', '1')
HIER = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(HIER))
import numpy as np
from scipy import signal
from lib import *

TAKT = 2 / 3                                  # eine Raste des Rades
NOTEN = dict(C=0, D=2, E=4, F=5, G=7, A=9, B=11)
def hz(name): return 440 * 2 ** ((NOTEN[name[0]] + 12 * int(name[1:]) - 57) / 12)   # hz('A4') = 440
def cent(c): return 2 ** (c / 1200)

# ---------- gemeinsamer Raum: ein Hof mit Holz und Stein, dunkel ----------
def raum(x, nass=.16, sec=.75): return reverb(x, sec, 2300, nass, 9, .014)
def raum_ring(x, nass=.16, sec=.75): return creverb(x, sec, 2300, nass, 9, .014)
def dach(x, f=7000):                           # gleiche Helligkeit für alle Einzelklänge
    F = np.fft.rfftfreq(2 * len(x), 1 / SR); y = np.fft.irfft(np.fft.rfft(x, 2 * len(x)) / np.sqrt(1 + (F / f) ** 4) / np.sqrt(1 + (28 / np.maximum(F, 1e-3)) ** 6), 2 * len(x))[:len(x)]
    k = n(.012); y[-k:] *= np.linspace(1, 0, k); y[:8] *= np.linspace(0, 1, 8); w = np.hanning(len(y)); return y - w * y.sum() / w.sum()
def dach_ring(x, f=7000): return cfilter(x, lambda F: 1 / np.sqrt(1 + (F / f) ** 4))
def kurz(x, sec, aus=.12):                     # auf Länge bringen, sauber ausklingen
    y = np.zeros(n(sec)); m = min(len(x), len(y)); y[:m] = x[:m]; k = n(aus); y[-k:] *= np.cos(np.linspace(0, np.pi / 2, k)) ** 2; return y

# ---------- Klangkörper ----------
def koerper(freqs, zeiten, amps, sec, kontakt=.002, rau=0., seed=1):
    """Teiltöne, angeregt von einem weichen Stoß: kontakt = Berührzeit in s über beide Flanken (lang = Filz, kurz = Stahl), rau = Körnigkeit der Berührung"""
    x = t(sec); y = np.zeros(len(x)); r = rng(seed)
    for f, d, a in zip(freqs, zeiten, amps):
        if f < 14000: y += a * np.exp(-6.9 * x / d) * np.sin(2 * np.pi * f * x)
    k = max(3, n(kontakt * .5)); w = np.hanning(k + 2)[1:-1]; e = w / w.sum()
    if rau: e = e + rau * r.standard_normal(k) * w / np.sqrt(k) / 3
    y = signal.fftconvolve(y, e)[:len(x)]; q = min(len(y), n(.02)); y[-q:] *= np.linspace(1, 0, q); return y
def hauch(T, lo, hi, seed, steil=2.5):          # Luft im Ring: rosa geneigt und steil begrenzt, sonst klingt alles nach Wasserfall
    return cnoise(T, lambda f: band(f, lo, hi, steil) / np.sqrt(f + 40), seed)
def puff(sec, lo, hi, seed, an=.001, kurve=6.): return bp(noise(sec, seed), lo, hi, 1) * ad(sec, an, curve=kurve)

def holz(f, sec=1.5, kraft=.7, seed=1, trocken=1., kiste=.45):
    """tiefer Holzstab mit Resonanzrohr. kiste = wie viel hohler Holzkasten mitklopft"""
    r = rng(seed); f = f * cent(r.normal(0, 3)); d = 1.55 * (110 / f) ** .3 * trocken; s = lambda a: 1 + r.normal(0, a)
    y = koerper([f, f * cent(5), f * 3.93 * s(.004), f * 9.3 * s(.008), f * 2.41 * s(.01), f * 5.9 * s(.01)],
                [d, d * 1.3, d * .3, d * .1, d * .11, d * .07],
                [.85, .2, .72 * kraft + .16, .36 * kraft, .2 * kiste, .22 * kiste * kraft], sec, .0034 - .0022 * kraft, .4, seed)
    kasten = koerper([185 * s(.02), 318 * s(.02), 495 * s(.02), 760 * s(.02)], [.09, .07, .05, .035], [.5, .5, .45, .3], .14, .0022, 1.2, seed + 1)
    return mix((y, 0, 1), (kasten, 0, kiste * (.4 + .25 * kraft)), (puff(.035, 350, 2000, seed + 2, .0006), 0, .16 * kiste * kraft + .03))
def stein(f, sec=.5, kraft=.7, seed=1, klang=1., ton=1.):
    """gestimmter Stein: kurzer Ton, spröde Obertöne, trockener Aufschlag. Der Ton ist nur ein Teil, die Bruchkante der andere"""
    r = rng(seed); s = lambda a: 1 + r.normal(0, a); d = .19 * (500 / f) ** .5 * klang
    y = koerper([f, f * cent(9 + r.normal(0, 4)), f * 1.71 * s(.03), f * 2.76 * s(.012), f * 4.1 * s(.03), f * 5.4 * s(.02)],
                [d, d * .6, d * .24, d * .55, d * .22, d * .16], [.75 * ton, .2 * ton, .4, .5 * kraft + .12, .36 * kraft, .24 * kraft], sec, .0016 - .0010 * kraft, 1., seed)
    kante = koerper([r.uniform(820, 1100), r.uniform(1300, 1700), r.uniform(2000, 2500), r.uniform(2900, 3400)], [.032, .022, .015, .010], [.7, .7, .45, .2], .06, .0006, 1.6, seed + 7)
    return mix((y, 0, 1), (kante, 0, .30 + .25 * kraft), (puff(.03, 500, 2600, seed + 1, .0005), 0, .16 * kraft))
_kasten = {}
def resonanz(seed, lo, hi, m, lang, knick):
    """Impulsantwort eines Körpers mit vielen dichten Eigentönen (Resonanzboden, Blechrutsche), Energie 1"""
    if seed not in _kasten:
        r = rng(seed); f = lo * (hi / lo) ** np.sort(r.random(m)); y = koerper(f, lang * (400 / f) ** .4 * r.uniform(.5, 1.35, m), r.choice([-1, 1], m) * r.uniform(.3, 1, m) / (1 + (f / knick) ** 2) ** .7, lang * 1.8, .0008, 0, seed); _kasten[seed] = y / np.sqrt((y ** 2).sum())
    return _kasten[seed]
def filz(f, sec=2.6, kraft=.5, seed=1):
    """Klavier mit Filz vor den Saiten: drei Saiten je Ton, schnelles und langsames Ausklingen, Filzhammer, Holz der Mechanik, Resonanzboden"""
    r = rng(seed); B = .00035 * (f / 262) ** 1.2; d1 = 4.2 * (262 / f) ** .6; F, D, A = [], [], []
    for k in range(1, 15):
        fk = k * f * np.sqrt(1 + B * k * k); a = np.exp(-(.82 - .45 * kraft) * (k - 1)) * (abs(np.sin(np.pi * k * .125)) + .05) / .4; d = d1 / (1 + .38 * (k - 1))
        for v, w in ((-.9, .36), (.1, .34), (1.1, .30)): c = v + r.normal(0, .3); F += [fk * cent(c)] * 2; D += [d * .3, d]; A += [a * w * .52, a * w * .48]
    y = koerper(F, D, A, sec, .0034 - .0018 * kraft, .1, seed)
    mechanik = koerper([92, 171, 264, 410, 730], [.10, .08, .05, .03, .02], [.6, .5, .4, .3, .15], .16, .003, 1., seed + 3); hammer = lp(hp(noise(.03, seed + 4), 180, 1), 1400) * ad(.03, .0015)
    y = mix((y, 0, 1), (mechanik, 0, .12), (hammer, 0, .07)); return y + .4 * signal.fftconvolve(y, resonanz(88, 75, 2600, 70, .22, 900))[:len(y)]
def kalimba(f, sec=1.6, kraft=.6, seed=1):
    """Zunge aus Federstahl auf einem Holzkasten, mit dem Daumen gezupft"""
    r = rng(seed); s = lambda a: 1 + r.normal(0, a); d = 1.5 * (440 / f) ** .4
    y = koerper([f, f * cent(3), f * 2 * s(.002), f * 5.62 * s(.006), f * 3.1 * s(.01)], [d, d * .55, d * .35, d * .10, d * .08], [1, .35, .1, .16 * kraft, .1 * kraft], sec, .0022, .3, seed)
    kiste = koerper([172, 297, 455], [.11, .08, .05], [.6, .45, .3], .16, .003, .8, seed + 1)
    return mix((y, 0, 1), (kiste, 0, .22), (puff(.02, 900, 3000, seed + 2, .0005), 0, .05))
def glocke(f, sec=3., seed=1):
    """kleine ferne Rathausglocke, Schlagton f"""
    r = rng(seed); R = [.5, 1, 1.19, 1.5, 2, 2.52, 3.01, 4.1]; return koerper([f * q * (1 + r.normal(0, .001)) for q in R] + [f * 1.0012, f * .5006], [3.2, 2., 1.5, 1.1, 1.1, .5, .35, .2, 2.0, 3.], [.4, .7, .4, .25, .5, .2, .13, .06, .3, .2], sec, .0014, .1, seed)

def zittern(N, lo, hi, seed, ring):            # Turbulenz: schwankt um 0, Effektivwert 1
    if ring: return cnoise(N / SR, lambda f: band(f, lo, hi, 3), seed)
    x = lp(lp(hp(noise(N / SR + .3, seed), lo, 1), hi), hi)[n(.3):][:N]; return x / (np.sqrt(np.mean(x ** 2)) + 1e-12)
def pfeife(f, laut, teile, luft=.25, seed=1, ring=False):
    """Orgelpfeife oder Flöte mit Luft. f = Hz oder Verlauf, laut = Hüllkurve (gibt die Länge vor), teile = Stärke der Obertöne, luft = Anteil Atem am Ton"""
    N = len(laut); r = rng(seed)
    if ring: f = max(1, round(f * N / SR)) * SR / N
    phi = 2 * np.pi * (np.cumsum(np.full(N, float(f)) if np.isscalar(f) else f) / SR); y = np.zeros(N)
    for k, a in enumerate(teile, 1):
        w = 1 + luft * .5 * zittern(N, 1, 9 + 2 * k, seed * 31 + k, ring) + luft * .55 * zittern(N, 10, 34 + 8 * k, seed * 57 + k, ring)
        y += a * laut ** (1 + .22 * (k - 1)) * w * np.sin(k * phi + r.random() * 6.28)
    return y
def glas(f, laut, seed=1, ring=False):
    """gestrichenes Glas: fast nur Grundton, langsam schwebend, Reiben als feines Flattern"""
    N = len(laut); y = np.zeros(N); r = rng(seed)
    for j, (q, a) in enumerate(((1, 1), (cent(2.2), .5), (2.32, .10), (4.25, .025))):
        F = f * q
        if ring: F = max(1, round(F * N / SR)) * SR / N
        y += a * laut * (1 + .16 * zittern(N, 2, 7, seed * 11 + j, ring) + .06 * zittern(N, 12, 30, seed * 13 + j, ring)) * np.sin(2 * np.pi * F * np.arange(N) / SR + r.random() * 6.28)
    return y

def kohle(sec, dichte, seed, tief=350, hoch=2600, blech=.6, grob=1.6, schleif=.2):
    """Kohlestücke rutschen: viele einzelne körnige Stöße (dichte = Stöße pro s, Verlauf), jedes Stück bricht anders und keins klingt als sauberer Ton. Dazu das Schleifen und die Blechrutsche, die mitklingt"""
    r = rng(seed); N = n(sec); M = N + n(.3); d = np.broadcast_to(np.asarray(dichte, float), N); y = np.zeros(M); treffer = np.flatnonzero(r.random(N) < d / SR)
    art = r.integers(0, 24, len(treffer)); kraft = np.minimum(r.pareto(grob, len(treffer)) + .15, 3.) * (d[treffer] / d.max()) ** .3; L = n(.030); x = np.arange(L) / SR
    for a in range(24):
        i = treffer[art == a]; g = kraft[art == a]; f0 = tief * (hoch / tief) ** ((a + r.random()) / 24)
        k = r.standard_normal(L) * np.exp(-x / (.0026 * (900 / f0) ** .6)); k = lp(hp(k, f0 * .6, 1), f0 * 1.5); imp = np.zeros(M); np.add.at(imp, i, g * r.choice([-1, 1], len(i))); y += signal.fftconvolve(imp, k / np.abs(k).max())[:M]
    if schleif: h = np.maximum(0, lp(np.concatenate([d / d.max(), np.zeros(M - N)]), 25, 1)) * np.maximum(.1, 1 + .8 * zittern(M, 5, 40, seed + 3, False)); z = lp(hp(noise(M / SR, seed + 5)[:M], tief * .8, 1), hoch * .7); y += schleif * z / np.sqrt(np.mean(z ** 2)) * h
    if blech: y += blech * 1.6 * signal.fftconvolve(y, resonanz(77, 210, 3200, 46, .10, 1500))[:M]
    return y
def buckel(sec, spitze, an=1.5, ab=2.5):       # Verlauf mit einem Gipfel, 0..1
    u = t(sec) / sec; return np.where(u < spitze, (u / spitze) ** an, ((1 - u) / (1 - spitze)) ** ab)
def klinke(seed, f=1.):
    """Sperrklinke am Rad: Holz auf Eisen, klein und dumpf"""
    r = rng(seed); s = lambda: f * (1 + r.normal(0, .025)); return mix((koerper([hz('D4') * s(), hz('A4') * s(), 905 * s(), 1490 * s()], [.075, .06, .035, .018], [.7, .8, .5, .22], .12, .0013, .9, seed), 0, 1), (koerper([hz('A4') * s(), 700 * s()], [.03, .02], [.5, .4], .05, .0015, .9, seed + 1), r.uniform(.018, .03), .45))
def hebel(seed, kraft=1.):
    """schwerer Schalthebel aus Eisen, schlägt an: Klang der Oberfläche und des Netzes"""
    r = rng(seed); s = lambda: 1 + r.normal(0, .01); return mix((koerper([hz('D2') * 1.02, 118, 203 * s()], [.22, .13, .09], [1, .6, .4], .3, .005, .6, seed), 0, .9 * kraft),
        (koerper([hz('A3') * s(), 371 * s(), 586 * s(), 893 * s(), 1340 * s(), 2090 * s()], [.16, .12, .10, .07, .045, .025], [.5, .5, .5, .35, .25, .12], .25, .0011, .7, seed + 1), 0, .55), (puff(.03, 400, 1800, seed + 2, .0005), 0, .1))

# ---------- Schleifen ----------
def mine():
    T = 8.; b = np.zeros(n(T)); r = rng(40)
    # Holzstäbe auf den Rasten, mit Lücken: zwei Umdrehungen, die zweite antwortet der ersten
    for schritt, ton, k in ((0, 'D2', .42), (0, 'D3', .7), (2, 'A2', .62), (3, 'D3', .5), (5, 'C3', .42), (6, 'D2', .38), (6, 'D3', .5), (6, 'A2', .4), (8, 'G2', .58), (9, 'A2', .5), (9, 'D3', .3)):
        place(b, schritt * TAKT + abs(r.normal(0, .003)), holz(hz(ton), 1.8, k, 100 + schritt * 3 + ord(ton[0])), k * 1.0)
    for s in range(12): place(b, s * TAKT, klinke(200 + s), .95 * r.uniform(.75, 1.15) * (1.15 if s % 6 == 0 else 1))
    # Seil und Motorhaus: dunkles Brummen auf D, zieht nach jeder Raste kurz an
    zug = np.zeros(n(T)); [place(zug, s * TAKT, np.exp(-t(.66) / .22) * np.minimum(1, t(.66) / .05), r.uniform(.8, 1.1)) for s in range(12)]
    zug = cfilter(zug, lambda f: 1 / (1 + (f / 9) ** 2)); motor = sum(a * csine(T, hz('D2') * k, k * 1.7) * cwobble(T, 5, .4, 300 + k) for k, a in ((1, .5), (2, 1), (3, .55), (4, .4), (6, .22), (8, .1)))
    b += .055 * motor * (.45 + .75 * zug) + .045 * hauch(T, 160, 620, 310) * (.2 + zug) * cwobble(T, 25, .5, 311)
    # Kohle: fünfmal, jedes Mal anders lang, dicht und schwer
    for i, (at, dauer, dicht, gipfel, kl, g) in enumerate(((.98, 1.05, 260, .22, 1700, 1.), (2.47, .75, 170, .3, 1500, .8), (4.22, 1.25, 300, .35, 1800, .95), (5.70, .6, 130, .2, 1450, .72), (7.18, 1.1, 230, .5, 1650, .9))):
        k = kohle(dauer, dicht * buckel(dauer, gipfel, 1.2, 1.9) + 1, 400 + i, 330, kl * 1.55, .65); place(b, at, k, .095 * g)
        for j in range(3 + i % 3): f = r.choice([196, 262, 294, 349]) * r.uniform(.97, 1.03); place(b, at + dauer * gipfel + r.uniform(.05, .8) * dauer * .8, koerper([f, f * 1.7, f * 2.6], [.07, .04, .025], [1, .5, .3], .1, .0022, .8, 450 + i * 7 + j), .18 * g * r.uniform(.5, 1))
    return dach_ring(raum_ring(b, .17), 5500)

def kraftwerk():
    T = 8.; b = np.zeros(n(T))
    offen, gedackt = [1, .66, .46, .30, .19, .12, .08, .05], [1, .10, .50, .06, .26, .04, .12, .02, .06]
    stimmen = (('D2', gedackt, .46, ((0, .62), (1.9, 1), (4.1, .55), (6.0, .95))), ('A2', offen, .42, ((.4, .52), (2.3, 1), (4.4, .48), (6.3, .92))), ('D3', offen, .38, ((0, .55), (2.0, .95), (4.2, .56), (5.8, 1))),
               ('A3', offen, .34, ((.6, .36), (2.6, 1), (4.7, .32), (6.6, .85))), ('D4', offen, .20, ((.5, .30), (2.8, 1), (4.8, .32), (6.7, .8))), ('A4', offen, .035, ((0, .4), (3.1, 1), (5.2, .5), (7, .9))))
    for i, (ton, teile, g, huell) in enumerate(stimmen):
        e = cenv(T, huell); b += g * pfeife(hz(ton), e, teile, .22, 500 + i, True); b += .42 * g * pfeife(hz(ton) + (.25 if i % 2 else .375), e, teile, .3, 520 + i, True)
    atem = cenv(T, ((0, .7), (2.1, 1), (4.2, .66), (6.1, .95)))
    # Feuer: tiefes Fauchen, flackert, dazu Glut, die leise knackt
    flackern = np.maximum(.15, cwobble(T, 7, .75, 541)) * cwobble(T, 1.2, .35, 542); b += .20 * hauch(T, 60, 300, 540) * flackern
    b += .078 * hauch(T, 280, 800, 543) * np.maximum(.1, cwobble(T, 11, .85, 544)) * atem
    glut = kohle(T, 9 + 8 * cwobble(T, .8, .9, 545), 546, 380, 1700, .1, 2.8, 0.); g = np.zeros(n(T)); place(g, 0, glut); b += .16 * g
    # Dampf und Turbine: Luft auf A und D, atmet mit
    turbine = lambda f: sum(a / (1 + ((f - hz(q)) / w) ** 2) for q, a, w in (('A4', 1, 9), ('D5', .8, 12), ('A5', .3, 22), ('D6', .12, 35)))
    b += .11 * cnoise(T, turbine, 550) * atem + .15 * hauch(T, 900, 2200, 551, 2) * np.roll(atem, n(.7)) ** 5 * cwobble(T, 6, .35, 552)
    # Generator: Kupfer und Eisen, viele leise Obertöne über D1
    gen = sum((1 / k ** .8) * csine(T, hz('D1') * k, k * k * .9) * cwobble(T, 3, .35, 560 + k) for k in range(2, 17)); b += .035 * gen
    return dach_ring(raum_ring(b, .15), 5000)

def windrad():
    T = 8.; b = np.zeros(n(T)); x = t(T); P = (.3, 2.3, 4.3, 6.3)
    def blatt(p, auf, ab, versatz=0.):          # Hüllkurve eines Blattes im Ring, Gipfel genau bei p
        d = (x - p - versatz + T / 2) % T - T / 2; return np.exp(-np.abs(d / np.where(d < 0, auf, ab)) ** 1.7)
    for i, (p, g) in enumerate(zip(P, (1, .93, 1.04, .9))):
        # Luft: helles zuerst, dunkles zuletzt, so zieht das Blatt vorbei
        b += .8 * g * (.36 * hauch(T, 850, 1700, 600 + i) * blatt(p, .34, .20, -.10) + .30 * hauch(T, 380, 820, 610 + i) * blatt(p, .46, .30)
                  + .13 * hauch(T, 130, 330, 620 + i) * blatt(p, .34, .42, .07) + .14 * hauch(T, 65, 130, 630 + i) * blatt(p, .12, .26, .03))
        # Flötenluft: Atem um die Töne herum und ein ruhiger, leiser Ton darin
        unten, oben = (('D4', 'A4'), ('D4', 'G4'), ('D4', 'A4'), ('C4', 'G4'))[i]
        for ton, a, v in ((unten, .8, .02), (oben, 1., 0.)):
            F = hz(ton); e = blatt(p, .52, .40, v); b += g * a * (.46 * cnoise(T, lambda f: sum(q / (1 + ((f - F * k) / (14 + 7 * k)) ** 2) for k, q in ((1, 1), (2, .4), (3, .16))), 640 + i * 5 + int(F)) * e + .62 * pfeife(F, e, [1, .3, .2, .08], .35, 660 + i * 5 + int(F) % 7, True))
    # zwischen den Blättern: ruhiger Wind am Turm, Generator auf D und A
    b += .19 * hauch(T, 150, 700, 680) * cwobble(T, .9, .3, 681)
    b += .075 * sum(a * csine(T, hz('D3') * k, k) * cwobble(T, 2.5, .3, 690 + int(2 * k)) for k, a in ((1, 1), (1.5, .5), (2, .55), (3, .3), (4, .18)))
    return dach_ring(raum_ring(b, .16), 5200)

def band_():
    T = 8.; x = t(T); r = rng(70); b = np.zeros(n(T))
    # weicher Besen auf Leder: viele feine Fasern statt Rauschen, streicht hin (eine Raste) und her (eine Raste)
    strich = lambda versatz: np.interp((x - versatz) % (2 * TAKT), [0, .30, .85, 2 * TAKT], [.04, 1, .14, .04])
    for lo, hi, v, dichte, g, s in ((380, 1250, 0., 900, .062, 700), (300, 850, TAKT, 800, .050, 701)):
        f = kohle(T, dichte * strich(v) * cwobble(T, 1.1, .3, s + 5), s, lo, hi, 0., 3., 0.); place(b, 0, f, g)
    b += .10 * hauch(T, 260, 700, 704, 3) * (.7 + .3 * strich(.2))
    # Rollen aus Holz, sehr dumpf, nur auf jeder Raste, jede ein wenig anders
    for s in range(12): f = hz(('D3', 'A2', 'D3', 'C3')[s % 4]); place(b, s * TAKT + r.uniform(0, .015), koerper([f, f * 2.4, f * 3.9], [.11, .06, .04], [1, .4, .3], .15, .008, .8, 720 + s), .11 * r.uniform(.55, 1.1))
    return dach_ring(raum_ring(b, .10), 3200)

def leitung():
    T = 8.; b = np.zeros(n(T)); r = rng(80)
    for k, a in ((1, .55), (2, 1), (3, .55), (4, .62), (5, .18), (6, .30), (8, .12)): b += .17 * a * csine(T, hz('A2') * k, k * 2.1) * cwobble(T, .7, .25, 800 + k)
    b += .10 * sum(csine(T, hz('A3') * q) for q in (1.0011, .9983)) + .03 * hauch(T, 200, 900, 809)
    # gestrichenes Glas, einzelne Töne kommen und gehen
    for i, (ton, p, br, g) in enumerate((('A5', .6, 1.5, .10), ('D6', 3.1, 1.3, .055), ('G5', 4.6, 1.4, .08), ('C6', 6.7, 1.2, .05))):
        d = (t(T) - p + T / 2) % T - T / 2; b += g * glas(hz(ton), np.exp(-(d / br) ** 2), 820 + i, True)
    for at, m in ((2.17, 5), (5.83, 3)):        # winziges Knistern
        for j in range(m): place(b, at + r.uniform(0, .11), koerper([r.uniform(1700, 2900), r.uniform(3000, 4200)], [.008, .005], [1, .5], .012, .0004, .5, 840 + j + int(at)), .16 * r.uniform(.3, 1))
    return dach_ring(raum_ring(b, .2), 6000)

# Kohle schlagen: kräftige Schläge treffen tiefe Steine, leichte Schläge kleine helle. Der Ton steckt im Bruch, er steht nicht davor
STARK, LEICHT = ('D4', 'G4', 'F4', 'D4', 'A4', 'D4', 'C4', 'G4', 'D4', 'F4'), ('A4', 'D5', 'C5', 'A4', 'D5', 'G4', 'C5', 'D5', 'A4', 'F5')
def hacke():
    T = 8.; b = np.zeros(n(T)); r = rng(90)
    for k in range(20):
        at = .1 + k * .4; stark = k % 2 == 1; g = r.uniform(.88, 1.08) if stark else r.uniform(.50, .68); f = hz((STARK if stark else LEICHT)[k // 2]) * cent(r.normal(0, 7)); s = lambda: 1 + r.normal(0, .04); kr = .8 if stark else .5
        place(b, at, stein(f, .5, kr, 900 + k, r.uniform(.6, .95), .85 if stark else .62), g * .74)
        place(b, at, kohle(.06, 2500 * np.exp(-t(.06) / .018) + 1, 930 + k, 480, 2000, 0, 2.5, .3), g * (.24 if stark else .14))          # Knirschen im Moment des Schlags
        place(b, at, koerper([1180 * s(), 1930 * s(), 2870 * s(), 4100 * s()], [.035, .024, .015, .010], [.6, .45, .22, .08], .05, .0005, .5, 950 + k), g * .17)   # Eisenspitze
        place(b, at, koerper([92 * s(), 151 * s(), 236 * s()], [.10, .08, .06], [.8, .8, .6], .16, .0045, .7, 970 + k), g * (.42 if stark else .20))             # Boden
        if stark:                               # ein Stück löst sich: Bröckeln, dann zwei bis vier Hüpfer
            dauer = r.uniform(.22, .36); place(b, at + .02, kohle(dauer, r.uniform(140, 300) * np.exp(-t(dauer) / r.uniform(.05, .10)) + 1, 1000 + k, 450, r.uniform(1700, 2300), 0, 1.6, .12), .40 * r.uniform(.7, 1.15))
            z, schritt, f0 = at + r.uniform(.09, .15), r.uniform(.06, .10), r.uniform(520, 900)
            for j in range(r.integers(2, 5)): place(b, z, stein(f0 * s(), .08, .4, 1030 + k * 5 + j, .3, .4), .24 * .62 ** j); z += schritt; schritt *= r.uniform(.6, .8)
        else: place(b, at + .015, kohle(.16, 90 * np.exp(-t(.16) / .05) + 1, 1140 + k, 500, 2000, 0, 1.7, 0.), .18)
    return dach_ring(raum_ring(b, .16), 4200)

# ---------- Landschaft, stereo ----------
def ort(buf, at, snd, gain, wo, fern=.5):
    """Ereignis im Stereobild: wo = -1..1, fern = Anteil Raum"""
    w = signal.fftconvolve(snd, room(1.5, 1900, 21, .03)); w2 = signal.fftconvolve(snd, room(1.5, 1900, 22, .03)); a = (wo + 1) * np.pi / 4; v = n(.0004 * abs(wo))
    for c, g, hall, sp in ((0, np.cos(a), w, v if wo > 0 else 0), (1, np.sin(a), w2, v if wo < 0 else 0)): place(buf[:, c], at + sp / SR, snd, gain * g * (1 - fern * .6)); place(buf[:, c], at, hall, gain * fern * .7)
def zweiohr(T, form, seed, gemeinsam=.55):      # Rauschen mit natürlicher Breite
    m = cnoise(T, form, seed); return np.stack([gemeinsam * m + (1 - gemeinsam ** 2) ** .5 * cnoise(T, form, seed + s) for s in (1, 2)], 1)
def ruf(punkte, sec, seed, rau=.02):
    """Vogelsilbe: punkte = (Zeitanteil, Hz), geglättet"""
    u = t(sec) / sec; f = np.interp(u, [p for p, _ in punkte], [q for _, q in punkte]); k = n(.012); f = np.convolve(np.pad(f, k, 'edge'), np.hanning(2 * k + 1) / np.hanning(2 * k + 1).sum(), 'valid')[:len(u)]
    z = zittern(len(u), 15, 60, seed + 7, False); phi = 2 * np.pi * np.cumsum(f * (1 + .006 * z)) / SR; e = np.sin(np.pi * np.clip(u, 0, 1) ** .7) ** 1.3 * (1 + rau * 8 * zittern(len(u), 15, 60, seed, False)); return e * (np.sin(phi) + .08 * np.sin(2 * phi))
def wind(T, seed, boeen, hell, dunkel):
    """Wind im Gras: dunkler Zug, Mitte, Halme. Jede Schicht und jedes Ohr flattert für sich, das trennt Wind von Brandung. Ganz leise singt er auf D und A"""
    boe = cenv(T, boeen); y = 0
    for i, (lo, hi, g, hoch, fl, tief, eng) in enumerate(((170, 600, dunkel, 1., 4, .30, .55), (520, 1300, .34, 1.5, 7, .45, .45), (1600, 4000, hell, 2.2, 9, .7, .3))):
        L = np.stack([boe * cwobble(T, .7, .25, seed + 40 + 2 * i + c) for c in (0, 1)], 1) ** hoch * np.stack([np.maximum(.1, cwobble(T, fl, tief, seed + 50 + 2 * i + c)) for c in (0, 1)], 1)
        y = y + g * zweiohr(T, lambda f: band(f, lo, hi, 3) / np.sqrt(f + 40), seed + 10 * i, eng) * L
    singen = np.stack([boe * np.maximum(.1, cwobble(T, .8, .8, seed + 60 + c)) for c in (0, 1)], 1); return y + .11 * zweiohr(T, lambda f: sum(a / (1 + ((f - hz(q)) / 9) ** 2) ** 1.5 for q, a in (('D4', 1), ('A4', .8), ('D5', .35))), seed + 30, .4) * singen

def tag():
    T = 24.; b = wind(T, 1100, ((0, .78), (3.4, .92), (6.2, .76), (9.8, .86), (12.5, .74), (16.1, .95), (19.3, .78), (21.4, .86)), .10, .8) * .72
    A, C, D, E, F, G = (hz(q) for q in ('A6', 'C7', 'D7', 'E7', 'F6', 'G6'))
    amsel = lambda s, *sil: mix(*[(ruf(p, d, s + i), at, g) for i, (at, d, g, p) in enumerate(sil)])
    def zwitscher(s, at):                       # leises, hohes Ende einer Amselstrophe
        q = rng(s); L = []
        for j in range(4): d = q.uniform(.03, .06); L.append((at, d, q.uniform(.10, .22), ((0, q.uniform(2500, 3700)), (.5, q.uniform(2500, 3900)), (1, q.uniform(2300, 3400))))); at += d + q.uniform(.01, .04)
        return L
    ort(b, 2.6, amsel(1200, (0, .22, .8, ((0, A), (.5, C), (1, C * .97))), (.27, .30, 1, ((0, D), (.4, D * 1.01), (1, A))), (.64, .16, .6, ((0, G), (1, A * 1.02))), *zwitscher(1204, .86)), 1.9, -.55, .75)
    ort(b, 7.9, amsel(1210, (0, .07, 1, ((0, E), (1, D))), (.13, .07, .8, ((0, E * 1.01), (1, D)))), 1.3, .7, .75)
    ort(b, 13.3, amsel(1220, (0, .28, .9, ((0, C), (.3, C * 1.02), (1, G))), (.36, .20, .7, ((0, A), (1, D * .99))), (.60, .24, .8, ((0, C), (.6, A), (1, A * .98))), *zwitscher(1226, .9)), 1.7, .35, .7)
    def fink(s, sil, top, end, d=.055, g=.045): return amsel(s, *[(i * (d + g), d, .5 + .5 * np.sin(np.pi * (i + 1) / (sil + 1)), ((0, top * 1.25), (.35, top * 1.05), (1, top * .68))) for i in range(sil)], (sil * (d + g), .16, .8, ((0, end * .85), (.3, end * 1.2), (1, end * .8))))
    ort(b, 5.3, fink(1250, 6, hz('A7'), hz('D7')), .55, .6, .6); ort(b, 18.4, fink(1260, 5, hz('G7'), hz('D7')), .40, -.7, .7); ort(b, 10.6, amsel(1270, *[(i * .26 + k * .1, .085, (.6, 1)[k], ((0, f * 1.05), (.5, f), (1, f * .9))) for i in range(4) for k, f in ((0, hz('D8')), (1, hz('A7')))]), .42, .4, .6)
    ort(b, 15.9, amsel(1230, (0, .2, .8, ((0, F * 1.0), (.5, G), (1, F)))), 1.4, -.8, .8)
    ort(b, 21.0, amsel(1240, (0, .08, 1, ((0, D), (1, C))), (.16, .75, .7, ((0, D * .99), (1, C))), (.35, .09, .5, ((0, D), (1, A)))), 1.2, -.2, .75)
    return b

def nacht():
    T = 24.; b = wind(T, 1300, ((0, .6), (4.7, .9), (9.5, .55), (14.2, .8), (19.6, .6)), .055, .75)
    r = rng(1301)
    def uhu(s, f): return mix((pfeife(f * np.interp(t(.42), [0, .08, .42], [.97, 1.01, .96]), np.sin(np.pi * t(.42) / .42) ** .8, [1, .12, .03], .25, s), 0, 1), (pfeife(f * .945 * np.interp(t(.30), [0, .3], [1, .95]), np.sin(np.pi * t(.30) / .30), [1, .1], .25, s + 1), .55, .6))
    ort(b, 6.3, uhu(1310, hz('F4')), .85, .6, .9); ort(b, 17.9, uhu(1312, hz('F4') * .995), .62, .45, .95)
    def grille(s, m):                           # ein Zirpen aus m Strichen
        q = rng(s); return mix(*[(np.sin(2 * np.pi * hz('C8') * (1 + q.normal(0, .002)) * t(.017)) * np.hanning(n(.017)), i * .031, q.uniform(.6, 1)) for i in range(m)])
    for at, m, g, wo in ((1.9, 3, .8, -.7), (2.52, 4, 1, -.7), (3.17, 3, .7, -.7), (11.2, 3, .5, .8), (11.95, 3, .6, .8), (20.9, 4, .6, -.35), (21.62, 3, .45, -.35)): ort(b, at + r.uniform(0, .05), grille(1320 + int(at * 9), m), 1.0 * g, wo, .45)
    return b

def stadt():
    T = 24.; r = rng(1400); b = .027 * zweiohr(T, lambda f: band(f, 90, 360, 2.5) / np.sqrt(f + 40) * 15, 1400, .6) * cwobble(T, .3, .25, 1405)[:, None]
    b += .006 * zweiohr(T, lambda f: band(f, 400, 1200, 2.5), 1410, .4) * cwobble(T, .5, .3, 1411)[:, None]
    # Netz in den Häusern: ganz leiser D-Akkord
    for i, (ton, g, wo) in enumerate((('D3', .012, .4), ('A3', .010, .6), ('F4', .004, .35))): e = cwobble(T, .2, .5, 1420 + i); y = g * pfeife(hz(ton), e, [1, .3, .15], .3, 1425 + i, True); b += np.stack([y * (1 - wo), y * wo], 1) * 1.4
    # Fenster gehen an: vereinzelte Filzklavier-Töne
    for i, (at, ton, k, wo) in enumerate(((.72, 'A4', .5, -.45), (3.36, 'D5', .38, .4), (4.71, 'F4', .5, -.1), (8.02, 'C5', .45, .6), (10.68, 'G4', .5, -.6), (11.31, 'D4', .4, -.5), (15.35, 'A4', .42, .15), (18.7, 'E5', .32, .5), (19.36, 'C5', .4, .35), (22.03, 'D4', .5, -.3))):
        ort(b, at, filz(hz(ton), 3.2, k, 1430 + i), .070 * (.6 + k), wo, .62)
    # Leben hinter den Fenstern: Gemurmel, zu fern zum Verstehen
    def murmel(s, sec, f0):
        q = rng(s); silben = np.zeros(n(sec)); z = .05
        while z < sec - .3: d = q.uniform(.11, .24); m = n(d); silben[n(z):n(z) + m] += np.hanning(m) * q.uniform(.4, 1); z += d * q.uniform(.75, 1.1) + (q.random() < .18) * q.uniform(.2, .5)
        h = f0 * (1 + .10 * lp(noise(sec, s + 1), 2.) * 60 / 3); h = np.clip(h, f0 * .8, f0 * 1.3); phi = 2 * np.pi * np.cumsum(h) / SR; y = sum(np.sin(k * phi) / k for k in range(1, 9))
        return lp(bp(y, 230, 700, 1), 850) * silben
    ort(b, 5.6, murmel(1450, 2.3, 118), .12, -.35, .75); ort(b, 12.9, murmel(1460, 1.9, 172), .09, .3, .75); ort(b, 20.1, murmel(1470, 1.7, 124), .08, .65, .8)
    tuer = mix((klinke(1480, .8), 0, .35), (koerper([88, 141, 226, 371, 540], [.16, .13, .09, .06, .04], [1, .9, .7, .4, .2], .25, .005, 1., 1481), .16, 1)); ort(b, 6.9 + 1.1, tuer, .15, -.35, .7)
    # ein Wagen rollt durch: Räder auf Pflaster, wandert von links nach rechts
    d = 6.5; e = np.sin(np.pi * t(d) / d) ** 2.2; w = lp(noise(d, 1490), 260) * 3 + .5 * kohle(d, 45, 1491, 180, 700, 0, 1.8, 0.)[:n(d)]; w = w * e * .075 * (1 + .3 * zittern(n(d), 2, 9, 1492, False)); p = np.linspace(.15, .85, n(d))
    for c, g in ((0, np.cos(p * np.pi / 2)), (1, np.sin(p * np.pi / 2))): place(b[:, c], 13.0, w * g)
    ort(b, 16.7, glocke(hz('A4'), 3.4, 1495), .050, .75, .95)
    return np.stack([dach_ring(b[:, c], 4800) for c in (0, 1)], 1)

# ---------- Einzelklänge ----------
def platte(seed, f=1.):
    """Betonsockel setzt auf: Stein auf Stein, trocken"""
    r = rng(seed); s = lambda q: f * q * (1 + r.normal(0, .03)); return koerper([s(290), s(455), s(720), s(1130), s(1790), s(2600)], [.07, .06, .045, .032, .02, .012], [.6, .8, .8, .6, .4, .2], .12, .0010, 1.5, seed)
def bauen(nr):
    """hinsetzen (Gewicht, Stein auf Stein), der Holzton fällt in den Akkord, Riegel rastet ein, Staub"""
    s = 1500 + nr * 40; ton, zwei, riegel, spaet, a, b = (('D3', 'A3', 'D5', .088, .62, .34), ('A3', 'D3', 'A4', .102, .55, .42), ('F3', 'C4', 'C5', .078, .58, .32))[nr - 1]; r = rng(s)
    y = mix((koerper([hz('D2') * r.uniform(.96, 1.04), 112 * r.uniform(.95, 1.05), 168, 251], [.17, .13, .09, .06], [.8, .8, .55, .4], .3, .0045, .7, s), 0, .75), (platte(s + 3, r.uniform(.92, 1.08)), 0, .30),
            (holz(hz(ton), .8, .8, s + 1, .5, .9), 0, a), (holz(hz(zwei), .7, .6, s + 5, .45, .9), .006, b), (holz(hz('A2'), .6, .5, s + 7, .4, .8), 0, .30 if nr == 2 else 0),
            (klinke(s + 9, 1.15), spaet, .52), (koerper([hz(riegel), hz(riegel) * 2.76], [.20, .07], [1, .3], .3, .0010, .3, s + 11), spaet + .002, .15),
            (kohle(.34, 260 * np.exp(-t(.34) / .08) + 1, s + 13, 420, 2600, 0, 2.0, .1), .012, .12))
    return dach(kurz(raum(y, .15), (.72, .78, .70)[nr - 1], .25), 6500)
def abreissen():
    """erst der Riegel auf, dann kippen drei Hölzer nach unten weg, Brocken rollen aus"""
    y = mix((klinke(1701, 1.1), 0, .5), (holz(hz('A3'), .5, .5, 1703, .3, 1.), .055, .55), (holz(hz('F3'), .5, .5, 1707, .3, 1.), .155, .55), (holz(hz('D3'), .7, .55, 1711, .36, 1.), .285, .75),
            (koerper([68, 104, 160], [.2, .14, .09], [1, .7, .5], .3, .005, .8, 1715), .285, .45), (platte(1719, .85), .285, .24), (platte(1720, 1.1), .155, .12), (kohle(.62, 170 * buckel(.62, .3, 1, 2) + 1, 1717, 380, 2400, .2, 1.8, .15), .1, .14))
    return dach(kurz(raum(y, .15), .95, .3), 5500)
def geht_nicht():
    """zweimal mit dem Filz auf abgedecktes Holz geklopft"""
    dumpf = lambda f, s: koerper([f, f * 2.41, f * 3.93, 236, 860], [.085, .04, .035, .05, .02], [.9, .35, .45, .5, .2], .2, .0032, 1.4, s)
    return dach(kurz(raum(mix((dumpf(hz('F3'), 1741), 0, .8), (dumpf(hz('D3'), 1742), .105, 1)), .08, .3), .33, .1), 3500)
def klick():
    """Niet und Stahlplatte: kleiner Druckpunkt, sofort still"""
    y = mix((koerper([hz('A3'), hz('D5'), 1175 * 1.09, 1930, 2710], [.05, .045, .03, .02, .012], [.25, .6, .7, .5, .25], .09, .0006, .6, 1761), 0, 1), (koerper([hz('A4'), 1010], [.03, .02], [1, .5], .05, .0016, .6, 1762), .026, .35))
    return dach(kurz(y, .1, .04), 5000)
def vertrag():
    """C, dann D mit Quinte: ein ruhiger Schluss auf dem Filzklavier, darunter setzt der Stempel auf"""
    stempel = koerper([84, 133, 214, 330], [.18, .13, .09, .06], [1, .8, .6, .35], .28, .006, 1., 1801); p = pfeife(hz('D3'), np.sin(np.pi * np.clip(t(1.7) / 1.7, 0, 1)) ** 1.5, [1, .3, .2, .06], .3, 1803)
    y = mix((filz(hz('F4'), 1.2, .5, 1805), 0, .42), (filz(hz('C4'), 1.2, .5, 1807), 0, .5), (filz(hz('D4'), 1.9, .62, 1809), .42, .75), (filz(hz('A3'), 1.9, .5, 1811), .425, .55), (filz(hz('D3'), 1.9, .5, 1813), .42, .55),
            (stempel, .42, .55), (holz(hz('D2'), 1., .4, 1815), .42, .28), (p, .44, .10))
    return dach(kurz(raum(y, .20, 1.), 2.15, .6), 5500)
def stufe():
    """D G A, dann öffnet sich H und D über G: die Fenster gehen an, das Filzklavier der Stadt, Kalimba, Glas, die Glocke am Rathaus"""
    T = 3.; y = [(filz(hz('D4'), 2.4, .55, 1851), 0, .55), (kalimba(hz('D4'), 1.4, .4, 1852), 0, .22), (holz(hz('D3'), 1.2, .5, 1853), 0, .36),
         (filz(hz('G4'), 2.3, .55, 1855), .24, .52), (kalimba(hz('G4'), 1.4, .4, 1856), .24, .20), (filz(hz('A4'), 2.2, .6, 1857), .48, .56), (kalimba(hz('A4'), 1.4, .45, 1858), .48, .22),
         (filz(hz('D5'), 2.1, .7, 1861), .84, .66), (kalimba(hz('D5'), 1.6, .5, 1862), .84, .26), (filz(hz('B4'), 2.1, .5, 1863), .845, .42), (holz(hz('G2'), 1.5, .6, 1865), .84, .5), (filz(hz('G3'), 2.1, .5, 1867), .84, .42),
         (glocke(hz('D5'), 2.1, 1869), .86, .15)]
    for ton, g, s in (('G3', .26, 1871), ('D4', .20, 1872), ('B4', .07, 1873)): e = np.interp(t(T - .6), [0, .5, 1.1, 2.4], [0, .85, 1, 0]) ** 1.3; y.append((pfeife(hz(ton), e, [1, .35, .2, .08], .3, s), .55, g))
    y.append((glas(hz('D6'), np.interp(t(1.9), [0, .7, 1.9], [0, 1, 0]) ** 1.6, 1875), 1., .06)); return dach(kurz(raum(mix(*y), .24, 1.2), T, .8), 6500)
def forschung():
    """Riegel schnappt auf, A H E auf der Kalimba, oben bleibt Glas offen stehen"""
    e = np.interp(t(1.8), [0, .5, 1.8], [0, 1, 0]) ** 1.5; y = mix((klinke(1901, 1.2), 0, .28), (kalimba(hz('A4'), 1.5, .5, 1903), .05, .55), (kalimba(hz('B4'), 1.5, .5, 1905), .23, .55), (kalimba(hz('E5'), 1.8, .6, 1907), .53, .72), (holz(hz('A2'), 1.2, .45, 1909), .05, .34),
        (filz(hz('E4'), 1.8, .4, 1911), .53, .34), (kalimba(hz('A5'), 1.3, .35, 1913), .95, .26), (glas(hz('A5'), e, 1915), .6, .085), (glas(hz('B4'), e, 1917), .55, .08)); return dach(kurz(raum(y, .24, 1.1), 2.4, .7), 6500)

AKKORD = (('D2', .50, 1.), ('A2', .40, .86), ('D3', .42, 1.12), ('A3', .30, .95), ('D4', .20, 1.2), ('F4', .13, .78), ('A4', .07, 1.05))
def strom_weg():
    """Schalter fällt, der Akkord der Fabrik verliert Druck, jede Stimme sinkt in eigenem Tempo, das Rad tickt aus. Zuletzt ein einzelner Schlag und ein Glas, das nicht mehr stimmt"""
    T = 3.3; x = t(T); y = np.zeros(n(T))
    for i, (ton, g, traege) in enumerate(AKKORD):
        z = np.maximum(0, x - .10); f = hz(ton) * 2 ** (-1.2 * traege * (1 - np.exp(-(z / 1.9) ** 1.3))); e = np.minimum(1, x / .012) * np.exp(-(z / (1.95 - .10 * i)) ** 2.1)
        y += g * pfeife(f, e, [1, .66, .46, .30, .19, .12, .08], .12 + .04 * i, 1950 + i)
    seufzer = sum(g * lp(bp(noise(T, 1970 + i), lo, hi), hi) * np.exp(-((x - p) / b) ** 2) for i, (lo, hi, p, b, g) in enumerate(((650, 1200, .25, .3, .09), (330, 700, .7, .45, .14), (150, 350, 1.3, .6, .18)))); y += .6 * seufzer
    teile = [(y, 0, .8), (hebel(1975), 0, .75)]; z, d = .30, .115
    for i in range(9):
        teile.append((klinke(1980 + i, 1 - .055 * i), z, .30 * .9 ** i)); z += d; d *= 1.27
    teile += [(holz(hz('D2') * cent(-60), 1., .35, 1995, .7), 2.32, .30), (glas(hz('A5') * cent(-45), np.interp(t(2.4), [0, .5, 1.3, 2.4], [0, .8, .6, 0]) ** 1.5, 1997), .7, .05)]
    return dach(kurz(raum(mix(*teile), .18, .9), T, .35), 5000)
def strom_da():
    """Hebel hoch, Anlauf: das Rad tickt schneller, die Stimmen steigen und finden sich auf D und A, dann steht der Klang"""
    T = 2.9; x = t(T); y = np.zeros(n(T)); an = 1.25
    for i, (ton, g, traege) in enumerate(AKKORD):
        u = np.clip((x - .12) / (an + .12 * (traege - 1)), 0, 1); f = hz(ton) * 2 ** (-1.15 * traege * (1 - np.sin(u * np.pi / 2) ** 1.3)); e = np.clip((x - .10) / an, 0, 1) ** 1.4 * np.interp(x, [0, an + .25, T], [1, 1, 0]) ** 1.3
        y += g * pfeife(f, e + 1e-6, [1, .66, .44, .28, .17, .10, .06], .12 + .02 * i, 2050 + i)
    teile = [(y, 0, .72), (klinke(2069, .9), 0, .5), (hebel(2070, 1.1), .10, 1.25)]; z, d = .42, .20
    while z < an + .02: teile.append((klinke(2075 + int(z * 50), .7 + .3 * z / an), z, .20)); z += d; d = max(.07, d * .82)
    teile += [(holz(hz('D3'), 1.3, .6, 2090), an + .10, .50), (holz(hz('D2'), 1.3, .5, 2091), an + .10, .4), (filz(hz('A4'), 1.5, .5, 2093), an + .10, .34), (filz(hz('D5'), 1.4, .45, 2095), an + .30, .30), (glas(hz('D5'), np.interp(t(1.4), [0, .4, 1.4], [0, 1, 0]) ** 1.5, 2097), an + .1, .06)]
    return dach(kurz(raum(mix(*teile), .2, 1.), T, .6), 5500)

ALLES = dict(tag=(tag, -27, 1), nacht=(nacht, -28, 1), mine=(mine, -23, 1), band=(band_, -29, 1), kraftwerk=(kraftwerk, -22, 1), windrad=(windrad, -25, 1), leitung=(leitung, -30, 1), stadt=(stadt, -27, 1), hacke=(hacke, -22, 1),
    bauen_1=(lambda: bauen(1), -19, 0), bauen_2=(lambda: bauen(2), -19, 0), bauen_3=(lambda: bauen(3), -19, 0), abreissen=(abreissen, -20, 0), geht_nicht=(geht_nicht, -23, 0), klick=(klick, -26, 0),
    vertrag=(vertrag, -19, 0), stufe=(stufe, -18, 0), forschung=(forschung, -19, 0), strom_weg=(strom_weg, -18, 0), strom_da=(strom_da, -18, 0))
def eins(name): f, ziel, ring = ALLES[name]; save(HIER, name, f(), ziel, bool(ring)); return name
def messen(namen):
    """wie ohr.py, aber kurz gefasst und auch für klick: dessen 0,1 s sind für die Lautheitsmessung in ohr.py zu kurz und lassen sie abbrechen"""
    import ohr, json, lib; alt = lib.lufs
    lib.lufs = lambda x, loop=False: alt(np.concatenate([x, np.zeros((n(.45) - len(x),) + x.shape[1:])]) if len(x) < n(.45) else x, loop)
    pfad = f'{HIER}/messung.json'; R = json.load(open(pfad)) if os.path.exists(pfad) else {}
    for k in namen:
        m = R[k] = ohr.measure(f'{HIER}/{k}.wav'); ohr.picture(f'{HIER}/{k}.wav', f'{HIER}/bild_{k}.png'); a = m['anteile_hoerbewertet']
        if not ALLES[k][2]:                     # ohr.py blendet bei kurzen Klängen den Anschlag aus (Fenster), hier zählt der ganze Klang
            x, _ = ohr.sf.read(f'{HIER}/{k}.wav'); f = np.fft.rfftfreq(4 * len(x), 1 / SR) + 1e-9; W = np.abs(np.fft.rfft(x, 4 * len(x))) ** 2 * (12194 ** 2 * f ** 4 / ((f ** 2 + 20.6 ** 2) * np.sqrt((f ** 2 + 107.7 ** 2) * (f ** 2 + 737.9 ** 2)) * (f ** 2 + 12194 ** 2))) ** 2
            g = (0, 120, 500, 2000, 5000, 24000); a = m['anteile_ganzer_klang'] = {q: round(float(W[(f >= u) & (f < o)].sum() / W.sum() * 100), 1) for q, u, o in zip(a, g, g[1:])}
        print(f"{k:10s} {m['dauer']:5.2f}s sp{m['spitze_db']:6.1f} L{m['lufs']:6.1f} max{m['lauteste_400ms']:6.1f} mitte{m['schwerpunkt_hz']:5d} ton{m['staerkster_ton_hz']:7.1f} |", *[f'{v:5.1f}' for v in a.values()], f"| dyn{m['dynamik_db']:5.1f} naht{m['naht']:5.2f} |", ', '.join(f'{q} {v}' for q, v in list(m['klingt_wie'].items())[:4]), '| max:', ', '.join(f'{q} {v}' for q, v in list(m['staerkste_stelle'].items())[:4]))
    json.dump(R, open(pfad, 'w'), ensure_ascii=False, indent=1)
if __name__ == '__main__':
    from multiprocessing import Pool
    if '--messen' in sys.argv: messen([a for a in sys.argv[1:] if a in ALLES] or list(ALLES)); sys.exit()
    namen = sys.argv[1:] or list(ALLES)
    if len(namen) == 1: print(eins(namen[0]))
    else:
        with Pool(2) as p:
            for k in p.imap_unordered(eins, namen): print(k, flush=True)
