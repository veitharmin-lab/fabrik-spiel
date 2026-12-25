"""Klangwerkzeug: alles rechnet mit 48 kHz und ist wiederholbar (fester Zufall).
Schleifen sind RINGFÖRMIG gedacht: Rauschen, Filter, Hall und Ereignisse laufen über das Ende hinaus in den Anfang.
Wer nur die Ring-Werkzeuge benutzt (cnoise, cfilter, creverb, place, cenv), bekommt nahtlose Schleifen."""
import numpy as np, os, subprocess, tempfile
from scipy import signal
import soundfile as sf, pyloudnorm as pyln
SR = 48000
def rng(seed): return np.random.default_rng(seed)
def n(sec): return int(round(sec * SR))
def t(sec): return np.arange(n(sec)) / SR
def db(x): return 10 ** (x / 20)

# ---------- Ring-Werkzeuge für Schleifen ----------
def cnoise(sec, shape, seed):
    """Rauschen, das nahtlos wiederholt. shape(f) -> Amplitude je Frequenz (Hz), z. B. lambda f: band(f,200,900)/np.sqrt(f+1)"""
    N = n(sec); f = np.fft.rfftfreq(N, 1 / SR); a = np.asarray(shape(f), float)
    X = a * np.exp(2j * np.pi * rng(seed).random(len(f))); X[0] = 0
    x = np.fft.irfft(X, N); return x / (np.sqrt(np.mean(x ** 2)) + 1e-12)
def band(f, lo, hi, slope=2.0):
    """weicher Bandpass als Form, slope = Steilheit (2 = 12 dB/Oktave)"""
    f = np.maximum(f, 1e-6); return 1 / np.sqrt(1 + (lo / f) ** (2 * slope)) / np.sqrt(1 + (f / hi) ** (2 * slope))
def cfilter(x, shape):
    f = np.fft.rfftfreq(len(x), 1 / SR); return np.fft.irfft(np.fft.rfft(x) * shape(f), len(x))
def cenv(sec, points):
    """Hüllkurve im Ring: points = [(Zeit, Wert), ...], weich (Kosinus) verbunden, am Ende geht es zum ersten Punkt zurück"""
    p = sorted(points); T = [a for a, _ in p]; V = [b for _, b in p]
    T = [T[-1] - sec] + T + [T[0] + sec]; V = [V[-1]] + V + [V[0]]
    x = t(sec); i = np.clip(np.searchsorted(T, x, 'right') - 1, 0, len(T) - 2); T = np.array(T); V = np.array(V)
    u = (x - T[i]) / np.maximum(T[i + 1] - T[i], 1e-9); return V[i] + (V[i + 1] - V[i]) * (1 - np.cos(np.pi * u)) / 2
def cwobble(sec, rate, depth, seed):
    """langsame zufällige Schwankung im Ring um 1, rate in Hz"""
    x = cnoise(sec, lambda f: (f > 0) * np.exp(-(f / rate) ** 2), seed); return 1 + depth * x / (np.abs(x).max() + 1e-9)
def place(buf, at, snd, gain=1.0):
    """Ereignis in eine Schleife legen, läuft über das Ende in den Anfang. buf wird verändert."""
    i = (n(at) + np.arange(len(snd))) % len(buf); np.add.at(buf, i, snd * gain); return buf
def csine(sec, f, phase=0.0):
    """Sinus, auf die nächste Frequenz gerundet, die in die Schleife passt"""
    k = max(1, round(f * sec)); return np.sin(2 * np.pi * k * t(sec) / sec + phase)
def creverb(x, sec=0.6, dark=2500, wet=0.15, seed=9, pre=0.012):
    ir = room(sec, dark, seed, pre); N = len(x); h = np.zeros(N)
    np.add.at(h, np.arange(len(ir)) % N, ir); return x + wet * np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(h), N)

# ---------- Einzelklänge ----------
def room(sec=0.6, dark=2500, seed=9, pre=0.012):
    m = n(sec); ir = rng(seed).standard_normal(m) * np.exp(-6.9 * np.arange(m) / m)
    b, a = signal.butter(2, dark, fs=SR); ir = signal.lfilter(b, a, ir); ir = np.concatenate([np.zeros(n(pre)), ir]); return ir / np.sqrt(np.sum(ir ** 2))
def reverb(x, sec=0.6, dark=2500, wet=0.15, seed=9, pre=0.012):
    ir = room(sec, dark, seed, pre); y = np.concatenate([x, np.zeros(len(ir))]); w = signal.fftconvolve(x, ir); y[:len(w)] += wet * w[:len(y)]; return y
def lp(x, f, order=2): b, a = signal.butter(order, min(f, SR * .49), fs=SR); return signal.lfilter(b, a, x)
def hp(x, f, order=2): b, a = signal.butter(order, f, 'high', fs=SR); return signal.lfilter(b, a, x)
def bp(x, lo, hi, order=2): b, a = signal.butter(order, [lo, hi], 'band', fs=SR); return signal.lfilter(b, a, x)
def noise(sec, seed): return rng(seed).standard_normal(n(sec))
def ad(sec, attack=0.002, decay=None, curve=5.0):
    x = t(sec); d = decay or sec; e = np.minimum(1, x / max(attack, 1e-5)) * np.exp(-curve * np.maximum(0, x - attack) / d); k = min(len(e), n(0.005)); e[-k:] *= np.linspace(1, 0, k); return e
def modal(freqs, decays, amps, sec, strike=0.0008, seed=1):
    """Angeschlagener Körper: Teiltöne mit eigener Ausklingzeit (Zeit bis -60 dB), strike = Härte des Anschlags in s (klein = hart)"""
    x = t(sec); y = np.zeros(len(x)); r = rng(seed)
    for f, d, a in zip(freqs, decays, amps):
        if f < SR * .45: y += a * np.exp(-6.9 * x / d) * np.sin(2 * np.pi * f * x + r.random() * .3)
    k = max(2, n(strike)); w = np.hanning(2 * k)[:k]; y[:k] *= w[:len(y[:k])]
    e = min(len(y), n(0.01)); y[-e:] *= np.linspace(1, 0, e); return y
# Körper: Verhältnisse der Teiltöne. Grundton mal Verhältnis.
BAR = [1, 2.756, 5.404, 8.933, 13.34]; MARIMBA = [1, 3.93, 9.5]; PLATE = [1, 1.52, 2.03, 2.71, 3.44, 4.12, 5.31, 6.2, 7.7, 9.1]
BELL = [0.5, 1, 1.19, 1.5, 2, 2.51, 2.66, 3.01, 4.1]; TUBE = [1, 2.0, 3.01, 4.02]; STONE = [1, 1.37, 1.93, 2.41, 3.2, 4.4]
def drive(x, amount=1.5): return np.tanh(x * amount) / np.tanh(amount)
def fade(x, a=0.002, b=0.01):
    x = x.copy(); i, j = max(1, n(a)), max(1, n(b)); x[:i] *= np.linspace(0, 1, i); x[-j:] *= np.linspace(1, 0, j); return x
def mix(*parts):
    """mix((x, start, gain), ...) -> Summe, so lang wie nötig"""
    L = max(n(s) + len(x) for x, s, g in parts); y = np.zeros(L)
    for x, s, g in parts: y[n(s):n(s) + len(x)] += x * g
    return y

# ---------- Messen und speichern ----------
def lufs(x, loop=False):
    y = np.concatenate([x, x]) if loop else np.concatenate([x, np.zeros((max(0, n(0.4) - len(x)),) + x.shape[1:])]); return pyln.Meter(SR, block_size=0.4).integrated_loudness(y)
def loud(x):
    """größte Lautheit in 400 ms, für Einzelklänge"""
    m = pyln.Meter(SR); pad = np.zeros((n(.2),) + x.shape[1:]); y = np.concatenate([pad, x, pad]); best = -99
    for i in range(0, max(1, len(y) - n(.4)), n(.05)): best = max(best, m.integrated_loudness(np.concatenate([y[i:i + n(.4)]] * 2)))
    return best
def limit(x, peak=-1.5):
    """weiche Spitzenbegrenzung mit Vorausschau"""
    c = db(peak); a = np.abs(x) if x.ndim == 1 else np.abs(x).max(1); g = np.minimum(1, c / np.maximum(a, 1e-9)); w = n(0.003)
    from scipy.ndimage import minimum_filter1d, uniform_filter1d
    g = uniform_filter1d(minimum_filter1d(g, 2 * w + 1, mode='wrap'), w, mode='wrap'); return x * (g if x.ndim == 1 else g[:, None])
PAD = 0.25
def save(folder, name, x, target, loop):
    """Speichert name.wav (48 kHz, 24 bit) und name.mp3. Schleifen: target = LUFS der Schleife, im mp3 steht die Schleife mit 0,25 s Überhang auf beiden Seiten.
    Einzelklänge: target = größte 400-ms-Lautheit. x ist mono (N,) oder stereo (N,2)."""
    x = np.asarray(x, float); x = x - x.mean(0)
    for _ in range(3): x = limit(x * db(target - (lufs(x, True) if loop else loud(x))))
    assert np.isfinite(x).all() and np.abs(x).max() > 1e-3, name
    os.makedirs(folder, exist_ok=True); w = f'{folder}/{name}.wav'; sf.write(w, x, SR, 'PCM_24')
    y = np.concatenate([x[-n(PAD):], x, x[:n(PAD)]]) if loop else x
    tmp = f'{folder}/.{name}.tmp.wav'; sf.write(tmp, y, SR, 'PCM_16')
    subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', tmp, '-c:a', 'libmp3lame', '-b:a', '160k' if x.ndim > 1 else '96k', f'{folder}/{name}.mp3'], check=True); os.remove(tmp)
