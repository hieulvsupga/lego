"""Tiếng cho phim quảng bá: python Tools/promo_audio.py <promo_events.txt> <ra.wav>. Mốc thời gian do PromoFilm.cs ghi ra."""
import numpy as np, os, sys, wave
from scipy.signal import butter, sosfilt, fftconvolve, resample
SR = 44100; A = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'Audio'); rng = np.random.default_rng(3); TAU = 2 * np.pi
ev = [(float(a), k, float(x), float(s)) for a, k, x, s in (l.split() for l in open(sys.argv[1]))]
T = {k: t for t, k, _, _ in ev if k not in ('snap', 'servo', 'lock', 'wheel')}; fin = T['finale']
def load(n):
    with wave.open(os.path.join(A, n + '.wav')) as w: return np.frombuffer(w.readframes(1 << 30), '<i2') / 32768
cin = load('cinema'); N = int(fin * SR) + len(cin)
sfx, mus, wet = np.zeros((N, 2)), np.zeros((N, 2)), np.zeros((N, 2))
def put(bus, y, at, g=1, pan=0, send=0):
    i = int(at * SR); j = 0
    if i < 0: j, i = -i, 0
    y = y[j:j + N - i]; p = (np.clip(pan, -1, 1) + 1) * np.pi / 4; s = np.stack([y * np.cos(p), y * np.sin(p)], 1) * g * 1.414
    bus[i:i + len(y)] += s
    if send: wet[i:i + len(y)] += s * send
def filt(x, f, kind): return sosfilt(butter(2, f, kind, fs=SR, output='sos'), x)
def tm(d): return np.arange(int(d * SR)) / SR
def noise(n): return rng.standard_normal(n)
def pitch(y, k): return np.interp(np.arange(0, len(y) - 1, k), np.arange(len(y)), y)

# ---- gạch
snaps = [load(f'snap_{i}') for i in range(6)]; last = -1
sn = [e for e in ev if e[1] == 'snap']
for q, (t, _, x, s) in enumerate(sn):
    i = rng.integers(6); i = (i + 1) % 6 if i == last else i; last = i; near = [e for e in sn if abs(e[0] - t) < .1]
    put(sfx, pitch(snaps[i], np.interp(s, [.15, 1.6], [1.22, .80]) * rng.uniform(.97, 1.03)), t - .014, .64 * rng.uniform(.7, 1) / max(1, len(near)) ** .45, x * .8 + rng.uniform(-.25, .25), .22)
def boom(d=2.2, f0=95, f1=34, body=1):
    t = tm(d); f = f1 + (f0 - f1) * np.exp(-t / .07); y = np.sin(TAU * np.cumsum(f) / SR) * np.exp(-t / (d * .27)); return np.tanh(y * 1.8) * body + filt(noise(len(t)), 900, 'low') * np.exp(-t / .09) * .8
def clank(k=1):
    """Khoá cơ khí: chốt kim loại dập vào nhựa đặc."""
    t = tm(.9); y = sum(a * np.sin(TAU * f * k * rng.uniform(.98, 1.02) * t) * np.exp(-t / d) for f, d, a in ((172, .11, 1.1), (411, .10, .6), (655, .15, .42), (1093, .12, .34), (1741, .07, .26), (2690, .05, .22)))
    y += filt(noise(len(t)), [1500, 9000], 'band') * np.exp(-t / .006) * 1.6; l = int(.035 * SR); y[l:] += .35 * y[:-l]; return np.tanh(y * .8)
def servo(d=.36, a=240, b=620):
    t = tm(d); e = np.sin(np.pi * np.clip(t / d, 0, 1)) ** .6; f = a + (b - a) * np.sin(np.pi * .5 * t / d) ** 2; ph = TAU * np.cumsum(f) / SR
    y = filt(np.sign(np.sin(ph)) * .5 + np.sin(ph * 2.01) * .5 + np.sin(ph * 5.03) * .25, [350, 4200], 'band') * (1 + .35 * np.sin(TAU * 46 * t)); return y * e + filt(noise(len(t)), [2500, 7000], 'band') * e * .12
def whoosh(d, lo, hi, peak=.5, rev=False):
    t = tm(d); u = t / d; e = np.where(u < peak, (u / peak) ** 2.2, ((1 - u) / (1 - peak)) ** 1.6); y = np.zeros(len(t)); n = noise(len(t))
    for k in range(5): f = lo * (hi / lo) ** (k / 4); c = np.exp(-((u - (k / 4 if not rev else 1 - k / 4)) / .28) ** 2); y += filt(n, [f * .7, min(f * 1.5, 16000)], 'band') * c
    return y * e * 2
prev = None
for t, k, x, s in ev:
    p = np.clip(x * .5, -.8, .8)
    if k == 'servo': up = rng.random() < .5; put(sfx, servo(.36 if s > .35 else .30, *((210, 560) if up else (520, 250))), t, .085, p, .25); put(sfx, whoosh(.4, 300, 2600), t, .13, p, .2)
    if k == 'lock': put(sfx, clank(rng.uniform(.92, 1.08)), t, .40, p, .35); put(sfx, boom(1.1, 120, 46), t, .42, 0, .1); put(sfx, whoosh(.3, 500, 5000, .9), t - .27, .24, p)
    if k == 'wheel': i = 0 if prev is None else prev; put(sfx, clank(1.0 + .09 * i), t, .40, p, .35); put(sfx, boom(.9, 130, 52), t, .48, 0, .1); put(sfx, whoosh(.32, 300, 3000, .9), t - .29, .2, p); prev = i + 1
for t, k, x, s in ev:
    if k == 'lift': d = T['erupt'] - t; q = tm(d); put(sfx, filt(noise(len(q)), 130, 'low') * (q / d) ** 2 * 1.6, t, .5); rise = np.sin(TAU * np.cumsum(180 + 620 * (q / d) ** 2) / SR) * (q / d) ** 2; put(mus, rise, t, .05, 0, .5)
    if k == 'erupt':
        put(sfx, whoosh(1.3, 300, 6000, .97), t - 1.26, .22); put(sfx, boom(3, 110, 31), t, .85, 0, .35); put(sfx, whoosh(3.2, 180, 2600, .12), t, .42, -.3, .3); put(sfx, whoosh(2.8, 260, 4200, .2), t + .15, .30, .4, .3)
        for j in range(70): put(sfx, pitch(snaps[rng.integers(6)], rng.uniform(1.1, 1.9)), t + .02 + rng.exponential(.38), .10 * rng.uniform(.3, 1), rng.uniform(-1, 1), .3)
    if k == 'freeze': put(sfx, whoosh(.55, 200, 5000, .15, True), t - .08, .55, 0, .5); put(sfx, boom(1.8, 150, 28), t + .03, .42, 0, .4)
    if k == 'resume': put(sfx, whoosh(.95, 200, 7000, .95), t - .88, .5, 0, .3); put(sfx, boom(1.4, 110, 38), t, .6, 0, .2)
    if k == 'land':
        put(sfx, whoosh(.42, 250, 2200, .95), t - .40, .4); put(sfx, boom(3.2, 90, 29, 1.2), t, 1.0, 0, .4); put(sfx, clank(.62), t, .42, 0, .4); q = tm(.5); put(sfx, filt(noise(len(q)), [600, 5000], 'band') * np.exp(-q / .1), t + .01, .16, 0, .3)
        for j in range(26): put(sfx, pitch(snaps[rng.integers(6)], rng.uniform(.8, 1.5)), t + rng.exponential(.06), .13 * rng.uniform(.4, 1), rng.uniform(-.7, .7), .2)
        q = tm(.4); put(sfx, np.sin(TAU * (1250 + 300 * np.sin(TAU * 5 * q)) * q) * np.exp(-q / .09), t + .16, .02, .2)
    if k == 'shine':
        put(sfx, whoosh(1.6, 1800, 11000, .5), t - .1, .14, 0, .5)
        for j, f in enumerate((1046.5, 1318.5, 1568, 2093, 2637, 3136)): q = tm(1.8); put(mus, np.sin(TAU * f * q) * np.exp(-q / .5) * np.clip(q * 200, 0, 1), t + .12 + j * .17, .05, -.6 + j * .24, .8)
    if k in ('erupt', 'land'): pass

# ---- nhạc: 120 nhịp/phút, D thứ; trống và bè dây dồn dần tới lúc xe chạm đất
def saw(f, t, det=.004): return sum(2 * ((f * (1 + d) * t + p) % 1) - 1 for d, p in ((-det, 0), (0, .33), (det, .71))) / 3
def drone(notes, a, b, g, cut, fade=.8):
    t = tm(b - a); y = sum(saw(f, t) for f in notes) / len(notes); e = np.clip(t / fade, 0, 1) * np.clip((b - a - t) / fade, 0, 1); put(mus, filt(filt(y, cut, 'low'), cut, 'low') * e, a, g, -.3, .3); put(mus, filt(filt(sum(saw(f * 1.003, t) for f in notes) / len(notes), cut, 'low'), cut, 'low') * e, a, g, .3, .3)
D = 73.42; er, fr, re, ld = T['erupt'], T['freeze'], T['resume'], T['land']
drone((D, D * 1.5), 0, er + .1, .20, 260, .6)
for j, f in enumerate((587.33, 698.46, 880)): q = tm(2.2); put(mus, np.sin(TAU * f * q) * np.exp(-q / .7) * np.clip(q * 120, 0, 1), .45 + j * .5, .06, (-.5, .5, 0)[j], .9)
drone((D, D * 1.5, D * 2), er, fr, .22, 700, .1); drone((D * 4, D * 4.762, D * 6), fr, re, .10, 2600, .35)
def taiko(g=1, k=1): t = tm(.7); return (np.sin(TAU * np.cumsum(52 * k + 75 * np.exp(-t / .03)) / SR) * np.exp(-t / .16) + filt(noise(len(t)), 700, 'low') * np.exp(-t / .02) * .8) * g
roots = [(8.0, D), (10.0, D * .7937), (12.0, D * .8909), (14.0, D), (16.0, D * .7937), (18.0, D * .8909), (20.0, D * 1.0595), (22.0, D * 1.1892)]  # Dm Bb C Dm Bb C Eb F
def root(t): return [r for a, r in roots if a <= t + 1e-6][-1] if t >= 8 else D
b = 0
while b * .125 < ld - .32:
    t = b * .125; b += 1
    if t < er or fr - .01 < t < re + .2: continue
    inten = np.interp(t, [er, 6.4, 8, 16, 17, ld - .5], [.45, .6, .62, .75, .88, 1]); r = root(t); st = (b - 1) % 8; q = tm(.16)
    y = filt(saw(r * (2 if st in (3, 6) else 1), q) + .5 * saw(r * 2, q), 500 + 1700 * inten, 'low') * np.exp(-q / .06); put(mus, y, t, .20 * inten * (1.25 if st % 4 == 0 else .85), -.15 if st % 2 else .15, .1)
    if st == 0: put(mus, taiko(), t, .55 * inten, 0, .15)
    if t > 11.9 and st in (3, 6): put(mus, taiko(.7, 1.25), t, .42 * inten, .3 if st == 3 else -.3, .15)
    if t > 16.9 and st == 4: q = tm(.3); put(mus, (filt(noise(len(q)), [900, 7000], 'band') * np.exp(-q / .06) + np.sin(TAU * 190 * q) * np.exp(-q / .05)), t, .22, 0, .3)
    if t > ld - 1.85: put(mus, taiko(.5, 1.5), t, .10 + .25 * (t - ld + 1.85) / 1.5, rng.uniform(-.5, .5), .1)
for (a, r), nx in zip(roots, [x[0] for x in roots[1:]] + [ld - .3]):
    for m in (2, 2.378 if r in (D,) else 2.52, 3): put(mus, filt(saw(r * m, tm(nx - a), .006), 1500, 'low') * np.clip(tm(nx - a) * 6, 0, 1) * np.clip((nx - a - tm(nx - a)) * 8, 0, 1), a, .055 * (1 + (a - 8) / 14), (-.5, 0, .5)[int(m > 2) + int(m >= 3)], .25)
q = tm(2.2); put(mus, filt(noise(len(q)), 3000, 'high') * (q / 2.2) ** 3, ld - .3 - 2.2, .13, 0, .3)
drone((D * 1.1892 * 1, D * 1.7818, D * 2.378, D * 3), ld, fin + 1.2, .20, 1300, .05); 
imp = noise(int(2.4 * SR)) * np.exp(-tm(2.4) / .42); imp2 = noise(int(2.4 * SR)) * np.exp(-tm(2.4) / .42); imp, imp2 = (filt(x, [180, 6500], 'band') for x in (imp, imp2)); rev = np.stack([fftconvolve(wet[:, 0], imp)[:N], fftconvolve(wet[:, 1], imp2)[:N]], 1); rev *= .085 / np.sqrt((imp ** 2).sum()) * 9
mix = sfx + mus * .95 + rev
i = int(fin * SR); f = int(.7 * SR); c = cin.copy(); c[:f] *= np.linspace(0, 1, f); d = int(.011 * SR); r = np.concatenate([np.zeros(d), c[:-d]]) # giãn nhẹ hai kênh
mix[i:, 0] += c * 1.05; mix[i:, 1] += (c * .75 + r * .35) * 1.0
mix = np.tanh(mix * 1.15) / np.tanh(1.15); mix *= .93 / np.abs(mix).max(); mix[-int(.05 * SR):] *= np.linspace(1, 0, int(.05 * SR))[:, None]
with wave.open(sys.argv[2], 'wb') as w: w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR); w.writeframes((mix * 32767).astype('<i2').tobytes())
for a in range(0, int(N / SR), 2): x = mix[a * SR:(a + 2) * SR]; print(a, 'rms %.1f dB, dinh %.2f' % (20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9), np.abs(x).max()))
