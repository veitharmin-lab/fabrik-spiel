"""Der Klangsatz des Spiels: Material aus „Werkstatt“, die Maschinen gestimmt wie in „Klingende Fabrik“ (D-Dorisch, Kern D F G A C).
Jeder Klang ist eine eigene Datei in game/klang, einzeln neu zu rechnen.   Aufruf: python3 spiel/machen.py [name ...]
Danach: python3 spiel/messen.py [name ...] misst und fragt das Hörmodell. Lautstärken ändert man ohne Rechnen in game/klang/klaenge.json.
Maschinen sind mono, das Spiel legt sie im Stereobild dorthin, wo sie stehen. Natur und Stadt sind stereo."""
import sys, os, importlib.util
os.environ.setdefault('OMP_NUM_THREADS', '1')
HIER = os.path.dirname(os.path.abspath(__file__)); OBEN = os.path.dirname(HIER); sys.path.insert(0, OBEN)
from lib import *
def richtung(name):
    sp = importlib.util.spec_from_file_location(name, f'{OBEN}/{name}/machen.py'); m = importlib.util.module_from_spec(sp); sp.loader.exec_module(m); return m
w, k = richtung('werkstatt'), richtung('klingend'); w.STIMM, w.GLOCKE = 1.1, k.hz('A4')
P, PI, hz, rosa, glocke_f = w.P, np.pi, k.hz, w.rosa, w.glocke_f
SEK = 16.   # Länge der Maschinenschleifen

# ============ Bausteine ============
def ton(sek, f, teile, seed, rate=.6, tiefe=.3):
    """Brummen: teile = {Vielfaches: Stärke}, jeder Teilton atmet für sich. Vielfache von 5 meiden, das wäre die große Terz (Fis zu D)"""
    return sum(a * csine(sek, f * v, 1.7 * v) * cwobble(sek, rate, tiefe, seed + i) for i, (v, a) in enumerate(teile.items()))
def pfeifen(sek, stimmen, seed, luft=.3, tempo=1.):
    """leiser Akkord aus Luft: stimmen = (Ton, Stärke). Jede Stimme schwillt für sich an und ab"""
    y = np.zeros(n(sek)); r = rng(seed)
    for i, (t_, g) in enumerate(stimmen):
        m = max(2, int(sek / 4 * tempo)); z = np.sort((np.arange(m) + r.uniform(.1, .9, m)) * sek / m); e = cenv(sek, [(q, (.95, .4)[(j + i) % 2] * r.uniform(.8, 1.1)) for j, q in enumerate(z)])
        y += g * k.pfeife(hz(t_), e, [1, .4, .28, .12, .06], luft, seed + i, True) + .4 * g * k.pfeife(hz(t_) + .25, e, [1, .3, .2, .08], luft, seed + 20 + i, True)
    return y
def rausch(sek, mitte, breite, seed, rate=.5, tiefe=.15): return cnoise(sek, lambda f: rosa(f) * glocke_f(f, mitte, breite), seed) * cwobble(sek, rate, tiefe, seed + 1)
def lege(y, z, x, pegel): return place(y, z, P(x, pegel)[0])
def ring(y, nass=.14): return w.ringaus(w.ort(y, nass, ring=True))
def dampf(seed, lang=1.25, hoch=1800, an=.32):
    q = t(lang); return w.strom(noise(lang, seed), lambda f, z: glocke_f(f, hoch * (1 - .39 * z / lang), .8) * rosa(f), ring=False) * np.sin(PI * np.minimum(1, q / an) / 2) ** 2 * np.exp(-np.maximum(0, q - an) / .36) * np.minimum(1, (lang - q) / .4)
def hub(f, lang, seed): return np.concatenate([w.erde(f, lang, seed, .25, .7), np.zeros(n(.1))])

# ============ Maschinen ============
def mine_motor():
    """Motorhaus der Mine. Die Rasten des Rades und die Kohle kommen einzeln dazu, im Takt des Bildes"""
    y = P(ton(SEK, hz('D2'), {.5: .3, 1: .6, 2: 1, 3: .55, 4: .5, 6: .35, 8: .16, 12: .06}, 2000, 1.2) * cwobble(SEK, .35, .3, 2020), 0)[0]
    getr = cnoise(SEK, lambda f: rosa(f) * (glocke_f(f, 330, .55) + .6 * glocke_f(f, 820, .4) + .25 * glocke_f(f, 1700, .5)), 2021) * (1 + .12 * csine(SEK, hz('D1'))) * cwobble(SEK, 9, .3, 2023) * cwobble(SEK, .8, .25, 2022)
    return ring(y + P(getr, -1)[0], .25)
def band():
    sek = SEK; g = cnoise(sek, lambda f: rosa(f) * (glocke_f(f, 210, .7) + .8 * glocke_f(f, 520, .6) + .4 * glocke_f(f, 1200, .7)), 2100); r = sum(a * (.5 + .5 * csine(sek, f, ph)) ** 2 for f, a, ph in ((3.125, .45, 0), (3.75, .35, 1.3), (4.625, .3, 2.9), (2.375, .3, .7)))
    y = g * (.75 + .35 * r / r.max()) * cwobble(sek, .8, .10, 2101); f = rausch(sek, 900, .6, 2102, 6, .5)
    return ring(P(y, 0)[0] + P(f, -10)[0] + P(ton(sek, hz('D2'), {1: 1, 2: .7, 3: .2}, 2104, 1), -14)[0])
def feuer(sek, seed, tief=1., hell=1.):
    y = np.zeros(n(sek))
    for i, (f0, a, rate, tiefe) in enumerate(((58, .5 * tief, 1.6, .15), (110, .75 * tief, 3., .16), (190, .9, 4.5, .18), (320, .85, 6, .2), (540, .65, 8, .22), (900, .40 * hell, 11, .25), (1600, .20 * hell, 14, .25))): y += a * cnoise(sek, lambda f: glocke_f(f, f0, .5), seed + i) * cwobble(sek, rate, tiefe, seed + 20 + i)
    return y
def kraftwerk():
    """Kessel mit Kohlefeuer, Generator auf D, Speisepumpe als Herzschlag, dahinter ein leiser Akkord aus Dampf, der atmet"""
    gen = ton(SEK, hz('D1'), {1: .3, 2: .8, 3: .7, 4: .9, 6: .45, 8: .32, 9: .12, 12: .14, 16: .06}, 2240) + .3 * csine(SEK, hz('D3') + .3); lauf = cnoise(SEK, lambda f: rosa(f) * (glocke_f(f, 420, .5) + .6 * glocke_f(f, 760, .35) + .3 * glocke_f(f, 1500, .5)), 2250) * (1 + .3 * csine(SEK, hz('D1') / 2) + .18 * csine(SEK, hz('D1') / 4, 1)) * cwobble(SEK, .5, .15, 2251)
    y = P(feuer(SEK, 2200), -2)[0] + P(gen, -2.5)[0] + P(lauf, -4)[0] + P(pfeifen(SEK, (('D2', .5), ('A2', .55), ('D3', .5), ('A3', .4), ('D4', .22)), 2260), -4.5)[0]; r = rng(2270)
    for i in range(10):
        z = i * 1.6 + .25 + r.uniform(-.03, .03); s = r.uniform(-1.2, 1.2); h = hub(hz('D2') * r.uniform(.94, 1.03), .26, i); lege(y, z, h, s); lege(y, z + .24, h, -4 + s); lege(y, z, w.ventil(i), -4 + s); lege(y, z + .24, w.ventil(i + 9), -8.5 + s); lege(y, z + .20, dampf(2280 + i, 1.25, r.uniform(1500, 2000)), -5 + 2 * s)
    y += P(rausch(SEK, 1900, .8, 2290, .4, .3), -13)[0]; kn, _ = w.kruemel(SEK - .5, lambda x: 1 + 0 * x, 55, 400, 3400, 88, .5, 4); place(y, .1, P(kn, -18)[0]); return ring(y)
def turbine():
    """Dampfturbine ohne Feuer, für Sonnenturm und Sandspeicher: ruhiger Luftstrom, Akkord, Generator"""
    luft = cnoise(SEK, lambda f: rosa(f) * (glocke_f(f, 520, .45) + .55 * glocke_f(f, 1150, .4) + .2 * glocke_f(f, 2300, .5)), 2300) * cwobble(SEK, .4, .2, 2301) * (1 + .15 * csine(SEK, hz('D1')))
    y = P(luft, 0)[0] + P(pfeifen(SEK, (('D3', .6), ('A3', .5), ('D4', .3), ('G4', .1)), 2310), -2)[0] + P(ton(SEK, hz('D2'), {1: .6, 2: 1, 3: .5, 4: .5, 6: .3, 8: .15}, 2320), -5)[0]
    for i, z in enumerate((3.1, 9.7, 14.2)): lege(y, z, dampf(2330 + i, 1.6, 1500, .6), -8)
    return ring(y)
def windrad():
    """Nabe: Generator auf D und A, Wind am Turm. Die Flügel kommen einzeln, wenn sie unten vorbeiziehen"""
    y = P(ton(SEK, hz('D3'), {.5: .5, 1: 1, 1.5: .5, 2: .55, 3: .28, 4: .16, 6: .05}, 2400, .7), 0)[0]; return ring(y + P(rausch(SEK, 420, 1.0, 2410, .4, .25), -1)[0] + P(rausch(SEK, 1100, .5, 2412, 1.5, .4), -10)[0])
def umspannwerk():
    """Trafo auf A: Grundton und Obertöne, das Britzeln der Isolatoren, selten ein Knistern"""
    h = {1: .9, 2: 1., 3: .42, 4: .34, 6: .2, 8: .12, 9: .07, 12: .06, 16: .03}; g = ton(SEK, hz('A2'), h, 2500, .5, .16); fein = cnoise(SEK, lambda f: rosa(f) * glocke_f(f, 1700, .8), 2510) * (.25 + .75 * np.abs(csine(SEK, hz('A1'))) ** 4) * cwobble(SEK, .5, .4, 2511)
    y = P(g, 0)[0] + P(fein, -13)[0] + P(rausch(SEK, 320, .9, 2512, .6, .15), -8)[0]; r = rng(2520)
    for z, anz, s in ((2.35, 5, -12), (7.9, 3, -15), (12.6, 7, -11)): lege(y, z, mix(*[(w.biss(r.uniform(.3, .9), 1200, 5000, 90 + i), r.exponential(.035) * (i > 0) + i * .011, r.uniform(.25, 1)) for i in range(anz)]), s)
    return ring(y, .1)
def muehle():
    """Kohlemühle: Trommel auf G, darin poltern Brocken und Kugeln im Umlauf"""
    y = np.zeros(n(SEK)); r = rng(2600); um = (.62 + .38 * csine(SEK, 1.5)) * cwobble(SEK, .8, .25, 2601)
    for i in range(4):
        q = w.kruemel(SEK, lambda x: np.interp(x, t(SEK), um) ** 2 + .1, 3600, 300 + 60 * i, 3400, 60 + i, .55, 3.2, 0, .6)[0]; place(y, i * 4., P(q, -4)[0])
    trommel = w.platte(1.6, 1.1, .012, (.3, .4), .10, 420, fmin=60, seed=90, streu=.05); F = np.zeros(n(SEK)); i = r.integers(0, n(SEK), 1400); np.add.at(F, i, um[i] ** 2 * r.exponential(1, 1400) * r.choice([-1, 1], 1400)); s = signal.fftconvolve(F, np.convolve(w.puls(2.5), trommel)); x = np.zeros(n(SEK)); place(x, 0, s)
    y += P(x, -3)[0] + P(ton(SEK, hz('G1'), {1: .5, 2: 1, 3: .5, 4: .5, 6: .2}, 2610, .8), -11)[0] + P(cnoise(SEK, lambda f: rosa(f) * glocke_f(f, 480, .7), 2620) * um, -4)[0]; return ring(y, .22)
def ofen():
    """Schmelzofen: dunkles Feuer, Gebläse auf A, zäher Fluss, selten eine Klappe"""
    y = P(feuer(SEK, 2700, 1.2, .5), 0)[0] + P(rausch(SEK, 700, .5, 2730, .5, .2) * (1 + .25 * csine(SEK, hz('A1'))), -5)[0] + P(ton(SEK, hz('A1'), {1: .5, 2: 1, 3: .4, 4: .5, 6: .25}, 2740), -7)[0] + P(pfeifen(SEK, (('A2', .5), ('D3', .5), ('A3', .3)), 2750, .5), -8)[0]
    for i, (z, s) in enumerate(((2.6, 0), (7.4, -3), (12.3, -1))): lege(y, z, w.stoss(w.platte(.7, .5, .02, (.3, .4), .16, 700, fmin=120, seed=91), [(0, 1, 1.2), (.09, .4, 1.6)]), -5 + s); lege(y, z + .12, dampf(2760 + i, 1.5, 900, .5), -6 + s)
    kn, _ = w.kruemel(SEK - .5, lambda x: 1 + 0 * x, 45, 380, 2600, 92, .5, 4); place(y, .2, P(kn, -17)[0]); return ring(y, .2)
def fabrik():
    """Werkhalle: Presse, Ratsche, ferne Hämmer, der Motor auf D. Die Schläge fallen auf die Töne der anderen Maschinen"""
    y = P(ton(SEK, hz('D2'), {1: .6, 2: 1, 3: .5, 4: .4, 6: .25, 8: .1}, 2800, .8), -8)[0] + P(rausch(SEK, 520, 1., 2810, .7, .2), -3)[0]; r = rng(2820); tisch = w.platte(1.4, .8, .03, (.4, .5), .16, 500, fmin=70, seed=93)
    for i in range(8):    # Presse alle 2 s: setzt an, drückt, lässt Luft ab
        z = .3 + 2 * i + r.uniform(-.02, .02); s = r.uniform(-1, 1); lege(y, z, w.stoss(tisch, [(0, 1, 2.2), (.03, .3, 2.6)]), -1 + s); lege(y, z, hub(hz('D2') * .97, .11, i), -5 + s); lege(y, z + .28, dampf(2830 + i, .6, 1500, .08), -9 + s)
    for z, note, g in ((1.35, 'A2', 0), (3.3, 'D3', -2), (5.36, 'C3', -1), (7.3, 'A2', -3), (9.35, 'G2', 0), (11.33, 'D3', -2), (13.3, 'A2', -1), (15.36, 'F3', -4)): lege(y, z, w.lp(k.holz(hz(note), .9, .45, 2840 + int(z * 10), .5, .8), 1500, 1), -7 + g)
    for z0, anz, f in ((2.05, 4, 620), (6.1, 6, 700), (10.2, 3, 640), (14.05, 5, 720)):      # ferner Hammer auf Eisen
        for j in range(anz): lege(y, z0 + j * .22 + r.uniform(-.015, .015), w.lp(w.stoss(w.stab(f, .12, -.3, 5), [(0, 1, .6)]), 2200), -13 + r.uniform(-2, 1))
    for z in (4.4, 12.5): [lege(y, z + j * .06, w.stoss(w.stab(1250, .03, -.1, j % 4), [(0, 1, .3)]), -15 - .5 * j) for j in range(9)]
    return ring(y, .32)
def labor():
    """Labor: Lüfter ganz leise, etwas blubbert, Glas berührt Glas auf A, D, G und C"""
    y = P(ton(SEK, hz('A2'), {1: 1, 2: .6, 3: .2}, 2900, .5), -13)[0] + P(rausch(SEK, 700, .9, 2910, .3, .1), -4)[0]; r = rng(2920)
    for i in range(46):   # Blasen: kurzer Ton, der steigt
        l = r.uniform(.03, .06); x = t(l); f = r.uniform(380, 900); z = r.uniform(0, SEK); lege(y, z, np.sin(2 * PI * np.cumsum(f * (1 + 1.2 * x / l * .35)) / SR) * np.sin(PI * x / l) ** 1.5, -9 + r.uniform(-7, 0))
    for z, note, g in ((.9, 'A5', 0), (4.2, 'D6', -4), (4.75, 'A5', -6), (8.4, 'G5', -1), (11.9, 'C6', -4), (12.3, 'A5', -7)):
        f = hz(note); V = np.array([1, 2.32, 4.25]); q = w.klangkoerper(np.concatenate([f * V, f * V * 1.004]), np.tile([1., .5, .2], 2), [1, .4, .15, .6, .25, .1], 1.1); lege(y, z, signal.fftconvolve(q, w.puls(.6))[:len(q)], -8 + g)
    for i, z in enumerate((2.6, 6.7, 10.3, 14.6)): lege(y, z, w.stoss(w.stab(980 + 60 * i, .04, -.2, i), [(0, 1, .35), (.03, .4, .4)]), -13)
    return ring(y, .3)
def pumpe():
    """Tiefpumpe: ein Hub alle 4 s. Hinauf knarzt der Balken, oben klackt das Ventil, hinab gluckst das Öl"""
    y = P(ton(SEK, hz('G1'), {1: .4, 2: 1, 3: .5, 4: .5, 6: .25}, 3000, .8) * (1 + .35 * csine(SEK, .25)), -6)[0] + P(rausch(SEK, 380, .8, 3010, .8, .2), -6)[0]; r = rng(3020)
    for i in range(4):
        z = 4 * i + .2; l = 1.35; x = t(l); knarz = np.zeros(n(l)); at = np.cumsum(r.uniform(.012, .034, 90)); at = at[at < l - .02]
        for a in at: g = np.sin(PI * a / l) * r.uniform(.4, 1); s = koerner(r, 300, 700); e = min(len(knarz), n(a) + len(s)); knarz[n(a):e] += g * s[:e - n(a)]
        lege(y, z, w.lp(knarz, 1600), -5 + r.uniform(-1.5, 1)); lege(y, z + 1.55, w.ventil(i), -3); lege(y, z + 1.55, hub(98, .16, i), -4); lege(y, z + 3.5, hub(hz('D2'), .22, i + 5), -2); lege(y, z + 3.5, w.ventil(i + 3), -8)
        for j in range(5): l2 = r.uniform(.05, .10); q = t(l2); f = r.uniform(170, 330); lege(y, z + 2. + j * .23 + r.uniform(-.04, .04), np.sin(2 * PI * np.cumsum(f * (1 + .5 * q / l2)) / SR) * np.sin(PI * q / l2) ** 1.3, -7 + r.uniform(-4, 0))
    return ring(y, .25)
def koerner(r, lo, hi): f = r.uniform(lo, hi); return w.klangkoerper([f, f * 1.9, f * 2.8], [.03, .018, .01], [1, .5, .3], .035)
def diesel():
    """Dieselgeneratorfarm: große Diesel, langsam. Jede Zündung ein weicher Schlag, Zylinder leicht verschieden, darüber der Turbolader"""
    y = np.zeros(n(SEK)); takt = hz('D1') / 4; N = int(round(takt * SEK)); r = rng(3100); zyl = (1., .82, .95, .76, .9, .86)
    for i in range(N): lege(y, i * SEK / N, hub(62 * (1 + .03 * (i % 6 - 3)), .085, i % 6), 20 * np.log10(zyl[i % 6]) + r.uniform(-.8, .8)); lege(y, i * SEK / N + .012, w.ventil(i % 6), -9 + r.uniform(-1.5, 1))
    y += P(ton(SEK, hz('D1'), {1: .8, 2: 1, 3: .6, 4: .55, 6: .3, 8: .18, 12: .06}, 3110, 1.), -2)[0] + P(rausch(SEK, 260, .8, 3120, 1.2, .2), -4)[0] + P(rausch(SEK, 1300, .35, 3130, .6, .25), -13)[0]; return ring(y, .2)
def raffinerie():
    """Rohre, in denen etwas strömt, die Flamme am Turm, ab und zu ein Ventil"""
    y = P(rausch(SEK, 640, .6, 3200, .5, .2), 0)[0] + P(rausch(SEK, 230, .7, 3210, .8, .2), 0)[0] + P(feuer(SEK, 3220, .5, .8), -5)[0] + P(ton(SEK, hz('G2'), {.5: .4, 1: 1, 2: .6, 3: .3, 4: .3, 6: .1}, 3230), -5)[0] + P(pfeifen(SEK, (('G2', .5), ('D3', .5), ('G3', .4), ('D4', .2)), 3240, .5), -6)[0]
    for i, z in enumerate((3.3, 8.9, 13.7)): lege(y, z, w.ventil(i), -6); lege(y, z + .1, dampf(3250 + i, 1.4, 1700, .15), -8)
    return ring(y, .2)
def zug():
    """Güterzug fährt an oder ein: Rollen, darüber die Schienenstöße in Paaren"""
    y = P(rausch(SEK, 190, .9, 3300, .8, .2), 0)[0] + P(rausch(SEK, 800, .6, 3310, 3, .3), -7)[0] + P(ton(SEK, hz('D2'), {.5: .5, 1: 1, 2: .7, 3: .4, 4: .3}, 3320, 1.), -5)[0]; gleis = w.platte(2.2, .3, .05, (.2, .4), .10, 700, fmin=90, seed=94); r = rng(3330)
    for i in range(16):
        for d, g in ((0, 0), (.13, -1.5), (.42, -3), (.55, -4)): lege(y, i + .1 + d + r.uniform(-.006, .006), w.stoss(gleis, [(0, 1, 1.4), (.012, .4, 1.)]), -2 + g + r.uniform(-1, 1)); lege(y, i + .1 + d, hub(70, .1, i % 5), -5 + g)
    return ring(y, .25)

# ============ Natur und Stadt, stereo ============
def buehne(sek, liste, nass=.7):
    V = np.zeros((n(sek), 2))
    for z, v, g, p, hz_ in liste:
        s = w.links_rechts(w.weit(w.norm(v), hz_, nass), p); place(V[:, 0], z, s[:, 0], g); place(V[:, 1], z + .0004 * p, s[:, 1], g)
    return np.stack([w.ringaus(V[:, 0]), w.ringaus(V[:, 1])], 1)
def wind(): y = w.wiese(24., 11, -1.); return np.stack([w.ringaus(y[:, 0]), w.ringaus(y[:, 1])], 1)
def voegel():
    """Nur die Vögel, mit langen Pausen. Länge anders als beim Wind, so wiederholt sich beides zusammen erst nach Minuten"""
    a, f, m, r = w.amsel, w.fink, w.meise, w.rufer
    return buehne(58., ((1.4, a(1), .62, -.55, 4200), (6.1, f(7), .30, .6, 3800), (10.7, r(10), .26, .75, 3600), (13.9, m(12), .30, .35, 4600), (19.2, a(4), .55, -.5, 4200), (24.3, f(4), .22, .7, 3600), (27.2, r(7), .20, -.8, 3400), (31.9, m(8), .19, .1, 4200), (36.2, r(6), .22, -.2, 3800),
        (39.5, a(9), .5, .45, 3900), (43.8, f(12), .24, -.65, 3700), (47.0, m(3), .22, -.35, 4300), (51.6, a(6), .42, .7, 3500), (55.1, r(3), .2, .2, 3600)))
def nachttiere():
    """Grillen in kleinen Gruppen, sehr fern zweimal ein Kauz"""
    sek = 46.; T = []
    def grille(anz, f, seed):
        r = rng(400 + seed); q = []; z = 0
        for i in range(anz):
            e = np.sin(PI * (i + .7) / (anz + .4)) ** .7 * r.uniform(.8, 1)
            for j in range(3): x = t(.019); q.append((sum(g * np.sin(2 * PI * f * v * (1 - .012 * j) * x + r.uniform(0, 6)) for v, g in ((1, 1), (1.031, .7), (.972, .6), (1.012, .5), (2.01, .12))) * (1 + .7 * np.sin(2 * PI * 310 * x)) * np.sin(PI * x / .019) ** 1.3, z + j * .027, e * (.6, .9, 1)[j]))
            z += r.uniform(.40, .52)
        return mix(*q)
    for z, anz, f, g, p, s in ((1.6, 6, 3950, .5, -.7, 1), (9.8, 4, 4200, .3, .8, 2), (18.7, 7, 3950, .42, -.65, 3), (27.5, 5, 4080, .36, .5, 4), (33.1, 6, 3950, .45, -.7, 5), (41., 4, 4200, .28, .75, 6)): T.append((z, grille(anz, f, s), g, p, 3000))
    def ruf(l, f, huelle, s):   # Kehle statt Pfeife: Atem um den Ton, Obertöne, unruhige Höhe
        x = t(l); f = np.interp(x / l, *zip(*f)) * (1 + .012 * k.zittern(len(x), 3, 14, s, False)); y = k.pfeife(f, huelle(x), [1, .32, .16, .05], .55, s); h = w.strom(noise(l, s + 1), lambda g, z: glocke_f(g, 760, .3), ring=False) * huelle(x)
        return y / np.std(y) + .5 * h / np.std(h)
    b = lambda l, an=.12, ab=.2: lambda x: np.minimum(1, x / an) * np.minimum(1, (l - x) / ab)
    kauz = mix((ruf(.75, ((0, 590), (.3, 720), (.8, 700), (1, 610)), b(.75), 3701), 0, 1.), (ruf(.16, ((0, 620), (1, 680)), b(.16, .05, .06), 3703), 2.2, .45), (ruf(1.3, ((0, 650), (.35, 725), (1, 640)), lambda x: b(1.3, .15, .35)(x) * (1 - .55 * (x < .9) * (.5 + .5 * np.sin(2 * PI * 11.5 * x + .8 * np.sin(5 * x)))), 3705), 2.55, .85))
    for z, g, p in ((13.4, .55, .3), (37.2, .35, -.4)): T.append((z, kauz, g, p, 1100))
    return buehne(sek, T, .35)

# ============ Einzelklänge: was im Takt des Bildes kommt ============
RAD = ('D3', 'A2', 'D3', 'C3', 'D3', 'A2', 'G2', 'A2')
def rad(i):
    """Raste am Förderrad: Eisen, darunter ein leiser Holzton. Der Reihe nach gespielt ergeben sie eine ruhige Figur um D"""
    y = mix(P(w.lp(w.drive(w.klinke(1, i), .7), 3000, 1), 0), P(w.lp(k.holz(hz(RAD[i]), .75, .5, 3400 + i, .45, .5), 2200, 1), -3.5)); return w.aus(w.ort(y, .35), .8, .3)
def kohle(i): return w.aus(w.ort(w.ladung(1 + i, (.62, .5, .72, .56)[i], (.8, .55, 1., .7)[i]), .35), 1.1, .3)
def fluegel(i):
    """ein Flügelblatt zieht vorbei. Der lauteste Punkt liegt bei 0,55 s"""
    r = rng(3500 + i); L = 1.5; h = (1., .93, 1.07, .97)[i]; hu = lambda z, vor, nach: np.where(z < .55, 1 / (1 + ((z - .55) / vor) ** 2) ** 1.8, 1 / (1 + ((z - .55) / nach) ** 2) ** 1.6)
    luft = w.strom(noise(L, 3510 + i), lambda f, z: rosa(f) * (hu(z, .26, .19) * glocke_f(f, 900 * h * 2 ** (-1.1 * np.tanh((z - .55) / .3)), .48) + .5 * hu(z, .2, .22) * glocke_f(f, 230 * h, .7)), ring=False)
    x = t(L); e = hu(x, .22, .2) ** 1.4; note = sum(a * k.pfeife(hz(q), e, [1, .3, .2, .08], .4, 3520 + 3 * i + j) for j, (q, a) in enumerate(((('D4', 1.), ('A3', .6)), (('A3', 1.), ('D4', .5)), (('D4', .9), ('G4', .4)), (('C4', .9), ('G3', .6)))[i]))
    return w.aus(mix(P(luft, 0), P(note, -9)), L, .35) * np.minimum(1, x / .08)
def hieb(i, stark): return w.aus(w.ort(w.hieb(2 * i + stark, stark), .5), .75, .25)
def schritt(i):
    """ein Schritt im Gras: Stoff und Halme, darunter weich der Boden"""
    r = rng(3600 + i); g = w.kruemel(.13, lambda x: np.exp(-((x - .035) / .03) ** 2), 120, 900, 5200, 3600 + i, .3, 3)[0]; s = w.strom(noise(.16, 3610 + i), lambda f, z: rosa(f) * glocke_f(f, 1500 - 3000 * z, .8), ring=False) * np.sin(PI * np.minimum(1, t(.16) / .16)) ** 1.5
    return w.aus(w.ort(mix(P(g, -5), P(s, -2), P(w.erde(r.uniform(72, 92), .06, i, .2, .8), 0, .02)), .2), .3, .1)
def legen(i):
    """Band, Kabel, Mast, Rohr: ein kleines Teil klickt an seinen Platz"""
    r = rng(3700 + i); q = w.platte(.32, .2, .008, (.3, .4), .06, 900, fmin=180, seed=95 + i); h = k.holz(hz(('D4', 'A3', 'C4')[i]), .3, .5, 3710 + i, .25, .8)
    return w.aus(w.ort(mix(P(w.stoss(q, [(0, 1, .7), (r.uniform(.018, .026), .35, .9)]), 0), P(w.erde(112, .06, i, .25, .7), -2), P(w.lp(h, 1800, 1), -8)), .3), .32, .12)
def fenster(i):
    """ein Fenster geht auf oder zu: ein Blatt Papier rutscht"""
    return w.aus(w.ort(P(w.papier((.24, .17)[i], 5 + i, (2100, 1700)[i]), 0)[0], .2), .4, .12)
def schaufeln():
    """Kohle aus dem Rucksack in den Bunker: Blech fährt in den Haufen, die Ladung fliegt"""
    schab = w.kruemel(.28, lambda x: np.sin(PI * x / .28), 260, 700, 5000, 3800, .4, 3.5)[0]; blatt = w.platte(.4, .3, .003, (.3, .4), .12, 1200, fmin=250, seed=98)
    return w.aus(w.ort(mix(P(schab, -5), P(w.stoss(blatt, [(0, .5, .8), (.05, .3, .6)]), -10), P(w.ladung(9, .55, .8), 0, .30)), .4), 1.3, .35)

def weich(x):
    """nimmt einem Schlag die Wucht: weniger ganz tiefe Töne, der Anfang fasst sanfter an. Sonst klingt schnelles Bauen nach Böllern"""
    x = np.array(x, float); k = n(.004); x[:k] *= .5 - .5 * np.cos(PI * np.arange(k) / k); return x - .55 * lp(x, 95) - .25 * hp(x, 3000)

ALLE = dict(wind=(wind, -27, 1), voegel=(voegel, -36, 1), nachttiere=(nachttiere, -40, 1), stadt=(w.stadt, -27, 1),
    mine_motor=(mine_motor, -30, 1), band=(band, -30, 1), kraftwerk=(kraftwerk, -23, 1), turbine=(turbine, -26, 1), windrad=(windrad, -30, 1), umspannwerk=(umspannwerk, -31, 1), muehle=(muehle, -25, 1), ofen=(ofen, -25, 1), fabrik=(fabrik, -25, 1),
    labor=(labor, -30, 1), pumpe=(pumpe, -26, 1), diesel=(diesel, -24, 1), raffinerie=(raffinerie, -26, 1), zug=(zug, -23, 1),
    abreissen=(w.abreissen, -20, 0), geht_nicht=(w.geht_nicht, -23, 0), klick=(w.klick, -26, 0), vertrag=(w.vertrag, -19, 0), stufe=(w.stufe, -18, 0), forschung=(w.forschung, -19, 0), strom_weg=(w.strom_weg, -18, 0), strom_da=(w.strom_da, -18, 0), schaufeln=(schaufeln, -21, 0))
for name, f, anz, ziel in (('bauen', lambda i: weich(w.bauen(i + 1)), 3, -19), ('mine_rad', rad, 8, -24), ('mine_kohle', kohle, 4, -23), ('fluegel', fluegel, 4, -25), ('hacke_leicht', lambda i: hieb(i, False), 4, -24), ('hacke_fest', lambda i: hieb(i, True), 4, -19.5), ('fenster', fenster, 2, -30), ('schritt', schritt, 6, -33), ('legen', legen, 3, -24)):
    for i in range(anz): ALLE[f'{name}_{i + 1}'] = ((lambda f=f, i=i: f(i)), ziel, 0)
ZIEL = os.environ.get('KLANG_ZIEL', f'{HIER}/klang')
def ogg(pfad, x):
    """Ogg Vorbis, stückweise geschrieben. Die Länge bleibt auf den Messpunkt genau, deshalb laufen Schleifen ohne Lücke"""
    x = x if x.ndim > 1 else x[:, None]
    with sf.SoundFile(pfad, 'w', SR, x.shape[1], format='OGG', subtype='VORBIS', compression_level=.35) as d:
        for i in range(0, len(x), 8192): d.write(x[i:i + 8192])
def mache(name):
    import time; z = time.time(); f, ziel, schleife = ALLE[name]; os.makedirs(f'{HIER}/wav', exist_ok=True); os.makedirs(ZIEL, exist_ok=True); x = np.asarray(f(), float); x = x - x.mean(0)
    for _ in range(3): x = limit(x * db(ziel - (lufs(x, True) if schleife else loud(x))))
    assert np.isfinite(x).all() and np.abs(x).max() > 1e-3, name
    sf.write(f'{HIER}/wav/{name}.wav', x, SR, 'PCM_24'); ogg(f'{ZIEL}/{name}.ogg', x); return f'{name} {len(x) / SR:.2f}s, gerechnet in {time.time() - z:.1f}s'
if __name__ == '__main__':
    namen = [q for q in ALLE if not sys.argv[1:] or any(q == a or q.rsplit('_', 1)[0] == a for a in sys.argv[1:])]
    from multiprocessing import Pool
    with Pool(min(4, len(namen))) as p: [print(z, flush=True) for z in p.imap_unordered(mache, namen, chunksize=1)]
