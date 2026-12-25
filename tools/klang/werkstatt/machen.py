"""Richtung „Werkstatt“: echtes Material, trocken und nah. Alles entsteht aus Stößen (Kraftpuls) auf Körper (gerechnete Platten, Stäbe, Brocken)
und aus Strömung (Feuer, Dampf, Wind) mit wanderndem Spektrum.   Aufruf: python3 werkstatt/machen.py [name ...]"""
import sys, os
HIER = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, os.path.dirname(HIER))
from lib import *
from functools import lru_cache
PI = np.pi
STIMM, GLOCKE = 1., 430.   # Brummen mal STIMM, Schlagton der Rathausglocke. spiel/machen.py stimmt damit alles auf dieselben Töne

# ============ Werkbank ============
def norm(x): return x / (np.abs(x).max() + 1e-12)
def P(x, pegel=0., z=0.):
    """eine Schicht: auf gehörte Lautheit bringen (lauteste 50 ms, tiefe Töne zählen weniger), dann pegel dB dazu. Zurück: fertig für mix()"""
    f = np.fft.rfftfreq(len(x) + 4800, 1 / SR); y = np.fft.irfft(np.fft.rfft(x, len(x) + 4800) * f ** 2 / (f ** 2 + 140. ** 2), len(x) + 4800); w = n(.05)
    return x * db(pegel) / (np.sqrt(np.convolve(y ** 2, np.ones(w) / w, 'same').max()) + 1e-12), z, 1.
def puls(ms):
    """Kraftverlauf einer Berührung. Kurz = hart und hell, lang = weich und dumpf. Fläche 1"""
    k = max(3, int(ms * SR / 1000)); w = np.hanning(k + 2)[1:-1] ** 1.5; return w / w.sum()
def klangkoerper(f, T60, a, sec, seed=0):
    """Antwort eines Körpers auf einen idealen Stoß: Teiltöne, jeder mit eigener Ausklingzeit"""
    f, T60, a = (np.atleast_1d(np.asarray(v, float)) for v in (f, T60, a)); x = t(sec); y = np.zeros(len(x))
    for i in range(0, len(f), 40):
        s = slice(i, i + 40); y += (a[s, None] * np.exp(-6.9 * x / T60[s, None]) * np.sin(2 * PI * f[s, None] * x)).sum(0)
    k = min(len(y), n(.008)); y[-k:] *= np.linspace(1, 0, k); return y
@lru_cache(None)
def platte(a, b, h, ort=(.31, .42), T0=.3, knick=900, fmin=45, fmax=11000, tilt=0., c=5400, seed=0, streu=.012):
    """Rechteckige Platte (Maße in m) nach der Biegewellen-Formel, Stoß an der Stelle ort. c = 5400 Stahl, 3400 Beton, 2300 Holz"""
    m, k = np.meshgrid(np.arange(1, 90), np.arange(1, 90)); m, k = m.ravel(), k.ravel(); f = .45 * c * h * ((m / a) ** 2 + (k / b) ** 2)
    r = rng(1000 + seed); f = f * (1 + streu * r.standard_normal(len(f))); A = np.sin(m * PI * ort[0]) * np.sin(k * PI * ort[1]) * r.uniform(.3, 1, len(f)) * r.choice([-1, 1], len(f))
    s = (f > fmin) & (f < fmax); f, A = f[s], A[s]; A = A * (f / 400) ** tilt; o = np.argsort(-np.abs(A))[:360]; f, A = f[o], A[o]
    T = T0 / (1 + (f / knick) ** 1.0); y = klangkoerper(f, T, A, min(1.6, T0 * 1.05)); return y / np.sqrt((y ** 2).sum())
@lru_cache(None)
def stab(f1, T, tilt=-.3, seed=0, teile=(1, 2.756, 5.404, 8.933), knick=2500):
    """Eisenstab oder Klinke, frei schwingend"""
    r = rng(2000 + seed); f = f1 * np.array(teile) * (1 + .015 * r.standard_normal(len(teile))); a = (f / f1) ** tilt * r.uniform(.6, 1.2, len(f))
    f = np.concatenate([f, f * 1.013]); a = np.concatenate([a, a * .5]); y = klangkoerper(f, T / (1 + (f / knick) ** 1.1), a, T); return y / np.sqrt((y ** 2).sum())
def stoss(ir, kraft, sec=None):
    """kraft = [(Zeit, Stärke, Berührung in ms), ...] trifft auf den Körper ir"""
    L = n(sec) if sec else n(max(k[0] for k in kraft)) + len(ir) + n(.03); F = np.zeros(L)
    for z, s, ms in kraft:
        p = puls(ms) * s; i = n(z); p = p[:max(0, L - i)]; F[i:i + len(p)] += p
    return signal.fftconvolve(F, ir)[:L]
def erde(f=58, T=.16, seed=0, fall=.7, rau=.5):
    """dumpfer Aufprall auf Boden: Druckstoß, der tiefer wird, dazu gepresste Erde"""
    x = t(T * 1.6); ph = 2 * PI * np.cumsum(f * (1 + fall * np.exp(-x / .018))) / SR; y = np.sin(ph) * np.exp(-6.9 * x / T) * np.minimum(1, x / .0025)
    r = lp(hp(noise(len(x) / SR, 3000 + seed), 70), 340) * np.exp(-6.9 * x / (T * .55)) * np.minimum(1, x / .003); return fade(y + rau * r / (np.abs(r).max() + 1e-9), .0005, .01)
# ---------- Kohle: jeder Brocken ist ein eigener kleiner, stark gedämpfter Stoß ----------
@lru_cache(None)
def koerner(lo, hi, zyklen, seed, anz=90):
    """Vorrat an Brocken: tief = groß. Nur wenige Schwingungen, dann ist Schluss, Kohle klingelt nicht"""
    r = rng(4000 + seed); B = []
    for f in np.geomspace(lo, hi, anz):
        f = f * r.uniform(.95, 1.05); fr = f * np.array([1, r.uniform(1.35, 1.8), r.uniform(1.9, 2.7), r.uniform(2.9, 4)]); T = zyklen * r.uniform(.6, 1.4, 4) / fr ** .9 / f ** .1; y = klangkoerper(fr, np.maximum(T, .0012), r.uniform(.3, 1, 4) * [1, .9, .7, .5], max(T.max(), .004) + .008)
        y = np.convolve(y, puls(min(.8, 260 / f))); B.append(y / np.sqrt((y ** 2).sum()) * np.sqrt(f / lo) ** -.5)
    return B
def kruemel(sec, dichte, anzahl, lo=500, hi=6000, seed=0, gross=.8, zyklen=4, kleiner=0., streu=.7):
    """Schauer aus Brocken und Krümeln. dichte(x) = Häufigkeit über der Zeit (x in s). lo/hi = Eigenton der größten/kleinsten.
    Zurück: Klang und Kraftspur (für das Blech darunter)"""
    r = rng(5000 + seed); B = koerner(lo, hi, zyklen, seed % 3); x = t(sec); D = np.cumsum(np.maximum(0, dichte(x))); D /= D[-1]
    z = np.minimum(np.searchsorted(D, np.sort(r.random(anzahl))), len(x) - 1); u = np.clip(r.random(anzahl) ** .8 + kleiner * z / len(x), 0, .999); q = (u * len(B)).astype(int); f = lo * (hi / lo) ** u
    a = (lo / f) ** gross * np.exp(streu * r.standard_normal(anzahl)); a = np.minimum(a, 2.5) * r.choice([-1, 1], anzahl); L = len(x) + n(.06); y = np.zeros(L); K = np.zeros(L); np.add.at(K, z, np.abs(a) * r.uniform(.5, 1, anzahl))
    for i, j, g in zip(z, q, a):
        b = B[j][:L - i]; y[i:i + len(b)] += g * b
    return y, K
def brocken(f, seed, spruenge=4, hoehe=.09, zyklen=4):
    """ein Stück Kohle springt aus: jede Berührung ist ein Häufchen kleiner Stöße, Abstände und Stärke nehmen ab"""
    r = rng(6000 + seed); B = koerner(f, f * 7, zyklen, seed % 3, 40); y = np.zeros(n(hoehe * 5 + .1)); z = 0; s = 1.
    for i in range(spruenge):
        for j in range(r.integers(5, 9)):
            i0 = n(z + (j > 0) * r.exponential(.004)); k = B[int(39 * r.random() ** 1.3)]; k = k * s * r.uniform(.3, 1) * r.choice([-1, 1]); e = min(len(y), i0 + len(k)); y[i0:e] += k[:max(0, e - i0)]
        z += hoehe * r.uniform(.8, 1.15) * .68 ** i; s *= r.uniform(.42, .68)
        if n(z) >= len(y): break
    return y
def biss(ms, lo, hi, seed):
    """der allererste Augenblick einer harten Berührung: kurzes Kratzen"""
    l = ms / 1000 * 3 + .004; x = t(l); return fade(bp(noise(l, 7000 + seed), lo, hi, 1) * np.exp(-x / (ms / 1000)), .0002, .002)
# ---------- Strömung: Rauschen mit wanderndem Spektrum, im Ring ----------
def strom(x, gain, hop=512, ring=True):
    """Filter, der sich über die Zeit ändert. gain(f[None,:], z[:,None]) -> Verstärkung, z = Zeit in s"""
    W = hop * 4; N0 = len(x)
    if not ring: x = np.concatenate([np.zeros(W), x, np.zeros(W + (-len(x)) % hop)])
    N = len(x); assert N % hop == 0; w = np.sin(PI * (np.arange(W) + .5) / W); M = N // hop; st = np.arange(M) * hop; I = (st[:, None] + np.arange(W)) % N; z = (st + W / 2) / SR
    z = (z % (N / SR)) if ring else z - W / SR; f = np.fft.rfftfreq(W, 1 / SR); y = np.zeros(N)
    for a in range(0, M, 256):
        J = I[a:a + 256]; Y = np.fft.irfft(np.fft.rfft(x[J] * w, axis=1) * gain(np.maximum(f, 1)[None, :], z[a:a + 256, None]), W, axis=1) * w; np.add.at(y, J, Y)
    y /= 2; return y if ring else y[W:W + N0]
def glocke_f(f, mitte, breite):
    """weicher Buckel im Spektrum, breite in Oktaven"""
    return np.exp(-.5 * (np.log2(np.maximum(f, 1) / mitte) / breite) ** 2)
def rosa(f): return 1 / np.sqrt(np.maximum(f, 20))
def zu(x, lang):
    """auf Länge bringen"""
    L = n(lang); return x[:L] if len(x) >= L else np.concatenate([x, np.zeros(L - len(x))])
def linie(x, punkte, hart=False):
    T, V = zip(*punkte); return np.interp(x, T, V)
# ---------- ein gemeinsamer Ort: draußen, Boden, eine dunkle Wand, kaum Hall ----------
@lru_cache(None)
def ort_ir(nass, dunkel=1700, lang=.34):
    """Boden, Halde, Wand: ein paar frühe Rückwürfe, jeder von rauer Fläche verschmiert, danach ein dünner dunkler Rest"""
    h = np.zeros(n(lang)); R = rng(78)
    for d, g, b in ((.0058, .6, .003), (.0151, .5, .006), (.0275, .36, .009), (.0436, .26, .014), (.066, .15, .02)): k = R.standard_normal(n(b)) * np.hanning(n(b)); h[n(d):n(d) + n(b)] += g * k / np.sqrt((k ** 2).sum())
    r = rng(77).standard_normal(len(h)) * np.exp(-6.9 * np.arange(len(h)) / len(h)) * np.minimum(1, np.arange(len(h)) / n(.03)); h += r * .022
    h = lp(h, dunkel); H = np.abs(np.fft.rfft(h)); h = h / np.sqrt((H[:n(lang) * dunkel // SR] ** 2).mean()) * nass; h[0] += 1; return h
def ort(x, nass=.28, dunkel=1700, ring=False, lang=.34):
    h = ort_ir(nass, dunkel, lang)
    if not ring: return signal.fftconvolve(x, h)
    H = np.zeros(len(x)); H[:len(h)] = h; return np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(H), len(x))
def mikro(f): return 1 / np.sqrt(1 + (f / 7500) ** 2) * 1 / np.sqrt(1 + (32 / np.maximum(f, 1)) ** 4)
def aus(x, lang, weg=.08):
    """Einzelklang abschließen: gleiches Mikrofon, sauber ausklingen"""
    x = zu(x, lang); L = len(x); y = np.fft.irfft(np.fft.rfft(x, 2 * L) * mikro(np.fft.rfftfreq(2 * L, 1 / SR)), 2 * L)[:L]; k = n(weg); y[-k:] *= np.cos(np.linspace(0, PI / 2, k)) ** 2; return y
def ringaus(x): return cfilter(x, mikro)
def links_rechts(x, p):
    """p = -1 links ... 1 rechts"""
    w = (p + 1) * PI / 4; return np.stack([x * np.cos(w), x * np.sin(w)], 1) if np.ndim(p) == 0 else np.stack([x * np.cos(w), x * np.sin(w)], 1)

# ============ Bauteile, die mehrfach vorkommen (gleiche Welt) ============
def klinke(staerke, seed, sprung=True):
    """Klinke fällt in den Zahn des Seilrads: Eisen auf Eisen, dahinter das Gerüst"""
    r = rng(100 + seed); j = seed % 6; rad = platte(1.05, .72, .011, (.21 + .03 * j, .37), .26, 700, seed=3); zahn = platte(.34, .16, .012, (.2, .3), .12, 2500, fmin=300, fmax=6000, seed=9 + j)
    K = [(0, 1, .42)]
    if sprung: K += [(r.uniform(.032, .055), r.uniform(.2, .42), .5), (r.uniform(.072, .1), r.uniform(.05, .15), .7)]
    y = mix(P(stoss(rad, K), -1), P(stoss(zahn, K), -4.5 + r.uniform(-1.5, 1)), P(stoss(stab(505 + 22 * ((j * 5) % 6), .10, -.1, j), K), -10), P(biss(1.5, 1000, 4000, seed), -16), P(erde(88, .11, seed, .25, .4), -9)); return y * staerke
def schuetz(gross, seed, hell=1.):
    """schwerer Schalter rastet ein: Kontakte prallen, der Blechschrank antwortet. gross 0..1"""
    r = rng(200 + seed); schrank = platte(.62 + .5 * gross, .45 + .3 * gross, .0022 + .001 * gross, (.33, .27), .15 + .1 * gross, 900, fmin=90, tilt=-.1, seed=10 + seed % 4); arm = stab(1150 - 480 * gross, .055 + .03 * gross, -.1, seed % 5)
    d = r.uniform(.011, .016) + .007 * gross; m = (.22 + .14 * gross) / hell; K = [(0, .45, m), (d, 1, m), (d + r.uniform(.016, .022), .3, m * 1.3), (d + r.uniform(.045, .055), .1, m * 1.6)]
    return mix(P(stoss(schrank, K), -2), P(stoss(arm, K), -3), P(biss(1.2, 1500, 7000, seed), -14, d), P(erde(66 + 50 * (1 - gross), .09 + .06 * gross, seed, .4, .3), -14 + 9 * gross, d))
def turmglocke(staerke=1., lang=2.6, f=None, seed=1):
    """die Rathausglocke, in stufe und stadt dieselbe. Jeder Teilton ist doppelt da und schwebt, weil keine echte Glocke ganz rund ist"""
    f = f or GLOCKE; V = np.array([.5, 1, 1.189, 1.502, 2, 2.52, 2.67, 3.01, 4.18, 5.45, 6.82, 8.3]); A = np.array([.42, .6, .65, .25, .9, .35, .3, .5, .42, .3, .2, .15]) * np.where(V > 2.2, 1.7, 1); T = np.array([1., .8, .72, .5, .62, .42, .36, .40, .28, .2, .15, .12]) ** .6 * lang * 2; r = rng(seed)
    y = sum(klangkoerper(f * V * (1 + d * r.uniform(.002, .0045, 12)), T, A * g, lang) for d, g in ((0, 1.), (1, .7)))
    y = signal.fftconvolve(y, puls(.35))[:n(lang)]; return staerke * mix(P(y, 0), P(stoss(stab(690, .05, -.2, 2), [(0, 1, .4)], .12), -11), P(biss(2.5, 600, 4000, 61), -15))
# ============ Schleifen ============
def baender(x, F, breite, H):
    """Rauschen in vielen Bändern, jedes mit eigener Bewegung. H[Band, Bild], Bild alle 512 Werte"""
    f = np.fft.rfftfreq(2048, 1 / SR); B = np.stack([glocke_f(f, q, breite) for q in F]); return strom(x, lambda _, z: np.sqrt(np.einsum('bk,bf->kf', H[:, np.minimum((z[:, 0] * SR / 512).astype(int), H.shape[1] - 1)] ** 2, B ** 2)))
def wiese(sek, seed, hell, still=1.):
    """Wind im Gras: die Böe wandert von links nach rechts, was lauter wird, wird auch heller, die Höhen flirren unabhängig wie Halme und Blätter.
    Ein weicher Buckel wandert mit, das ist der Wind an den Bäumen"""
    b = cwobble(sek, .16, .15, seed) * cwobble(sek, .7, .15, seed + 1); g = b / b.mean(); aus_ = []; F = np.geomspace(90, 6500, 18); o = np.log2(F / 300)
    A = 10 ** ((np.where(o > 0, -6.3 * o, 4.5 * o) + np.where(F > 1500, hell, 0)) / 20); E = 1 + .32 * np.clip(o + .6, 0, 4)
    gem = cnoise(sek, lambda f: f > 25, seed + 5); m = 1 / np.sqrt(1 + (np.fft.rfftfreq(len(gem), 1 / SR) / 260) ** 2); wand = cwobble(sek, .4, .3, seed + 7)
    for s, verz in ((0, 0.), (1, .35)):
        q = np.roll(g, n(verz)); st = q[256::512]; wz = np.roll(wand, n(verz))[256::512] * st ** .35
        H = np.stack([A[i] * st ** E[i] * np.maximum(.1, cwobble(sek, 1.2 if f0 < 400 else 5.5 * (f0 / 1000) ** .5, .25 if f0 < 400 else .42, seed + 50 + i + 40 * s)[256::512]) for i, f0 in enumerate(F)])
        eig = cnoise(sek, lambda f: f > 25, seed + 15 + s); x = np.fft.irfft(np.fft.rfft(gem) * m + np.fft.rfft(eig) * np.sqrt(1 - m ** 2), len(gem)); y = baender(x, F, .24, H)
        h = strom(np.roll(x, 7919), lambda f, z: glocke_f(f, 430 * wz[np.minimum((z[:, 0] * SR / 512).astype(int), len(wz) - 1)][:, None], .22) * rosa(f)) * q ** 1.5; aus_.append(y / np.std(y) + .40 * h / np.std(h))
    y = np.stack(aus_, 1); return y / np.sqrt((y ** 2).mean()) * still
def pfiff(punkte, lang, ob=.08, seed=0, zit=0., zitf=30):
    """ein Vogelton: Tonhöhe folgt Punkten (Anteil, Hz), weich ein und aus"""
    from scipy.interpolate import PchipInterpolator
    x = t(lang); u = x / lang; T, V = zip(*punkte); r = rng(900 + seed + int(V[0])); q = lp(r.standard_normal(len(x) + 4800), 70, 1)[4800:]; q = q / (np.std(q) + 1e-9); f = PchipInterpolator(T, V)(u) * (1 + zit * np.sin(2 * PI * zitf * x) + .006 * q); ph = 2 * PI * np.cumsum(f) / SR; e = np.sin(PI * np.clip(u, 0, 1)) ** .8 * (1 - .35 * u) * (1 + .16 * np.roll(q, 331)); return (np.sin(ph) + ob * np.sin(2 * ph)) * e
def amsel(seed):
    """ruhige Strophe aus Flötentönen, am Ende leises Zwitschern"""
    r = rng(300 + seed); T = []; z = 0; h = r.uniform(1750, 2100)
    for i in range(r.integers(3, 6)):
        f = h * r.choice([.86, .94, 1, 1.1, 1.22]); l = r.uniform(.09, .24); d = r.uniform(-.13, .13); T.append((pfiff([(0, f * (1 - d)), (.4, f), (1, f * (1 + d * .8))], l, .05), z, r.uniform(.6, 1))); z += l + r.uniform(.02, .10)
    for i in range(r.integers(2, 5)):
        f = h * r.uniform(1.4, 1.75); l = r.uniform(.03, .06); T.append((pfiff([(0, f * 1.12), (1, f * .9)], l, .02), z, r.uniform(.12, .3))); z += l + r.uniform(.01, .04)
    return mix(*T)
def meise(seed):
    """Kohlmeise: zweisilbig, hoch und tief im Wechsel"""
    r=rng(360+seed); T=[]; z=0; h=r.uniform(3300,3900)
    for i in range(r.integers(3,6)): T+=[(pfiff([(0,h*1.42),(.5,h*1.32),(1,h*1.15)],.07,.03,i),z,.6),(pfiff([(0,h*.92),(.4,h*1.),(1,h*.9)],.10,.03,i+50),z+.10,1.)]; z+=r.uniform(.24,.27)
    return mix(*T)
def fink(seed):
    """Fink: schnelle, fallende Reihe mit Schnörkel am Ende"""
    r=rng(320+seed); T=[]; z=0; h=r.uniform(3300,4300); d=r.uniform(.045,.08); g=r.uniform(.03,.07); N=r.integers(4,9)
    for i in range(N):
        f=h*(1-.035*i); T.append((pfiff([(0,f*1.25),(.35,f*1.05),(1,f*.68)],d,.03,i),z,.5+.5*np.sin(PI*(i+1)/(N+1)))); z+=d+g
    f=h*.62; T.append((pfiff([(0,f*.85),(.3,f*1.2),(1,f*.8)],.16,.03,9),z,.8)); return mix(*T)
def rufer(seed):
    """ein, zwei kurze Tschilper"""
    r=rng(340+seed); T=[]; z=0; h=r.uniform(2900,3900)
    for i in range(r.integers(1,4)): l=r.uniform(.06,.10); T.append((pfiff([(0,h*.72),(.25,h*1.1),(.55,h),(1,h*.7)],l,.10,i),z,r.uniform(.7,1))); z+=l+r.uniform(.12,.3)
    return mix(*T)
def weit(x, hz=2600, nass=1.1, lang=.9):
    """von weit weg: Luft schluckt Höhen, Waldrand wirft zurück"""
    return reverb(lp(x, hz, 1), lang, 1900, nass, 21, .03)
def tag():
    sek = 24.; y = wiese(sek, 11, 0.); V = np.zeros((n(sek), 2))
    for z, v, g, p, hz in ((1.4, amsel(1), .62, -.55, 4200), (4.6, fink(7), .30, .6, 3800), (7.7, rufer(10), .26, .75, 3600), (9.9, meise(12), .30, .35, 4600), (13.2, amsel(4), .55, -.5, 4200), (16.3, fink(4), .22, .7, 3600), (18.2, rufer(7), .20, -.8, 3400), (19.9, meise(8), .19, .1, 4200), (22.2, rufer(6), .22, -.2, 3800)):
        s = links_rechts(weit(norm(v), hz, .7), p); place(V[:, 0], z, s[:, 0], g); place(V[:, 1], z + .0004 * p, s[:, 1], g)
    y = y + V * 5; return np.stack([ringaus(y[:, 0]), ringaus(y[:, 1])], 1)
def nacht():
    sek = 24.; y = wiese(sek, 31, -7.); V = np.zeros((n(sek), 2))
    def grille(z0, anz, f, g, p, seed):
        r = rng(400 + seed); T = []; z = 0
        for i in range(anz):
            e = np.sin(PI * (i + .7) / (anz + .4)) ** .7 * r.uniform(.8, 1)
            for j in range(3): x = t(.017); T.append((np.sin(2 * PI * f * (1 - .012 * j) * x - .6 * np.cos(2 * PI * 40 * x)) * np.sin(PI * x / .017) ** 1.3, z + j * .027, e * (.6, .9, 1)[j]))
            z += r.uniform(.40, .52)
        s = links_rechts(weit(mix(*T), 3000, .9, .5), p); place(V[:, 0], z0, s[:, 0], g); place(V[:, 1], z0, s[:, 1], g)
    grille(1.6, 6, 3950, .10, -.7, 1); grille(9.8, 4, 4200, .06, .8, 2); grille(18.7, 7, 3950, .085, -.65, 3)
    # Waldkauz, sehr fern: ein langer Ruf, Pause, dann der zitternde
    x1 = pfiff([(0, 640), (.25, 735), (.8, 720), (1, 655)], .62, .05); q = [(x1, 0, 1.)]; z = 2.1; q.append((pfiff([(0, 640), (1, 690)], .13, .05), z, .5)); z += .36
    x = t(1.15); f = 700 + 25 * np.sin(PI * x / 1.15) - 45 * (x / 1.15) ** 3; q.append((np.sin(2 * PI * np.cumsum(f) / SR) * np.minimum(1, x / .12) * np.minimum(1, (1.15 - x) / .3) * (1 - .42 * (x < .75) * (.5 + .5 * np.sin(2 * PI * 13 * x))), z, .85))
    k = links_rechts(weit(mix(*q), 1100, 1.6, 1.4), .3); place(V[:, 0], 12.9, k[:, 0], .16); place(V[:, 1], 12.9, k[:, 1], .16)
    y = y + V * 1.5; return np.stack([ringaus(y[:, 0]), ringaus(y[:, 1])], 1)

def ladung(seed, lang, menge):
    """eine Fuhre Kohle auf der Blechrutsche: erst Brocken, dann Fluss, zuletzt Grus, unten dumpf auf dem Haufen"""
    r = rng(500 + seed); a = r.uniform(.04, .08); D = lambda x: (np.minimum(1, x / a) * np.exp(-((x / (lang * .5)) ** 1.6))) + .05 * (x < lang) * (1 - x / lang)
    y1, K = kruemel(lang, D, int(600 * menge), 480, 5500, seed, .7, 4, .25, .45); y2, K2 = kruemel(lang * .5, lambda x: np.exp(-x / .13), int(15 * menge), 260, 1000, seed + 50, .4, 5); y3, _ = kruemel(lang, lambda x: D(x) * x, int(260 * menge), 1500, 7500, seed + 70, .4, 4, 0, .5)
    blech = platte(1.25, .52, .0036, (.2 + r.uniform(0, .5), .44), .28, 900, fmin=130, tilt=-.1, seed=6); L = max(len(K), len(K2)); F = np.zeros(L); F[:len(K)] += K; F[:len(K2)] += K2 * 1.6
    b = signal.fftconvolve(signal.fftconvolve(F, puls(.75)), blech)[:L + n(.25)]; x = t(lang); e = D(x) * (.55 + .45 * norm(lp(np.abs(noise(lang, 520 + seed)), 30))); sch = strom(noise(lang, 510 + seed), lambda f, z: glocke_f(f, 1700 - 600 * z / lang, .8) * rosa(f), ring=False) * e
    haufen, _ = kruemel(lang, lambda x: np.exp(-((x - lang * .5) / (lang * .28)) ** 2), int(30 * menge), 210, 900, seed + 90, .5, 4)
    return mix(P(y1, -4), P(y2, -6), P(y3, -17), P(b, 1), P(sch, -9), P(haufen, -9, .08)) * menge ** .5
def mine():
    sek = 8.; y = np.zeros(n(sek)); takt = 2 / 3; zahn = (0, -1.6, -.6, -2.4, .3, -1.2)
    for k in range(12): place(y, k * takt, lp(drive(klinke(db(zahn[k % 6] - 5.5 + rng(600 + k).uniform(-.7, .7)), k), .7), 3000, 1))
    # Motorhaus: Drehstrommotor mit Getriebe, zieht gegen die Last an und lässt nach jeder Raste locker
    p = (t(sek) % takt) / takt; last = .50 + .50 * np.sin(PI * np.clip((p - .18) / .82, 0, 1)) ** 1.2; last = cfilter(last * cwobble(sek, .5, .12, 3), lambda f: 1 / (1 + (f / 14) ** 2))
    mot = sum(a * csine(sek, f, ph) * cwobble(sek, 1.5, .3, 610 + i) for i, (f, a, ph) in enumerate(((48.5, .5, 0), (97, 1, .4), (145.5, .5, 1), (194, .55, 2), (291, .40, .3), (388, .25, 1.2), (485, .16, 2.2), (679, .10, .7), (873, .06, 1.9))))
    getr = cnoise(sek, lambda f: rosa(f) * (glocke_f(f, 330, .55) + .7 * glocke_f(f, 820, .4) + .35 * glocke_f(f, 1700, .5)), 620) * (1 + .5 * csine(sek, 24.25)) * (1 + .3 * csine(sek, 12.125))
    y += P(mot * last, -21)[0] + P(getr * last ** 1.5, -18)[0]
    # Seil läuft über das Rad: leises Ziehen vor jeder Raste
    seil = cnoise(sek, lambda f: glocke_f(f, 900, .5) * rosa(f), 630) * np.clip((p - .35) / .6, 0, 1) ** 2 * (p < .985) * (1 + .6 * csine(sek, 31)); y += P(cfilter(seil, lambda f: 1 / (1 + (f / 4000) ** 2)), -24)[0]
    for z, s, l, m in ((.30, 1, .95, 1.), (1.93, 2, .75, .7), (3.46, 3, 1.05, 1.15), (5.21, 4, .70, .6), (6.72, 5, .9, .9)): place(y, z, ladung(s, l, m), db(-7.5))
    return ringaus(ort(y, .35, ring=True))
def band():
    """Gummigurt über Tragrollen. Kein Takt, keine Stelle, die man sich merken kann"""
    sek = 8.; g = cnoise(sek, lambda f: rosa(f) * (glocke_f(f, 210, .7) + .8 * glocke_f(f, 520, .6) + .45 * glocke_f(f, 1200, .7)), 700); r = sum(a * (.5 + .5 * csine(sek, f, ph)) ** 2 for f, a, ph in ((3.125, .45, 0), (3.75, .35, 1.3), (4.625, .3, 2.9), (2.375, .3, .7)))
    y = g * (.75 + .35 * r / r.max()) * cwobble(sek, .8, .10, 701); w = cnoise(sek, lambda f: glocke_f(f, 900, .6) * rosa(f), 702) * cwobble(sek, 6, .5, 703)
    y = mix(P(y, 0), P(w, -10), P(csine(sek, 74.5) + .7 * csine(sek, 149) * cwobble(sek, 1, .3, 704), -14)); return ringaus(ort(y, .14, ring=True))
def ventil(seed):
    """Ventilklappe der Speisepumpe: Gusseisen, satt gedämpft"""
    return mix(P(stoss(platte(.5, .4, .018, (.3, .4), .10, 700, fmin=150, seed=80), [(0, 1, .8), (.02, .3, 1.)]), 0), P(erde(120, .08, seed, .3, .5), -4))
def ventil(seed):
    """Ventilklappe der Speisepumpe: Gusseisen, satt gedämpft"""
    return mix(P(stoss(platte(.5, .4, .018, (.3, .4), .10, 900, fmin=150, seed=80 + seed % 2), [(0, 1, .55), (.021, .3, .7)]), 0), P(erde(120, .08, seed, .3, .5), -4))
def kraftwerk():
    sek = 8.; feuer = np.zeros(n(sek))
    # Feuer im Kessel: Grollen, das in mehreren Bändern unabhängig atmet
    for i, (f0, a, rate, tiefe) in enumerate(((58, .5, 1.6, .15), (110, .75, 3., .16), (190, .9, 4.5, .18), (320, .85, 6, .2), (540, .65, 8, .22), (900, .40, 11, .25), (1600, .20, 14, .25))): feuer += a * cnoise(sek, lambda f: glocke_f(f, f0, .5), 800 + i) * cwobble(sek, rate, tiefe, 820 + i)
    # Turbine und Generator: 100 Hz mit Obertönen, jeder atmet für sich, Läufer 25 mal je Sekunde
    gen = sum(a * csine(sek, f, ph) * cwobble(sek, .6, .3, 840 + i) for i, (f, a, ph) in enumerate(((50, .5, 0), (100, 1., .5), (100.375, .3, 0), (150, .30, 1), (200, .62, 2), (300, .50, .2), (300.5, .15, 0), (400, .38, 1.1), (500, .16, .3), (600, .20, 2.2), (800, .08, 1), (1200, .03, 2))))
    lauf = cnoise(sek, lambda f: rosa(f) * (glocke_f(f, 420, .5) + .6 * glocke_f(f, 760, .35) + .3 * glocke_f(f, 1500, .5)), 850) * (1 + .35 * csine(sek, 25) + .18 * csine(sek, 12.5, 1) + .14 * csine(sek, 50, 1)) * cwobble(sek, .5, .15, 851)
    y = P(feuer, -2)[0] + P(gen, -1.5)[0] + P(lauf, -3)[0]; r = rng(860)
    # Speisepumpe: Herzschlag der Anlage, weicher Doppelhub, danach ein Atemzug Dampf
    for k in range(5):
        z = k * 1.6 + .25 + r.uniform(-.02, .02); s = r.uniform(-1, 1); hub = np.concatenate([erde(66, .26, k, .25, .7), np.zeros(n(.1))])
        place(y, z, P(hub, 1 + s)[0]); place(y, z + .24, P(hub, -3 + s)[0]); place(y, z, P(ventil(k), -3 + s)[0]); place(y, z + .24, P(ventil(k + 9), -7.5 + s)[0])
        q = t(1.25); d = strom(noise(1.25, 870 + k), lambda f, zz: glocke_f(f, 1800 - 700 * zz, .8) * rosa(f), ring=False) * np.sin(PI * np.minimum(1, q / .32) / 2) ** 2 * np.exp(-np.maximum(0, q - .32) / .36) * np.minimum(1, (1.25 - q) / .4); place(y, z + .20, P(d, -3.5 + s)[0])
    y += P(cnoise(sek, lambda f: rosa(f) * glocke_f(f, 1900, .8), 880) * cwobble(sek, .4, .3, 881), -12)[0]
    kn, _ = kruemel(7.6, lambda x: 1 + 0 * x, 30, 400, 3600, 88, .5, 4); place(y, .1, P(kn, -17)[0]); return ringaus(ort(y, .14, ring=True))
def windrad():
    sek = 8.; r = rng(900); B = [(.3 + 2 * k, r.uniform(.92, 1.08), r.uniform(.95, 1.06), r.uniform(.92, 1.1)) for k in range(4)]
    def huelle(z, m, vor, nach):
        d = (z - m + 4) % 8 - 4; return np.where(d < 0, 1 / (1 + (d / vor) ** 2) ** 1.6, 1 / (1 + (d / nach) ** 2) ** 1.4)
    def blatt(f, z):
        # das Blatt kommt näher (heller) und entfernt sich (dunkler), langsam herauf und schneller vorbei
        G = .17 * glocke_f(f, 650, 1.)
        for m, s, h, b in B:
            d = (z - m + 4) % 8 - 4; fc = 1000 * h * 2 ** (-1.25 * np.tanh(d / .5)); G = G + s * (huelle(z, m, .42 * b, .27 * b) * glocke_f(f, fc, .48) + .16 * huelle(z, m - .04, .28, .18) * glocke_f(f, fc * 2.3, .6))
        return G * rosa(f)
    y = P(strom(cnoise(sek, lambda f: 1 + 0 * f, 901), blatt) * cwobble(sek, 6, .12, 902), 0)[0]
    turm = strom(cnoise(sek, lambda f: 1 + 0 * f, 903), lambda f, z: rosa(f) * sum(s * huelle(z, m, .14, .2) * glocke_f(f, 200 * h, .85) for m, s, h, b in B)); y += P(turm, -11)[0]
    y += P(cnoise(sek, lambda f: rosa(f) * glocke_f(f, 420, 1.1), 904) * cwobble(sek, .4, .2, 905), -13)[0]
    gen = sum(a * csine(sek, f, ph) * cwobble(sek, .7, .3, 910 + i) for i, (f, a, ph) in enumerate(((66, .6, 0), (132, 1, 1), (133.125, .4, 0), (198, .5, 2), (264, .45, .4), (396, .22, 1), (528, .1, 2))))
    y += P(gen * (1 + .15 * csine(sek, .5, 1.)), -14)[0]; return ringaus(ort(y, .14, ring=True))
def leitung():
    """Trafobrummen: 100 Hz und seine Vielfachen, darunter das Rauschen der Leitung im Wind, im selben Takt das feine Britzeln der Isolatoren"""
    sek = 8.; r = rng(1020); h = np.arange(1, 25); a = h ** -1.45 * np.where(h % 2 == 0, 1.1, .6) * np.exp(-h / 14.); a[0] = .9
    g = sum(a[i] * csine(sek, 100 * h[i], r.uniform(0, 6)) * cwobble(sek, r.uniform(.2, .8), .14, 1000 + i) for i in range(24)); fein = cnoise(sek, lambda f: rosa(f) * glocke_f(f, 1700, .8), 1010) * (.25 + .75 * np.abs(csine(sek, 50)) ** 4) * cwobble(sek, .5, .4, 1011)
    y = mix(P(g, 0), P(fein, -12), P(cnoise(sek, lambda f: rosa(f) * glocke_f(f, 320, .9), 1012) * cwobble(sek, .6, .15, 1013), -7))
    for z, anz, s in ((2.35, 5, -10), (6.6, 8, -7)): place(y, z, P(mix(*[(biss(r.uniform(.3, .9), 1200, 5500, 90 + i), r.exponential(.035) * (i > 0) + i * .011, r.uniform(.25, 1)) for i in range(anz)]), s)[0])
    return ringaus(ort(y, .1, ring=True))
def stimme(seed, lang, f0):
    """Murmeln hinter Glas: Silben, keine Worte"""
    r = rng(1100 + seed); x = t(lang); sil = np.cumsum(r.uniform(.13, .27, 60)); sil = sil[sil < lang - .15]; k = np.concatenate([[0], sil, [lang]]); m = len(k)
    f = f0 * np.interp(x, k, r.uniform(.88, 1.16, m)) * (1.06 - .14 * x / lang); F1 = np.interp(x, k, r.uniform(300, 680, m)); F2 = np.interp(x, k, r.uniform(850, 1700, m)); e = np.zeros(len(x))
    for a, b in zip(k[:-1], k[1:]):
        if r.random() < .13: continue
        i, j = n(a), min(n(b), len(x)); e[i:j] = np.sin(PI * np.linspace(0, 1, j - i)) ** .7 * r.uniform(.45, 1)
    ph = 2 * PI * np.cumsum(f) / SR; y = np.zeros(len(x))
    for h in range(1, 14): y += np.sin(h * ph + h) / h ** .7 * (np.exp(-.5 * ((h * f - F1) / 95) ** 2) + .4 * np.exp(-.5 * ((h * f - F2) / 160) ** 2) + .12)
    return y * e * np.minimum(1, (lang - x) / .1)
def tuer(seed):
    """Holztür fällt zu, das Schloss schnappt"""
    b = platte(2., .85, .04, (.92, .5), .13, 420, c=2300, fmin=60, seed=20 + seed); s = stoss(stab(1500, .035, -.2, 3), [(0, 1, .5), (.021, .5, .6)]); return mix((norm(stoss(b, [(0, 1, 3.), (.028, .3, 3.5)])), .035, 1.), (norm(s), 0, .22), (erde(82, .14, seed, .2, .6), .035, .45))
def stadt():
    sek = 24.; L = [np.zeros(n(sek)), np.zeros(n(sek))]
    def legen(z, x, p, g):
        s = links_rechts(x, p)
        for i in (0, 1): place(L[i], z, s[:, i], g)
    r = rng(1200); f = np.fft.rfftfreq(n(sek), 1 / SR); gem = cnoise(sek, lambda f: rosa(f) * (glocke_f(f, 95, .8) + .30 * glocke_f(f, 330, .8) + .05 * glocke_f(f, 1000, .8)), 1201)
    for i in (0, 1): L[i] += .022 * (.8 * gem + .6 * cnoise(sek, lambda f: rosa(f) * (glocke_f(f, 110, .7) + .42 * glocke_f(f, 380, .8) + .07 * glocke_f(f, 1000, .8)), 1202 + i)) * cwobble(sek, .15, .3, 1204 + i)
    for i in (0, 1): L[i] += .012 * sum(a * csine(sek, q * STIMM, ph + i * .7) * cwobble(sek, .3, .4, 1210 + k) for k, (q, a, ph) in enumerate(((100, 1, 0), (200, .6, 1), (300, .3, 2))))
    # Leben hinter Fenstern
    for z, sd, l, f0, p, g in ((.6, 1, 1.9, 118, -.5, 1.), (2.9, 2, 1.3, 196, -.42, .8), (5.1, 3, 2.2, 112, .55, .7), (9.4, 4, 1.7, 205, .1, .8), (11.5, 5, 2.4, 124, .18, .9), (14.6, 6, 1.1, 188, -.6, .8), (18.4, 7, 2.0, 131, .62, .8), (20.9, 8, 1.6, 210, .5, .7)):
        v = sum(np.concatenate([np.zeros(n(.5 * j)), zu(stimme(sd + 20 * j, l, f0 * (1, 1.55)[j]), l)])[:n(l + .5)] if j else zu(stimme(sd, l, f0), l + .5) for j in (0, 1)); v = lp(v, 1500, 1); legen(z, ort(P(v, 0)[0], .6, 1500), p, .085 * g)
    # Geschirr
    for z, sd, p in ((7.15, 1, -.3), (16.8, 2, .4)):
        rr = rng(1230 + sd); gs = mix(*[(stoss(stab(rr.uniform(900, 1500), .09, -.4, i, (1, 2.32, 4.25)), [(0, 1, .6)]), i * rr.uniform(.07, .16), rr.uniform(.4, 1)) for i in range(3)]); legen(z, ort(lp(norm(gs), 2600), .7, 1700), p, .055)
    legen(4.55, ort(lp(tuer(1), 1500), .7, 900), .3, .15); legen(17.3, ort(lp(tuer(2), 1100), .8, 900), -.55, .10)
    # Schritte auf Pflaster
    for i in range(7): q = rng(1240 + i); legen(12.6 + i * .56 + q.uniform(-.02, .02), ort(lp(mix((brocken(q.uniform(330, 420), i, 1, zyklen=5), 0, 1), (erde(105, .05, i, .2, .8), 0, .6)), 1300), .7), -.1 - i * .09, .085 * (1 - abs(i - 2.5) / 5) * q.uniform(.8, 1.1))
    # ein Wagen rollt vorbei
    l = 6.8; x = t(l); u = (x - 3.2) / 1.35; e = 1 / (1 + u ** 2) * np.minimum(1, x / 1.2) * np.minimum(1, (l - x) / 1.6); dop = 1 - .035 * np.tanh(u); dz = 1 + .05 * np.sin(2 * PI * .21 * x); ph = 2 * PI * np.cumsum(41 * dop * dz) / SR
    mo = sum(np.sin(h * ph + h * h) * a for h, a in ((1, .5), (2, 1), (3, .4), (4, .55), (6, .35), (8, .16))); ro = strom(noise(l, 1250), lambda f, z: rosa(f) * 26 * glocke_f(f, 560, .85), ring=False); w = (mo * .30 + ro * .55) * e; s = links_rechts(ort(w, .5, 1200), linie(t((len(w) + n(.34) - 1) / SR), ((0, -.8), (3.2, 0), (6.8, .8))))
    for i in (0, 1): place(L[i], 19.6, s[:, i], .042)
    g = weit(turmglocke(1., 3.4), 1500, 1.0, 1.3); g = P(g, 0)[0]; legen(9.0, g, .45, .075); legen(11.4, g, .45, .062)
    return np.stack([ringaus(L[0]), ringaus(L[1])], 1)
def hieb(k, stark):
    """Spitzhacke in Kohle: Stahl beißt, die Kohle bricht, der Boden gibt nach"""
    r = rng(1300 + k); hoch = r.uniform(.88, 1.14); ms = r.uniform(.17, .26) if stark else r.uniform(.27, .42)
    hk = stab(round(433 * hoch, 1), .11, .15, k % 7, knick=1500); K = [(0, 1, ms), (r.uniform(.009, .016), r.uniform(.15, .35), ms * 1.3)]; stiel = stab(round(205 * hoch, 1), .06, -.3, k % 4, knick=600)
    bruch, _ = kruemel(.10, lambda x: np.exp(-x / (.015 if stark else .008)), 80 if stark else 34, 620 * hoch, 6000, 1300 + k, .55, 3.5); knack = biss(9 if stark else 6, 350, 3200 if stark else 2000, 30 + k)
    fl = platte(.8, .7, .16, (.3 + .05 * (k % 5), .4), .055, 600, c=2100, fmin=110, fmax=4000, seed=30 + k % 5)
    T = [P(stoss(hk, K), -1 + r.uniform(-3, 1)), P(bruch, -2 + r.uniform(-1, 1), .0008), P(knack, -7), P(stoss(fl, [(0, 1, 1.1)]), -4 + r.uniform(-1.5, 1)), P(stoss(stiel, K), -12), P(erde(r.uniform(92, 120), .08, k, .45, .9), -3 + r.uniform(-1.5, 1.5))]
    if stark:
        rie, _ = kruemel(.24, lambda x: np.exp(-((x - .05) / .07) ** 2), int(r.integers(30, 60)), 900, 5500, 1360 + k, .5, 3.5, .2, .4); T.append(P(rie, -17 + r.uniform(-3, 2), .05))
        T.append(P(brocken(r.uniform(380, 700), k, int(r.integers(2, 5)), r.uniform(.045, .075)), -12 + r.uniform(-3, 1.5), r.uniform(.10, .17)))
    return lp(mix(*T), 4200 if stark else 3400, 1) * db(r.uniform(-.8, 1.) if stark else r.uniform(-7.5, -5))
def hacke():
    y = np.zeros(n(8.))
    for k in range(20): place(y, .1 + k * .4, hieb(k, k % 2 == 1))
    return ringaus(ort(y, .5, ring=True))

# ============ Einzelklänge ============
def bauen(v):
    gew, zr, f, sd = ((0, .135, 56, 1), (-.8, .110, 63, 2), (.6, .160, 51, 3))[v - 1]; r = rng(1400 + v)
    sockel = platte(1.1 + .1 * v, .95, .13, (.27, .38 + .04 * v), .085, 600, c=3300, fmin=80, fmax=5000, seed=40 + v); haus = platte(.82, .55 + .05 * v, .003, (.25, .3), .13, 700, fmin=110, tilt=-.2, seed=43 + v)
    K0 = [(0, 1, 2.), (r.uniform(.030, .042), .32, 2.6)]; knirsch, _ = kruemel(.18, lambda x: np.exp(-x / .03), 190, 650, 6000, 1410 + v, .5, 3.2, 0, .45); riesel, _ = kruemel(.38, lambda x: np.exp(-x / .12), 90, 1100, 6500, 1420 + v, .4, 4, .3, .45)
    staub = strom(noise(.45, 1430 + v), lambda f, z: rosa(f) * glocke_f(f, 1100 - 900 * z, .7), ring=False) * np.minimum(1, t(.45) / .03) * np.exp(-t(.45) / .10)
    y = mix(P(erde(f, .21, v, .75, .8), 2 + gew), P(stoss(sockel, K0), 0), P(stoss(haus, [(0.002, 1, .9), (.036, .4, 1.2)]), -9), P(knirsch, -4, .001), P(schuetz(.42 + .1 * v, 7 + v, .72), -4, zr), P(riesel, -20, .08), P(staub, -20, .02)); return aus(ort(drive(norm(y), 1.1), .4), (.62, .56, .70)[v - 1], .14)
def abreissen():
    # umgekehrt gebaut: zwei Riegel springen auf, das Haus wird abgehoben und klappert kurz, Steinchen rieseln ins Loch. Bewusst ohne langes tiefes Rauschen
    haus = platte(.82, .6, .004, (.25, .3), .13, 900, fmin=190, tilt=-.1, seed=44); sockel = platte(1.0, .8, .10, (.27, .42), .07, 600, c=3300, fmin=130, fmax=4000, seed=41)
    loch = mix(*[(norm(brocken(f, i, 3, .05)), z, g) for i, (f, z, g) in enumerate(((620, 0, .8), (900, .07, .55), (540, .13, .6), (1250, .20, .4), (830, .29, .3)))]); rie = kruemel(.45, lambda x: np.exp(-x / .13), 110, 1100, 5200, 1510, .5, 3.5, .3, .45)[0]
    y = mix(P(klinke(.9, 9), -2), P(klinke(.7, 12), -5, .13), P(stoss(haus, [(0, 1, 1.0), (.06, .5, 1.3), (.105, .25, 1.6)]), -4, .24), P(stoss(sockel, [(0, 1, 1.6)]), -2, .24), P(loch, -6, .36), P(rie, -16, .33)); return aus(ort(drive(norm(y), 1.8), .3), .95, .2)
def geht_nicht():
    # Hebel, der nicht nachgibt: zweimal dumpf gegen Holz und Filz
    b = platte(.62, .40, .032, (.4, .45), .06, 450, c=2300, fmin=120, fmax=2600, seed=51); y = mix(P(stoss(b, [(0, 1, 2.0)]), 0), P(erde(118, .075, 1, .15, .5), -4), P(stoss(b, [(0, 1, 2.8)]), -3, .105), P(erde(98, .09, 2, .1, .5), -5, .105)); return aus(ort(y, .22, 1200), .30, .07)
def klick():
    p = platte(.30, .22, .005, (.3, .35), .035, 1800, fmin=350, tilt=.1, seed=55); f = stab(1650, .02, .1, 1); K = [(0, .55, .16), (.0135, 1, .18), (.022, .12, .3)]; y = mix(P(stoss(p, K), 0), P(stoss(f, K), -4), P(biss(.8, 1500, 6000, 9), -12, .0135), P(erde(190, .025, 3, .1, .3), -9, .0135)); return aus(ort(y, .15), .10, .035)
def papier(l, seed, hoch=2300):
    """Papier rutscht: Fasern knistern unregelmäßig in einem leisen Streichen"""
    r = rng(1600 + seed); x = t(l); e = np.sin(PI * x / l) ** .8 * (.25 + .75 * np.abs(norm(lp(noise(l, 1610 + seed), 26)))); s = strom(noise(l, 1620 + seed), lambda f, z: rosa(f) * glocke_f(f, hoch * (1 - .3 * z / l), .8), ring=False) * e; k = kruemel(l, lambda x: np.sin(PI * x / l) + .1, int(110 * l / .3), 1100, 6500, 1630 + seed, .3, 3)[0]; return mix(P(s, 0), P(k, -2))
def vertrag():
    # Hebelstempel auf Papier, Papier wird eingelegt, die Mappe klappt zu, der Bügel schnappt
    tisch = platte(1.5, .75, .034, (.42, .55), .13, 550, c=2500, fmin=75, fmax=4200, seed=60); gest = platte(.24, .10, .006, (.3, .4), .05, 1200, fmin=300, fmax=6000, seed=61); K = [(0, .25, .7), (.052, 1, 2.4), (.076, .2, 2.6)]
    stempel = mix(P(stoss(tisch, K), 0), P(stoss(gest, [(0, 1, .35), (.05, .7, .4), (.2, .28, .45), (.224, .2, .5)]), -8), P(erde(104, .10, 7, .2, .6), -7, .05), P(biss(5, 400, 1700, 50), -19, .05))
    klapp = strom(noise(.3, 1651), lambda f, z: rosa(f) * glocke_f(f, 600, 1.), ring=False) * np.where(t(.3) < .13, (t(.3) / .13) ** 3, np.exp(-(t(.3) - .13) / .022))
    mappe = mix(P(klapp, -4), P(stoss(tisch, [(0, 1, 2.6), (.02, .4, 3)]), -2, .13), P(erde(120, .09, 9, .2, .9), -2, .13)); buegel = mix(P(stoss(gest, [(0, .5, .35), (.013, 1, .4)]), 0), P(stoss(tisch, [(.013, 1, 1.4)]), -3))
    y = mix(P(stempel, 0), P(papier(.36, 1), -15, .42), P(papier(.22, 2, 1700), -18, .76), P(mappe, -1.5, .93), P(buegel, -10, 1.29)); return aus(ort(drive(norm(y), 1.9), .4), 1.75, .25)
def lampe(seed, l, f=100.):
    """Straßenlampe geht an: das Vorschaltgerät brummt an, dann steht das Licht"""
    x = t(l); r = rng(1700 + seed); e = np.minimum(1, x / .22) ** 1.6; return sum(a * np.sin(2 * PI * f * STIMM * h * (1 + .002 * seed) * x + r.uniform(0, 6)) for h, a in ((1, .6), (2, 1.), (3, .5), (4, .5), (6, .32), (8, .16), (12, .06))) * e
def stufe():
    T = []
    for i, (z, g, s, sd) in enumerate(((0, .95, -2.5, 1), (.30, .70, -1.5, 4), (.57, .45, 0, 6))):
        l = 3. - z - .1; h = lampe(i, l) * np.interp(t(l), (0, .5, 1.3, l), (1, 1, .55, 0)); T += [P(schuetz(g, sd, .95), s, z), P(h, -19, z + .06), P(stoss(stab(1180 + 160 * i, .14, -.4, i, (1, 2.32, 4.25)), [(0, 1, .3), (.02 + .006 * i, .5, .35)]), -19, z + .115)]
    T += [P(reverb(lp(turmglocke(1., 2.12), 3600, 1), .9, 2000, .55, 21, .03), 0, .88), P(erde(66, .2, 11, .3, .3), -14, .88)]; return aus(ort(mix(*T), .4), 3., .55)
def forschung():
    # Federwerk läuft ab, der Deckel springt auf, eine Glasglocke wird abgehoben
    zz = np.cumsum([0, .050, .054, .061, .071, .084]); fed = platte(.3, .2, .004, (.3, .4), .05, 1200, fmin=300, tilt=-.1, seed=70); T = []
    for i, z in enumerate(zz): T += [P(stoss(fed, [(0, 1, .2), (.008, .3, .25)]), -9 + 1. * i, z), P(stoss(stab(1350 + 40 * i, .03, -.1, i), [(0, 1, .16)]), -12 + i, z)]
    luft = strom(noise(.5, 1801), lambda f, z: rosa(f) * glocke_f(f, 500 + 1300 * z, .7), ring=False) * np.sin(PI * t(.5) / .5) ** 2; T += [P(schuetz(.25, 5, 1.), 0, .44), P(erde(105, .11, 13, .3, .5), -4, .455), P(luft, -14, .47)]
    # dünnes Glas: Ringmoden, je zwei dicht beieinander. Zwei Berührungen, die zweite leiser und an anderer Stelle
    for z, f, g, l in ((.80, 1043, -5, 1.3), (.925, 1049, -10, 1.2), (1.13, 1046, -16, 1.0)):
        V = np.array([1, 2.32, 4.25, 6.63]); fr = np.concatenate([f * V, f * V * 1.004]); y = klangkoerper(fr, np.tile([1.1, .6, .3, .15], 2) * l, np.array([1, .55, .28, .1, .65, .3, .16, .05]) * rng(int(f)).uniform(.6, 1.2, 8), l); T.append(P(signal.fftconvolve(y, puls(.4))[:len(y)], g, z))
    return aus(ort(mix(*T), .4), 2.25, .5)
def laufwerk(sek, r, a, seed, takt=7.):
    """alles, was sich dreht, bei Drehzahl r(t) (1 = normal) und Kraft a(t): Generator, Luft, Lager und die Klinke, die mitzählt"""
    x = t(sek); R, A = r(x), a(x); ph = 2 * PI * np.cumsum(R) / SR; W = 1 + .25 * lp(noise(sek, 1890 + seed), 3) * 60
    hum = sum(g * np.sin(f * STIMM * ph + p) * A ** (.7 + .12 * i) for i, (f, g, p) in enumerate(((50, .45, 0), (100, 1., .5), (101, .3, 0), (150, .4, 1), (200, .75, 2), (300, .6, .2), (400, .5, 1.1), (600, .32, 2.2), (800, .18, 1), (1200, .08, 0)))) * (1 + .22 * np.sin(12.5 * ph))
    luft = strom(noise(sek, 1900 + seed), lambda f, z: rosa(f) * (glocke_f(f, 90 + 800 * r(z), .6) + .8 * glocke_f(f, 50 + 260 * r(z), .5) + .35 * glocke_f(f, 200 + 2200 * r(z), .6)) * a(z) ** 1.1, ring=False) * (1 + .5 * np.sin(25 * ph)); w = np.cumsum(R) / SR * takt; i = np.flatnonzero(np.diff(np.floor(w)) > 0); return hum, luft, x[i], R[i]
def strom_weg():
    sek = 3.2; r = lambda x: np.clip(np.exp(-(np.maximum(x - .06, 0) / 1.55) ** 1.5), .0, 1); a = lambda x: np.clip(np.exp(-(np.maximum(x, 0) / 1.45) ** 2.1), 0, 1) * np.minimum(1, np.maximum(x, 0) / .02)
    hum, luft, Z, R = laufwerk(sek, r, a, 1); T = [P(schuetz(1., 1, 1.), 0), P(hum, -7), P(luft, -7)]
    for i, (z, q) in enumerate(zip(Z, R)): T.append(P(klinke(1, i % 6, q < .5), -17 + 7 * min(1, max(0, (1 - q) / .7)) - 5 * max(0, z - 2.), z))
    T += [P(schuetz(.3, 6, .7), -11, .33), P(schuetz(.15, 8, .7), -14, .61), P(brocken(520, 9, 3, .07, 5), -21, 2.70), P(brocken(840, 10, 2, .05, 5), -26, 2.90)]; return aus(ort(mix(*T), .4), sek, .25)
def strom_da():
    sek = 2.9; r = lambda x: np.clip(.12 + .88 * (1 - np.exp(-(np.maximum(x - .1, 0) / .50) ** 1.6)) * (1 + .03 * np.exp(-((x - 1.25) / .2) ** 2)), 0, 1.1); a = lambda x: np.interp(x, (0, .1, .7, 1.2, 1.6, 2.9), (0, .12, .6, 1, .85, .0)) ** 1.1
    hum, luft, Z, R = laufwerk(sek, r, a, 2); T = [P(stoss(stab(820, .06, -.1, 3), [(0, 1, .22)]), -8), P(schuetz(.95, 2, 1.), 0, .085), P(hum, -5), P(luft, -8)]
    for i, (z, q) in enumerate(zip(Z, R)):
        if z < 1.15: T.append(P(klinke(1, i % 6, q < .5), -12 - 8 * q, z))
    q = t(1.2); d = strom(noise(1.2, 1950), lambda f, z: rosa(f) * glocke_f(f, 1500 - 600 * z, .8), ring=False) * np.minimum(1, q / .1) * np.exp(-q / .3) * np.minimum(1, (1.2 - q) / .3); T += [P(schuetz(.55, 4, .95), -1, 1.20), P(d, -13, 1.28)]; return aus(ort(mix(*T), .4), sek, .6)
ALLE = dict(tag=(tag, -27, 1), nacht=(nacht, -28, 1), mine=(mine, -23, 1), band=(band, -29, 1), kraftwerk=(kraftwerk, -22, 1), windrad=(windrad, -25, 1), leitung=(leitung, -30, 1), stadt=(stadt, -27, 1), hacke=(hacke, -22, 1),
    bauen_1=(lambda: bauen(1), -19, 0), bauen_2=(lambda: bauen(2), -19, 0), bauen_3=(lambda: bauen(3), -19, 0), abreissen=(abreissen, -20, 0), geht_nicht=(geht_nicht, -23, 0), klick=(klick, -26, 0), vertrag=(vertrag, -19, 0), stufe=(stufe, -18, 0),
    forschung=(forschung, -19, 0), strom_weg=(strom_weg, -18, 0), strom_da=(strom_da, -18, 0))
def mache(name):
    import time; z = time.time(); f, ziel, schleife = ALLE[name]; save(HIER, name, f(), ziel, bool(schleife)); return f'{name} {time.time() - z:.1f}s'
if __name__ == '__main__':
    namen = sys.argv[1:] or list(ALLE)
    if len(namen) < 3: [print(mache(k)) for k in namen]
    else:
        from multiprocessing import Pool
        with Pool(2) as p: [print(z, flush=True) for z in p.imap_unordered(mache, namen, chunksize=1)]
