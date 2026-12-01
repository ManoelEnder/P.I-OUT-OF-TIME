import os, sys, uuid
import numpy as np
from scipy.signal import lfilter, butter, sosfilt
from scipy.io import wavfile

SR = 44100
OUT = sys.argv[1]
WHICH = sys.argv[2]


def t_of(n): return np.arange(n) / SR
def mtof(m): return 440.0 * 2 ** ((m - 69) / 12)
def lp(x, fc): return sosfilt(butter(2, min(fc, SR * 0.45), 'low', fs=SR, output='sos'), x, axis=0)
def hp(x, fc): return sosfilt(butter(2, fc, 'high', fs=SR, output='sos'), x, axis=0)
def bp(x, lo, hi): return sosfilt(butter(2, [lo, min(hi, SR * 0.45)], 'band', fs=SR, output='sos'), x, axis=0)


def osc(kind, freq, n, ph=0.0):
    p = (np.cumsum(np.full(n, freq) if np.isscalar(freq) else freq) / SR + ph) % 1.0
    if kind == 'saw': return 2 * p - 1
    if kind == 'sq': return np.where(p < 0.5, 1.0, -1.0)
    if kind == 'tri': return 1 - 4 * np.abs(p - 0.5)
    return np.sin(2 * np.pi * p)


class Track:
    def __init__(self, seconds, seed):
        self.N = int(seconds * SR)
        self.L = seconds
        self.buf = np.zeros((self.N + SR * 8, 2))
        self.rng = np.random.default_rng(seed)

    def place(self, sig, at, gain=1.0, pan=0.0):
        i = int(at * SR)
        if sig.ndim == 1:
            l = np.cos((pan + 1) * np.pi / 4) * 1.414; r = np.sin((pan + 1) * np.pi / 4) * 1.414
            sig = np.stack([sig * l, sig * r], 1)
        j = min(len(self.buf), i + len(sig))
        self.buf[i:j] += sig[: j - i] * gain

    def pad(self, notes, at, dur, gain, cutoff, kind='saw', det=0.006, atk=2.0, rel=2.5):
        n = int((dur + rel) * SR); tt = t_of(n)
        out = np.zeros((n, 2))
        for m in notes:
            for k, (d, pan) in enumerate([(-det, -0.7), (0, 0), (det, 0.7)]):
                v = osc(kind, mtof(m) * (1 + d) * (1 + 0.0012 * np.sin(2 * np.pi * (0.11 + 0.04 * k) * tt)), n, self.rng.random())
                out[:, 0] += v * np.cos((pan + 1) * np.pi / 4)
                out[:, 1] += v * np.sin((pan + 1) * np.pi / 4)
        out = lp(out, cutoff)
        env = np.minimum(1, tt / atk) * np.clip((dur + rel - tt) / rel, 0, 1)
        self.place(out * env[:, None] * gain / len(notes), at)

    def pluck(self, m, at, gain, dur=0.45, cutoff=2200, pan=0.0, kind='sq', decay=7.0):
        n = int(dur * SR); tt = t_of(n)
        v = 0.6 * osc(kind, mtof(m), n) + 0.4 * osc('saw', mtof(m) * 1.004, n)
        v = lp(v * np.exp(-tt * decay), cutoff) * (1 - np.exp(-tt * 500))
        self.place(v, at, gain, pan)

    def bell(self, m, at, gain, dur=3.0, pan=0.0, bright=1.0):
        n = int(dur * SR); tt = t_of(n); f = mtof(m)
        v = osc('sin', f, n) + 0.4 * bright * osc('sin', f * 2.0, n) * np.exp(-tt * 3) + 0.15 * bright * osc('sin', f * 3.01, n) * np.exp(-tt * 5)
        v *= np.exp(-tt * 1.2) * (1 - np.exp(-tt * 400))
        self.place(v, at, gain, pan)

    def keys(self, m, at, gain, dur=2.5, pan=0.0):
        n = int(dur * SR); tt = t_of(n); f = mtof(m)
        v = osc('sin', f, n) + 0.5 * osc('sin', f * 2.0, n) * np.exp(-tt * 4) + 0.25 * osc('tri', f, n)
        v += 0.12 * osc('sin', f * 7.0, n) * np.exp(-tt * 30)
        v *= np.exp(-tt * 1.6) * (1 - np.exp(-tt * 300)) * (1 + 0.15 * np.sin(2 * np.pi * 4.5 * tt))
        self.place(v, at, gain, pan)

    def tick(self, at, gain, lo=5000, hi=12000, decay=60):
        n = int(0.08 * SR); tt = t_of(n)
        self.place(bp(self.rng.standard_normal(n), lo, hi) * np.exp(-tt * decay), at, gain, self.rng.uniform(-0.3, 0.3))

    def kick(self, at, gain):
        n = int(0.4 * SR); tt = t_of(n)
        v = osc('sin', np.interp(tt, [0, 0.12], [110, 45]), n) * np.exp(-tt * 9)
        self.place(np.tanh(v * 1.5), at, gain)

    def finish(self, name, reverb_mix=0.3):
        x = self.buf
        x = reverb(x, reverb_mix)
        x = tape(x)
        tail = x[self.N:]
        x = x[:self.N].copy()
        x[:len(tail)] += tail[: self.N]
        x = hp(x, 30)
        rms = np.sqrt(np.mean(x ** 2))
        x *= min(10 ** (-18 / 20) / rms, 0.9 / np.max(np.abs(x)))
        x = np.tanh(x * 1.05) / np.tanh(1.05)
        path = os.path.join(OUT, name + ".wav")
        wavfile.write(path, SR, (np.clip(x, -1, 1) * 32767).astype(np.int16))
        if not os.path.exists(path + ".meta"):
            open(path + ".meta", "w").write("fileFormatVersion: 2\nguid: %s\n" % uuid.uuid4().hex)
        print(name, "ok")


def reverb(x, mix):
    out = np.zeros_like(x)
    for ch in range(2):
        acc = np.zeros(len(x))
        for d, g in [(1557, .85), (1617, .84), (1491, .85), (1422, .84), (1277, .83), (1356, .83)]:
            D = int(d * 1.25 * (1 + 0.013 * ch))
            a = np.zeros(D + 1); a[0] = 1; a[-1] = -g
            acc += lfilter([1], a, x[:, ch])
        acc /= 6
        for d, g in [(225, .5), (556, .5), (441, .5)]:
            b = np.zeros(d + 1); b[0] = -g; b[-1] = 1
            a = np.zeros(d + 1); a[0] = 1; a[-1] = -g
            acc = lfilter(b, a, acc)
        out[:, ch] = acc
    out = lp(hp(out, 200), 5500)
    return x * (1 - mix) + out * mix * 1.6


def tape(x):
    tt = t_of(len(x))
    dev = 0.0016 * np.sin(2 * np.pi * 0.4 * tt) / (2 * np.pi * 0.4) + 0.0003 * np.sin(2 * np.pi * 6.1 * tt) / (2 * np.pi * 6.1)
    src = np.clip(tt + dev, 0, tt[-1])
    y = np.stack([np.interp(src, tt, x[:, c]) for c in range(2)], 1)
    y = np.tanh(y * 1.3) / 1.3
    hiss = hp(np.random.default_rng(1).standard_normal((len(y), 2)), 5000) * 0.0009
    return lp(y, 8500) + hiss


if WHICH == 'title':
    T = Track(64.0, 11)
    chords = [[38, 50, 53, 57], [34, 46, 50, 53], [38, 50, 53, 57], [33, 45, 49, 52]]
    for i, ch in enumerate(chords):
        T.pad(ch, i * 16.0, 16.0, 0.16, 650, 'saw', 0.005, 4.0, 4.0)
        T.pad([ch[0] + 24, ch[2] + 24], i * 16.0 + 2.0, 13.0, 0.035, 2400, 'tri', 0.003, 5.0, 4.0)
    motif = [(74, 4.0), (72, 7.0), (69, 10.0), (77, 20.0), (76, 23.0), (74, 26.0), (74, 36.0), (72, 39.0), (69, 42.0), (73, 52.0), (72, 55.0), (69, 58.0)]
    for m, at in motif:
        T.bell(m, at, 0.08, 4.0, -0.25, 0.7)
        T.bell(m + 12, at + 0.37, 0.025, 3.0, 0.4, 0.4)
    for k in range(0, 64, 2):
        T.tick(k + 0.0, 0.015, 3000, 8000, 90)
    T.finish("music_title", 0.38)

elif WHICH == 'menu':
    T = Track(64.0, 22)
    bpm = 96; beat = 60 / bpm; bar = beat * 4
    prog = [([40, 52, 55, 59], [40, 40, 47, 40, 43, 40, 47, 45]), ([36, 48, 52, 55], [36, 36, 43, 36, 40, 36, 43, 41]),
            ([33, 45, 48, 52], [33, 33, 40, 33, 36, 33, 40, 38]), ([35, 47, 51, 54], [35, 35, 42, 35, 39, 35, 42, 40])]
    bars = int(64 / bar)
    for b in range(bars):
        ch, bass = prog[(b // 2) % 4]
        t0 = b * bar
        if b % 2 == 0: T.pad(ch, t0, bar * 2, 0.11, 900 + 300 * np.sin(b), 'saw', 0.006, 1.5, 1.5)
        for k, m in enumerate(bass):
            T.pluck(m, t0 + k * beat / 2, 0.11, 0.3, 900, 0.0, 'saw', 9.0)
        if b >= 2:
            for k in range(8):
                T.tick(t0 + k * beat / 2 + (0.012 if k % 2 else 0), 0.03 if k % 2 else 0.018)
        if b >= 4 and b % 2 == 0:
            T.kick(t0, 0.25); T.kick(t0 + 2 * beat, 0.18)
        if b >= 8:
            arp = [ch[1] + 12, ch[2] + 12, ch[3] + 12, ch[2] + 12]
            for k in range(8):
                T.pluck(arp[k % 4], t0 + k * beat / 2, 0.035, 0.4, 2600, -0.4 if k % 2 else 0.4, 'sq', 6.0)
    lead = [(71, 12.5, 1.2), (69, 14.0, 0.8), (67, 15.0, 2.0), (64, 22.5, 1.5), (67, 24.5, 1.5), (66, 26.5, 2.5),
            (71, 42.5, 1.2), (72, 44.0, 0.8), (71, 45.0, 1.5), (67, 47.0, 2.0), (64, 52.5, 1.5), (62, 54.5, 1.0), (64, 56.0, 3.0)]
    for m, at, d in lead:
        T.keys(m, at, 0.06, d + 1.8, 0.15)
    T.finish("music_menu", 0.3)

else:
    T = Track(64.0, 33)
    bpm = 70; beat = 60 / bpm; bar = beat * 4
    prog = [[45, 57, 60, 64], [41, 53, 57, 60], [36, 48, 52, 55], [43, 55, 59, 62]]
    bars = int(64 / bar)
    for b in range(bars):
        ch = prog[b % 4]
        t0 = b * bar
        T.pad(ch, t0, bar, 0.09, 1200, 'tri', 0.004, 1.2, 1.8)
        T.pad([ch[0] - 12], t0, bar, 0.08, 300, 'sin', 0.0, 0.3, 1.0)
        arp = [ch[1] + 12, ch[2] + 12, ch[3] + 12, ch[2] + 12, ch[1] + 24, ch[3] + 12, ch[2] + 12, ch[3] + 12]
        for k, m in enumerate(arp):
            T.keys(m, t0 + k * beat / 2 + T.rng.uniform(0, 0.012), 0.045 if k % 2 else 0.06, 2.0, -0.3 + 0.6 * (k / 7))
    mel = [(76, 9.0), (74, 10.7), (72, 12.4), (71, 14.5), (72, 22.8), (74, 24.5), (76, 26.2), (79, 27.9),
           (76, 36.7), (74, 38.4), (72, 40.1), (69, 42.0), (71, 50.4), (72, 52.1), (74, 53.8), (72, 56.0)]
    for m, at in mel:
        T.bell(m, at, 0.06, 3.5, 0.2, 0.8)
    T.finish("music_credits", 0.35)
