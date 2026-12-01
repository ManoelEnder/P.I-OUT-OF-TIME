import sys
import numpy as np
from scipy.signal import lfilter, butter, sosfilt
from scipy.io import wavfile

SR = 48000
DUR = 50.0
N = int(SR * DUR)
rng = np.random.default_rng(1975)


def t_of(n):
    return np.arange(n) / SR


def env_adsr(n, a, d, s, r):
    e = np.ones(n) * s
    na, nd, nr = int(a * SR), int(d * SR), int(r * SR)
    na = min(na, n); e[:na] = np.linspace(0, 1, na, endpoint=False) if na else e[:na]
    nd = min(nd, n - na)
    if nd > 0: e[na:na + nd] = np.linspace(1, s, nd)
    if nr > 0 and nr < n: e[-nr:] *= np.linspace(1, 0, nr)
    return e


def lp(x, fc, order=2):
    sos = butter(order, min(fc, SR / 2 * 0.95), 'low', fs=SR, output='sos')
    return sosfilt(sos, x, axis=0)


def hp(x, fc, order=2):
    sos = butter(order, fc, 'high', fs=SR, output='sos')
    return sosfilt(sos, x, axis=0)


def bp(x, lo, hi, order=2):
    sos = butter(order, [lo, min(hi, SR / 2 * 0.95)], 'band', fs=SR, output='sos')
    return sosfilt(sos, x, axis=0)


def saw(freq, n, phase=0.0):
    ph = (np.cumsum(np.full(n, freq) if np.isscalar(freq) else freq) / SR + phase) % 1.0
    return 2 * ph - 1


def sq(freq, n, duty=0.5):
    ph = (np.cumsum(np.full(n, freq) if np.isscalar(freq) else freq) / SR) % 1.0
    return np.where(ph < duty, 1.0, -1.0)


def sine(freq, n, phase=0.0):
    return np.sin(2 * np.pi * (np.cumsum(np.full(n, freq) if np.isscalar(freq) else freq) / SR) + phase)


def noise(n):
    return rng.standard_normal(n)


def mtof(m):
    return 440.0 * 2 ** ((m - 69) / 12)


def place(bus, sig, at, gain=1.0, pan=0.0):
    i = int(at * SR)
    if i >= len(bus): return
    sig = sig[: len(bus) - i]
    if sig.ndim == 1:
        l = np.cos((pan + 1) * np.pi / 4); r = np.sin((pan + 1) * np.pi / 4)
        bus[i:i + len(sig), 0] += sig * gain * l * 1.414
        bus[i:i + len(sig), 1] += sig * gain * r * 1.414
    else:
        bus[i:i + len(sig)] += sig * gain


def automation(keys):
    tt = t_of(N)
    ks = np.array(keys)
    return np.interp(tt, ks[:, 0], ks[:, 1])


def reverb(x, mix=0.25, size=1.0):
    out = np.zeros_like(x)
    for ch in range(2):
        acc = np.zeros(len(x))
        for d, g in [(1557, .84), (1617, .83), (1491, .84), (1422, .83), (1277, .82), (1356, .82)]:
            D = int(d * size * (1 + 0.013 * ch) * SR / 44100)
            a = np.zeros(D + 1); a[0] = 1; a[-1] = -g
            acc += lfilter([1], a, x[:, ch])
        acc /= 6
        for d, g in [(225, .5), (556, .5), (441, .5)]:
            D = int(d * SR / 44100)
            b = np.zeros(D + 1); b[0] = -g; b[-1] = 1
            a = np.zeros(D + 1); a[0] = 1; a[-1] = -g
            acc = lfilter(b, a, acc)
        out[:, ch] = acc
    out = lp(hp(out, 180), 6000)
    return x * (1 - mix) + out * mix * 1.6


def tape(x, wow=0.0018, flutter=0.0004):
    tt = t_of(len(x))
    dev = wow * np.sin(2 * np.pi * 0.55 * tt) / (2 * np.pi * 0.55) + flutter * np.sin(2 * np.pi * 7.3 * tt) / (2 * np.pi * 7.3)
    src = np.clip(tt + dev, 0, tt[-1])
    y = np.stack([np.interp(src, tt, x[:, c]) for c in range(2)], axis=1)
    y = np.tanh(y * 1.4) / 1.4
    return lp(y, 9000)


def stereo(m):
    return np.stack([m, m], axis=1)


# ---------------------------------------------------------------- music
music = np.zeros((N, 2))

def pad_chord(notes, start, dur, gain=0.11, cutoff=900, detune=0.006):
    n = int(dur * SR)
    tt = t_of(n)
    acc = np.zeros((n, 2))
    for m in notes:
        f0 = mtof(m)
        for k, (dt, pan) in enumerate([(-detune, -0.6), (0, 0), (detune, 0.6)]):
            v = saw(f0 * (1 + dt) * (1 + 0.0015 * np.sin(2 * np.pi * (0.13 + 0.05 * k) * tt)), n, rng.random())
            l = np.cos((pan + 1) * np.pi / 4); r = np.sin((pan + 1) * np.pi / 4)
            acc[:, 0] += v * l; acc[:, 1] += v * r
    lfo = cutoff * (1 + 0.35 * np.sin(2 * np.pi * 0.08 * tt + start))
    out = np.zeros_like(acc)
    seg = SR // 10
    for i in range(0, n, seg):
        out[i:i + seg] = lp(acc[i:i + seg + 2000], float(np.mean(lfo[i:i + seg])))[:len(acc[i:i + seg])]
    out *= env_adsr(n, 2.2, 0.5, 1.0, 2.4)[:, None] * gain / len(notes)
    place(music, out, start)


def pluck(m, start, gain=0.09, dur=0.5, pan=0.0, cutoff=2400):
    n = int(dur * SR)
    tt = t_of(n)
    f0 = mtof(m)
    v = 0.6 * sq(f0, n, 0.35) + 0.4 * saw(f0 * 1.003, n)
    e = np.exp(-tt * 7.5)
    v = lp(v * e, cutoff) * (1 - np.exp(-tt * 400))
    place(music, v * gain, start, pan=pan)


def bell(m, start, gain=0.12, dur=3.0, pan=0.0):
    n = int(dur * SR)
    tt = t_of(n)
    f0 = mtof(m)
    v = sine(f0, n) + 0.35 * sine(f0 * 2.01, n) * np.exp(-tt * 2.5) + 0.18 * sine(f0 * 3.98, n) * np.exp(-tt * 4)
    v *= np.exp(-tt * 1.3) * (1 - np.exp(-tt * 300))
    place(music, v * gain, start, pan=pan)


# 0 - 6: rebobina, chegada em 1975
n = int(6 * SR); tt = t_of(n)
sw = lp(saw(mtof(45), n) + saw(mtof(52) * 1.004, n) + saw(mtof(57) * 0.997, n), 1200) * np.interp(tt, [0, 5.5, 6], [0, 1, 0.6]) ** 2 * 0.05
place(music, sw, 0.0)
# 6 - 27: montagem. Am - F - C - G, teclas suaves
prog = [([45, 52, 57, 60], 6.0), ([41, 48, 53, 57], 11.0), ([36, 48, 52, 55], 16.0), ([43, 50, 55, 59], 21.0)]
for i, (ch, st) in enumerate(prog):
    nxt = prog[i + 1][1] if i + 1 < len(prog) else 27.0
    pad_chord(ch, st, nxt - st + 1.5, gain=0.11, cutoff=1100)
step = 60 / 70 / 2
t = 6.5
while t < 26.5:
    sec = 0 if t < 11 else 1 if t < 16 else 2 if t < 21 else 3
    ch = prog[sec][0]
    k = int(round((t - 6.5) / step))
    pluck(ch[1 + k % 3] + 12, t, gain=0.035, pan=-0.3 if k % 2 else 0.3, cutoff=1800)
    t += step
for m, st in [(76, 23.6), (79, 24.4), (84, 25.2)]:
    bell(m, st, gain=0.06, pan=0.2)
# 27 - 46: o futuro volta. maior, mais aberto
prog2 = [([48, 55, 60, 64], 27.0), ([41, 53, 57, 60], 31.5), ([45, 52, 57, 60], 36.0), ([43, 55, 59, 62], 40.5)]
for i, (ch, st) in enumerate(prog2):
    nxt = prog2[i + 1][1] if i + 1 < len(prog2) else 47.0
    pad_chord(ch, st, nxt - st + 2.0, gain=0.13, cutoff=1500)
mel = [(76, 28.0), (79, 29.4), (81, 30.8), (79, 32.6), (76, 34.0), (74, 36.4), (76, 37.8), (72, 39.6), (74, 41.4), (76, 43.0), (72, 44.8)]
for m, st in mel:
    bell(m, st, gain=0.075, dur=3.4, pan=-0.1)
# 46 - 50: fim da gravacao
n = int(4 * SR); tt = t_of(n)
end_tone = (sine(mtof(48), n) + 0.5 * sine(mtof(55) * 1.003, n) + 0.3 * sine(mtof(64), n)) * env_adsr(n, 0.3, 0.2, 1, 3.0) * 0.08
place(music, end_tone, 46.0)
music[int(47.6 * SR):int(47.6 * SR) + 10] *= 1.0

music = tape(reverb(music, mix=0.32, size=1.2))

# ---------------------------------------------------------------- ambiencia
amb = np.zeros((N, 2))
tt = t_of(N)
hum = (sine(60, N) * 0.5 + sine(120, N) * 0.3 + sine(180, N) * 0.12) * 0.012
air = lp(hp(noise(N), 120), 1800) * 0.006
buzz = bp(saw(120, N), 2000, 6000) * 0.0015 * (1 + 0.5 * (rng.random(N) > 0.9995).cumsum() % 2)
amb += stereo(hum) + np.stack([air, np.roll(air, 1100)], 1) + stereo(buzz)
hiss = hp(noise(N), 5000) * 0.0012

ambgain = automation([[0, 0], [0.6, 0.8], [27, 0.8], [46, 0.6], [47.6, 0], [50, 0]])
amb *= ambgain[:, None]
for k in np.arange(7.0, 26.0, 1.0):
    n = int(0.02 * SR); e = np.exp(-t_of(n) * 300)
    tick = bp(noise(n), 2500, 7000) * e * 0.04
    place(amb, tick, k + 0.003 * rng.standard_normal(), pan=0.55)

# ---------------------------------------------------------------- efeitos
sfx = np.zeros((N, 2))


def sfx_tape_click():
    n = int(0.35 * SR); tt = t_of(n)
    a = bp(noise(n), 800, 5000) * np.exp(-tt * 90) * 0.7
    b = sine(1800, n) * np.exp(-tt * 140) * 0.35
    c = lp(noise(n), 300) * np.exp(-tt * 18) * 0.5
    d = np.zeros(n); j = int(0.11 * SR); d[j:] = bp(noise(n - j), 1500, 6000) * np.exp(-t_of(n - j) * 120) * 0.45
    motor = sine(95, n) * np.clip((tt - 0.12) * 8, 0, 1) * np.exp(-np.maximum(tt - 0.2, 0) * 6) * 0.05
    return a + b + c + d + motor


def sfx_tool(seed):
    r = np.random.default_rng(seed)
    n = int(0.25 * SR); tt = t_of(n)
    f = r.uniform(2200, 4200)
    v = (sine(f, n) + 0.6 * sine(f * 1.47, n) + 0.3 * sine(f * 2.31, n)) * np.exp(-tt * r.uniform(35, 60)) * 0.25
    v += bp(r.standard_normal(n), 3000, 9000) * np.exp(-tt * 200) * 0.4
    return v


def sfx_handle(seed):
    r = np.random.default_rng(seed)
    n = int(0.7 * SR); tt = t_of(n)
    v = bp(r.standard_normal(n), 300, 2200) * np.sin(np.pi * np.clip(tt / 0.6, 0, 1)) ** 2 * 0.12
    return v


def sfx_crt_on():
    n = int(1.6 * SR); tt = t_of(n)
    thump = lp(noise(n), 150) * np.exp(-tt * 12) * 0.9 + sine(55, n) * np.exp(-tt * 9) * 0.4
    crackle = bp(noise(n), 1500, 9000) * (rng.random(n) > 0.985) * np.exp(-tt * 3) * 1.6
    whine = sine(15625 * 0.92, n) * np.clip(tt * 4, 0, 1) * np.exp(-tt * 1.1) * 0.025
    stat = bp(noise(n), 2000, 8000) * np.exp(-tt * 5) * 0.12
    return thump + crackle + whine + stat


def sfx_crt_off():
    n = int(1.4 * SR); tt = t_of(n)
    pop = lp(noise(n), 400) * np.exp(-tt * 30) * 0.9
    zap = sine(np.interp(tt, [0, 0.25], [2600, 80]), n) * np.exp(-tt * 9) * 0.25
    fade = bp(noise(n), 500, 4000) * np.exp(-tt * 14) * 0.25
    return pop + zap + fade


def sfx_discovery():
    n = int(1.6 * SR); tt = t_of(n)
    beep = sq(1046, n, 0.5) * ((tt > 0.0) & (tt < 0.09)) + sq(1568, n, 0.5) * ((tt > 0.13) & (tt < 0.3))
    beep = lp(beep, 3000) * 0.12
    mech = bp(noise(n), 600, 3500) * (np.exp(-tt * 60) + np.exp(-np.maximum(tt - 0.4, 0) * 60) * (tt > 0.4)) * 0.4
    return beep + mech


def sfx_rewind():
    n = int(2.4 * SR); tt = t_of(n)
    f = np.interp(tt, [0, 0.3, 2.0, 2.4], [180, 900, 2600, 300])
    v = sine(f * (1 + 0.04 * np.sin(2 * np.pi * 23 * tt)), n) * 0.12 + bp(noise(n), 1000, 6000) * 0.08
    v *= np.interp(tt, [0, 0.15, 2.1, 2.4], [0, 1, 1, 0])
    clunk = np.zeros(n); j = int(2.1 * SR); clunk[j:] = lp(noise(n - j), 900) * np.exp(-t_of(n - j) * 40) * 0.8
    return v + clunk


def sfx_glitch(dur=0.9, seed=3):
    r = np.random.default_rng(seed)
    n = int(dur * SR)
    out = np.zeros(n)
    i = 0
    while i < n:
        L = int(r.uniform(0.012, 0.06) * SR)
        kind = r.integers(0, 3)
        tt = t_of(L)
        if kind == 0: seg = sq(r.uniform(200, 2000), L, 0.5) * 0.25
        elif kind == 1: seg = r.standard_normal(L) * 0.3
        else: seg = np.zeros(L)
        reps = r.integers(1, 4)
        for _ in range(reps):
            out[i:i + L] += seg[: max(0, min(L, n - i))]
            i += L
    q = np.round(out * 6) / 6
    return lp(q, 7000) * np.interp(t_of(n), [0, dur * 0.8, dur], [1, 1, 0])


def sfx_impact():
    n = int(3.5 * SR); tt = t_of(n)
    boom = sine(np.interp(tt, [0, 0.4], [90, 38]), n) * np.exp(-tt * 1.6) * 0.9
    crack = bp(noise(n), 200, 6000) * np.exp(-tt * 9) * 0.8
    metal = np.zeros(n)
    for f, d in [(620, 3.5), (1130, 4.2), (1710, 5.0), (2390, 6.0)]:
        metal += sine(f, n) * np.exp(-tt * d) * 0.07
    shards = bp(noise(n), 3000, 10000) * (rng.random(n) > 0.997) * np.exp(-tt * 2.5) * 3
    return np.tanh((boom + crack + metal + shards) * 1.3)


def sfx_whoosh(dur=0.8, lo=300, hi=2500, gain=0.25):
    n = int(dur * SR); tt = t_of(n)
    x = noise(n)
    out = np.zeros(n)
    seg = n // 12
    for k in range(12):
        fc = lo + (hi - lo) * np.sin(np.pi * k / 11)
        a, b = k * seg, (k + 1) * seg if k < 11 else n
        out[a:b] = bp(x[max(0, a - 2000):b], fc * 0.7, fc * 1.4)[-(b - a):]
    return out * np.sin(np.pi * tt / dur) ** 2 * gain


def sfx_reveal(dur=2.2):
    n = int(dur * SR); tt = t_of(n)
    v = (sine(mtof(69), n) + sine(mtof(76) * 1.003, n) + 0.5 * sine(mtof(81), n)) * (tt / dur) ** 2.5
    v = v * np.where(tt > dur - 0.05, np.linspace(1, 0, n), 1)
    return lp(v, 4000) * 0.08 + bp(noise(n), 2000, 8000) * (tt / dur) ** 3 * 0.04


cues = [
    (0.1, sfx_rewind(), 0.7, 0.0), (3.2, sfx_whoosh(0.8, 300, 2000, 0.25), 1.0, 0.0), (5.2, sfx_reveal(), 0.7, 0.0),
    (6.15, sfx_tape_click(), 0.9, 0.0),
    (7.9, sfx_handle(11), 1.0, -0.3), (8.4, sfx_tool(11), 0.8, 0.2), (11.9, sfx_handle(12), 1.0, 0.3),
    (16.6, sfx_tool(12), 0.9, 0.25), (18.6, sfx_tool(13), 1.0, 0.1),
    (21.65, sfx_crt_on(), 0.6, 0.4), (23.6, sfx_discovery(), 0.8, 0.3),
    (27.1, sfx_whoosh(0.9, 300, 1600, 0.16), 1.0, -0.5), (28.3, sfx_whoosh(0.9, 300, 1700, 0.16), 1.0, 0.5), (29.5, sfx_whoosh(0.9, 300, 1800, 0.16), 1.0, 0.0),
    (30.4, sfx_reveal(), 0.5, 0.0), (32.0, sfx_discovery(), 0.5, 0.0), (34.0, sfx_tape_click(), 0.6, 0.0),
    (39.2, sfx_reveal(1.6), 0.5, 0.0), (47.6, sfx_crt_off(), 0.8, 0.0),
]
for at, sig, g, pan in cues:
    place(sfx, sig, at, g, pan)
sfx = reverb(sfx, mix=0.18, size=0.7)

# ---------------------------------------------------------------- mix
mix = music * 1.0 + amb * 1.0 + sfx * 0.85
mix = hp(mix, 28)
fade_in = np.clip(t_of(N) / 0.05, 0, 1)
fade_out = np.clip((DUR - t_of(N)) / 1.2, 0, 1)
mix *= (fade_in * fade_out)[:, None]
peak = np.max(np.abs(mix))
rms = np.sqrt(np.mean(mix ** 2))
target_rms = 10 ** (-20 / 20)
mix *= min(target_rms / rms, 0.89 / peak)
mix = np.tanh(mix * 1.05) / np.tanh(1.05)
out = sys.argv[1]
wavfile.write(out, SR, (np.clip(mix, -1, 1) * 32767).astype(np.int16))
print("peak", np.max(np.abs(mix)), "rms dB", 20 * np.log10(np.sqrt(np.mean(mix ** 2))))
