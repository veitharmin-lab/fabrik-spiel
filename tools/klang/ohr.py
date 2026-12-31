"""Ersatz-Ohr: misst Klänge aus und fragt ein Hörmodell (YAMNet, 521 Alltagsgeräusche), wonach sie klingen.
Aufruf: python3 ohr.py ORDNER [name ...]   schreibt ORDNER/messung.json und ORDNER/bild_NAME.png (Spektrogramm)"""
import sys, os, json, glob, numpy as np, soundfile as sf
from scipy import signal
import lib
HERE = os.path.dirname(os.path.abspath(__file__))
LABELS = open(f'{HERE}/ohr/yamnet_label_list.txt').read().splitlines()
_i = None
def hear(x, sr=lib.SR, top=6):
    """wonach klingt es? Mittel über Fenster von 0,975 s, dazu die stärkste Stelle"""
    global _i
    if _i is None:
        from ai_edge_litert.interpreter import Interpreter
        _i = Interpreter(f'{HERE}/ohr/yamnet.tflite', num_threads=2); _i.allocate_tensors()
    if x.ndim > 1: x = x.mean(1)
    y = signal.resample_poly(x, 1, 3); y = y / (np.abs(y).max() + 1e-9) * 0.5
    if len(y) < 15600: y = np.concatenate([y, np.zeros(15600 - len(y))])
    S = []
    for s in range(0, len(y) - 15600 + 1, 7800):
        _i.set_tensor(_i.get_input_details()[0]['index'], y[s:s + 15600].astype(np.float32)); _i.invoke(); S.append(_i.get_tensor(_i.get_output_details()[0]['index'])[0])
    m, p = np.mean(S, 0), np.max(S, 0)
    return {LABELS[i]: round(float(m[i]), 2) for i in np.argsort(-m)[:top]}, {LABELS[i]: round(float(p[i]), 2) for i in np.argsort(-p)[:top]}
def measure(path):
    x, sr = sf.read(path); m = x.mean(1) if x.ndim > 1 else x
    f, P = signal.welch(m, sr, nperseg=min(len(m), 8192)); P = P + 1e-20
    A = 1.2588 * (12194 ** 2 * f ** 4) / ((f ** 2 + 20.6 ** 2) * np.sqrt((f ** 2 + 107.7 ** 2) * (f ** 2 + 737.9 ** 2)) * (f ** 2 + 12194 ** 2)); W = P * A ** 2
    share = lambda a, b: round(float(W[(f >= a) & (f < b)].sum() / W.sum() * 100), 1)
    i = np.argsort(-P[1:])[:1][0] + 1
    r = dict(dauer=round(len(m) / sr, 3), kanaele=x.ndim, spitze_db=round(float(20 * np.log10(np.abs(x).max())), 1), lufs=round(float(lib.lufs(x, True)), 1), lauteste_400ms=round(float(lib.loud(x)), 1),
        schwerpunkt_hz=int((f * W).sum() / W.sum()), staerkster_ton_hz=round(float(f[i]), 1),
        anteile_hoerbewertet=dict(bis_120=share(0, 120), bis_500=share(120, 500), bis_2000=share(500, 2000), scharf_2k_5k=share(2000, 5000), ueber_5k=share(5000, 24000)))
    e = np.sqrt(np.convolve(m ** 2, np.ones(480) / 480, 'same'))[::240]; r['dynamik_db'] = round(float(20 * np.log10((np.percentile(e, 98) + 1e-9) / (np.percentile(e, 10) + 1e-9))), 1)
    j = np.abs(np.diff(m)); r['naht'] = round(float(abs(m[0] - m[-1]) / (np.percentile(j, 99) + 1e-9)), 2)  # über etwa 2 knackt die Schleife
    r['klingt_wie'], r['staerkste_stelle'] = hear(x); return r
def picture(path, out):
    import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
    x, sr = sf.read(path); m = x.mean(1) if x.ndim > 1 else x
    fig, (a, b) = plt.subplots(2, 1, figsize=(10, 5), height_ratios=[1, 3], sharex=True); T = np.arange(len(m)) / sr
    a.plot(T[::8], m[::8], lw=.4); a.set_ylim(-1, 1); f, tt, Z = signal.spectrogram(m, sr, nperseg=2048, noverlap=1536); b.pcolormesh(tt, f, 10 * np.log10(Z + 1e-12), vmin=-110, vmax=-30, shading='auto'); b.set_yscale('log'); b.set_ylim(40, 16000)
    fig.suptitle(os.path.basename(path)); fig.tight_layout(); fig.savefig(out, dpi=70); plt.close(fig)
if __name__ == '__main__':
    d = sys.argv[1]; names = sys.argv[2:] or sorted(os.path.basename(p)[:-4] for p in glob.glob(f'{d}/*.wav') if not os.path.basename(p).startswith('.'))
    out = f'{d}/messung.json'; R = json.load(open(out)) if os.path.exists(out) else {}
    for k in names: R[k] = measure(f'{d}/{k}.wav'); picture(f'{d}/{k}.wav', f'{d}/bild_{k}.png'); print(k, json.dumps(R[k], ensure_ascii=False))
    json.dump(R, open(out, 'w'), ensure_ascii=False, indent=1)
