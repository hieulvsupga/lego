"""Sinh âm thanh vào Assets/Resources/Audio. Có bản thu thật thì chép đè file cùng tên, không cần sửa code."""
import numpy as np, os, sys, wave
from scipy.signal import butter, sosfilt
SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Assets', 'Resources', 'Audio')
rng = np.random.default_rng(7)

def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], 'band', fs=SR, output='sos'), x)
def save(name, x, peak):
    x = x / np.abs(x).max() * peak; n = min(len(x), 300)
    if name != 'calm': x[-n:] *= np.linspace(1, 0, n)
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x * 32767).astype('<i2').tobytes())
def room(x, g=.2):
    y = x.copy()
    for d, a in ((.0047, 1), (.0083, .75), (.0131, .55), (.0197, .35), (.0281, .22)):
        k = int(d * SR); y[k:] += band(x, 250, 5000)[:-k] * a * g
    return y

# Cộng hưởng của gạch ABS rỗng: tần số lệch hoà âm, tắt rất nhanh (nhựa cản mạnh).
MODES = [(1180, .008, .5), (1730, .007, .75), (2480, .006, 1), (3350, .005, 1), (4420, .004, .85), (5900, .003, .65), (7800, .002, .45)]
def hit(n, at, amp, scale, bright=1, body=1):
    t = np.arange(n) / SR - at; on = t >= 0; tt = np.where(on, t, 0); y = np.zeros(n)
    for f, d, a in MODES:
        f *= scale * rng.uniform(.96, 1.04); y += a * rng.uniform(.75, 1.2) * np.sin(2 * np.pi * f * tt + rng.uniform(0, .6)) * np.exp(-tt / d)
    y += 3.4 * bright * band(rng.standard_normal(n), 2200, 11000) * np.exp(-tt / .0011)          # va chạm
    y += body * (.55 * np.sin(2 * np.pi * 390 * scale * tt) * np.exp(-tt / .013) + .35 * np.sin(2 * np.pi * 205 * tt) * np.exp(-tt / .02))  # thân + mặt bàn
    return y * on * amp

def snap(scale):
    n = int(.2 * SR); t = np.arange(n) / SR; main = .014
    y = hit(n, .001, .22, scale * 1.25, 1, .1)                                                  # núm chạm miệng lỗ
    y += band(rng.standard_normal(n), 1800, 6500) * np.clip((t - .002) / (main - .002), 0, 1) ** 2 * (t < main) * .35  # nhựa miết vào nhau
    y += hit(n, main, 1, scale) + hit(n, main + rng.uniform(.004, .007), .38, scale * 1.12, .8, .3)   # vào khớp + nảy
    return np.tanh(room(y) * .55)

def bell(n, at, f, amp, decay):
    t = np.arange(n) / SR - at; tt = np.clip(t, 0, None); a = np.clip(tt * 350, 0, 1)
    return a * amp * (np.sin(2*np.pi*f*tt) * np.exp(-tt/decay) + .28*np.sin(2*np.pi*f*3.93*tt) * np.exp(-tt/(decay*.22)) + .16*np.sin(2*np.pi*f*2*tt) * np.exp(-tt/(decay*.5)))

def soft(n, at, f, amp, attack, decay):
    t = np.arange(n) / SR - at; tt = np.clip(t, 0, None); a = 1 - np.exp(-tt / attack)
    return a * amp * np.exp(-tt / decay) * (np.sin(2*np.pi*f*tt) + .5*np.sin(2*np.pi*f*1.003*tt + 1) + .12*np.sin(2*np.pi*f*2*tt))

os.makedirs(OUT, exist_ok=True)
for i in range(6): save(f'snap_{i}', snap([.94, 1, 1.05, .97, 1.08, 1.02][i]), .92)
n = int(.09 * SR); save('pick', room(hit(n, .001, .5, 1.45, .7, .1) + hit(n, .016, .3, 1.6, .6, .05)), .4)      # nhặt gạch: lách cách nhẹ
n = int(.07 * SR); save('hover', hit(n, .001, .5, 1.7, .4, 0), .25)
n = int(.7 * SR); save('note', bell(n, 0, 523.25, 1, .16), .5)
n = int(1.3 * SR); save('step', sum(soft(n, i * .13, f, .6, .02, .4) for i, f in enumerate((523.25, 783.99))), .5)
n = int(2.6 * SR); save('win', sum(bell(n, a, f, g, .5) for a, f, g in ((0, 523.25, .8), (.1, 659.25, .8), (.2, 783.99, .8), (.3, 1046.5, .9), (.48, 1318.5, .9), (.48, 783.99, .5), (.48, 1046.5, .5), (.66, 1568, .7))), .7)

# ---------------------------------------------------------------- thư giãn
def polish():
    """Cụm bóng loáng lên: tiếng khăn lướt rất khẽ + hợp âm thuỷ tinh dâng chậm."""
    n = int(5 * SR); t = np.arange(n) / SR; x = rng.standard_normal(n)
    hush = sum(band(x, lo, lo * 1.7) * np.exp(-((t - c) / .55) ** 2) for lo, c in ((1800, .7), (2800, 1.3), (4300, 1.9), (6200, 2.5)))
    y = hush * .10
    for k, f in enumerate((261.63, 392, 493.88, 587.33, 783.99)): y += soft(n, .15 + k * .22, f, .20, .35, 1.5)
    for k in range(9): y += bell(n, .9 + k * .24 + rng.uniform(-.05, .05), [1567.98, 1975.53, 2349.32, 3135.96][rng.integers(4)], .045, .35)
    return y

def calm():
    """Nền êm lặp kín 32 giây: mọi tần số là bội của 1/32 Hz nên nối vòng không vấp."""
    n = 32 * SR; t = np.arange(n) / SR; y = np.zeros(n); q = lambda f: round(f * 32) / 32
    chords = [(130.81, 196, 246.94, 329.63), (110, 164.81, 246.94, 261.63), (87.31, 174.61, 220, 329.63), (98, 146.83, 220, 293.66)]
    for c, ch in enumerate(chords):
        d = (t - (c * 8 + 4) + 16) % 32 - 16; env = np.cos(np.clip(d / 8, -1, 1) * np.pi / 2) ** 2
        for k, f in enumerate(ch):
            for det in (0, 3): y += env * .25 / (1 + k * .25) * np.sin(2*np.pi*(q(f) + det/32)*t + k) * (.8 + .2*np.sin(2*np.pi*(k + 2)/32*t))
    return y

# ---------------------------------------------------------------- cảnh cuối: khớp mốc thời gian với Cinematic.cs
LEN, START, LAMP, REV1, REV2, GO, PASS = 19.5, 1.7, 2.1, 4.7, 5.8, 8.3, 15.2
def cinema():
    n = int(LEN * SR); t = np.arange(n) / SR
    kt = [0, START, START+.25, START+1, REV1, REV1+.35, REV1+.95, REV2, REV2+.4, REV2+1.2, GO-.35, GO, GO+1.7, GO+1.9, GO+3.9, GO+4.15, PASS, PASS+1.4, PASS+1.7, LEN]
    kr = [300, 300, 2300, 850, 850, 4300, 1100, 1000, 5200, 1000, 3300, 3700, 5900, 3900, 5700, 3900, 5000, 5400, 4000, 4700]
    rpm = np.interp(t, kt, kr); k = int(.09 * SR); rpm = np.convolve(np.pad(rpm, k, 'edge'), np.ones(k) / k, 'same')[k:-k]
    load = np.interp(t, [0, START, START+.15, START+.8, REV1, REV1+.1, REV1+.4, REV1+.6, REV2, REV2+.1, REV2+.45, REV2+.7, GO-.4, GO, GO+1.65, GO+1.75, GO+1.95, GO+3.85, GO+3.95, GO+4.2, LEN], [0, 0, .9, .3, .3, 1, 1, .3, .3, 1, 1, .3, .7, 1, 1, .35, 1, 1, .35, .95, .8])
    speed = 22 * (1 - np.exp(-np.clip(t - GO, 0, None) / 2.2)); z = np.cumsum(speed) / SR; zp = z[int(PASS * SR)]
    dist = np.sqrt((z - zp) ** 2 + 2.9 ** 2); side = t > 13.6; vr = np.where(side, speed * (z - zp) / dist, 0)
    phase = np.cumsum(rpm / 60 * 4 * (1 / (1 + vr / 150))) / SR + .04 * np.convolve(rng.standard_normal(n), np.ones(900) / 30, 'same')
    cyl = np.array([1, .78, 1.12, .7, .95, 1.18, .74, 1.02])[np.floor(phase).astype(int) % 8]; fr = phase % 1
    pulse = cyl * (np.exp(-fr * 5) - .6 * np.exp(-fr * 1.6)); pulse -= pulse.mean()
    breath = band(rng.standard_normal(n), 120, 1800) * np.exp(-fr * 4) * .5
    ex = pulse + breath * load
    low = band(ex, 45, 140) * 1.5 + band(ex, 130, 330) * 1.0; high = band(ex, 330, 1300) * .8 + band(ex, 1300, 3500) * .3
    eng = np.tanh((low + high * (.25 + .75 * load) * np.clip(rpm / 4500, .25, 1.1)) * 1.7)
    k = int(.12 * SR); lv = np.sqrt(np.convolve(eng ** 2, np.ones(k) / k, 'same')) + .02; g = np.convolve(np.pad(.17 + .83 * load ** 1.6, 1500, 'edge'), np.ones(3000) / 3000, 'same')[1500:-1500]
    eng = eng / lv * .30 * g                                                                        # cân độ to theo chân ga: nổ chậm khẽ, rú ga dày
    near = np.where(side, np.clip(3.4 / dist, 0, 1) ** .75, 1); near = np.convolve(np.pad(near, 2000, 'edge'), np.ones(2000) / 2000, 'same')[2000:-2000]
    y = eng * near * np.clip((t - START) * 12, 0, 1)
    c = (t > .9) & (t < START + .08); u = t - .9                                                    # đề máy
    y += c * (.5 + .5 * np.sin(2*np.pi*7.5*u)) * (band(rng.standard_normal(n), 300, 1500) * .22 + .10 * np.sign(np.sin(2*np.pi*95*u)) * np.sin(2*np.pi*410*u)) * np.clip(u * 20, 0, 1)
    k = int(.2 * SR); a = int(LAMP * SR); y[a:a+k] += hit(k, .001, .10, 1.2, 1, .4)                   # công tắc đèn
    y += band(rng.standard_normal(n), 700, 1500) * np.exp(-((t - GO - .35) / .35) ** 2) * .13        # lốp miết đường, rất khẽ
    y += band(rng.standard_normal(n), 200, 2600) * np.exp(-((t - PASS - .05) / .28) ** 2) * .22 + band(rng.standard_normal(n), 150, 900) * np.clip(speed / 22, 0, 1) * .10 * near  # gió
    pad = np.zeros(n)
    for at, ch in ((0, (73.42, 146.83, 220, 261.63)), (4.2, (87.31, 174.61, 261.63, 329.63)), (8.3, (98, 196, 293.66, 392)), (13.6, (65.41, 196, 329.63, 493.88)), (16.2, (87.31, 261.63, 440, 659.25))):
        e = np.clip((t - at) / 1.6, 0, 1) * np.clip((at + 6 - t) / 2.2, 0, 1)
        for f in ch: pad += e * (np.sin(2*np.pi*f*t) + .6 * np.sin(2*np.pi*f*1.004*t)) * (.028 if at < 13 else .06)
    for i, f in enumerate((523.25, 783.99, 1046.5, 1318.5)): pad += bell(n, 16.6 + i * .16, f, .16, .9)
    return np.tanh((y + pad) * 1.05) * np.clip((LEN - t) / 1.2, 0, 1)

save('polish', polish(), .42); save('calm', calm(), .5); save('cinema', cinema(), .85)
if '--check' in sys.argv:
    for i in range(6):
        w = wave.open(os.path.join(OUT, f'snap_{i}.wav')); x = np.frombuffer(w.readframes(9**9), '<i2') / 32768; e = np.convolve(x**2, np.ones(44)/44, 'same'); s = np.abs(np.fft.rfft(x))**2; f = np.fft.rfftfreq(len(x), 1/SR)
        print(i, 'dinh %.1f ms' % (e.argmax()/SR*1e3), 'tat -30dB sau %.0f ms' % ((np.nonzero(e > e.max()*1e-3)[0][-1] - e.argmax())/SR*1e3), 'trong tam pho %.0f Hz' % ((s*f).sum()/s.sum()), 'nang luong <600Hz %.0f%%' % (s[f < 600].sum()/s.sum()*100))
