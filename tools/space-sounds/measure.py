# Lays the table of `--space-trial sound table=T.csv` over the sound of its film (order 131, point 9). Nobody here can hear, so it measures. python -I measure.py FILM.avi T.csv [PICTURE.png]
# It prints: loudness (ITU-R BS.1770, as ffmpeg measures it), highest peak, clipped samples, clicks, how far each shot is from its place in the table, how deep the sound dips between the shots, left against right.
import csv, subprocess, sys, tempfile, os, re
import numpy as np, soundfile as sf
from scipy.signal import butter, sosfilt, sosfiltfilt
film, table = sys.argv[1:3]; wav = os.path.join(tempfile.mkdtemp(), 'mix.wav'); subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', film, '-vn', '-c:a', 'pcm_f32le', wav], check=True)
x, r = sf.read(wav, dtype='float64'); db = lambda v: 20 * np.log10(max(v, 1e-9)); mono = x.mean(1)
rows = [q for q in csv.DictReader(open(table))]; plays = [q for q in rows if q['how'] == 'plays']; at = np.array([float(q['seconds']) for q in plays])
print(f"{len(x) / r:.1f} s, {r} Hz; {len(plays)} sounds, {sum(q['how'] == 'lifts' for q in rows)} lifted, {sum(q['how'] == 'dropped' for q in rows)} dropped; first at {at[0]:.2f}, last at {at[-1]:.2f}")
def said(a, b, what):
    out = subprocess.run(['ffmpeg', '-hide_banner', '-nostats', '-ss', str(a), '-t', str(b - a), '-i', wav, '-af', 'ebur128=peak=true:framelog=verbose', '-f', 'null', '-'], capture_output=True, text=True).stderr[-900:]
    print(f"{what}: {re.search(r'I: +(-?[0-9.]+|-inf)', out)[1]} LUFS, true peak {re.search(r'Peak: +(-?[0-9.]+|-inf)', out)[1]} dB")
a, b = at[0], at[-1] + 0.6; said(a, b, 'the whole of it')
def weighted(s): # the K curve of BS.1770 for 48 kHz, near enough at 44.1 for a sound this deep: 38 Hz high pass, 4 dB shelf far above it
    return sosfilt(butter(2, 38.1, 'high', fs=r, output='sos'), s, axis=0)
w = weighted(x); half = int(0.5 * r); power = np.cumsum(np.concatenate([[0], (w ** 2).sum(1)])); loud = lambda t, n: -0.691 + 10 * np.log10(max((power[min(int(t * r) + n, len(x))] - power[int(t * r)]) / n, 1e-12))
many = [((at >= t) & (at < t + 1)).sum() for t in np.arange(a, b, 0.25)]; t = a + 0.25 * int(np.argmax(many)); print(f"busiest second, {max(many)} sounds from {t:.2f} s: {loud(t, r):.1f} LUFS")
long = [loud(t, 10 * r) for t in np.arange(a, max(a + 0.1, b - 10), 0.5)]; print(f"loudest ten seconds: {max(long):.1f} LUFS")
alone = [i for i in range(len(at)) if (i == 0 or at[i] - at[i - 1] > 1.2) and (i + 1 == len(at) or at[i + 1] - at[i] > 0.7)]
for i in alone[:12]: print(f"  alone at {at[i]:.2f} s, ship {plays[i]['ship']}, {plays[i]['loud']} dB, pitch {plays[i]['pitch']}, side {plays[i]['pan']}: loudest half second {max(loud(at[i] + d, half) for d in np.arange(-0.05, 0.1, 0.01)):.1f} LUFS, peak {db(abs(x[int(at[i] * r):int((at[i] + 0.7) * r)]).max()):.1f} dB")
print(f"highest sample {db(abs(x).max()):.2f} dB, clipped {int((abs(x) >= 0.999).sum())}")
# a click has energy where Paul's file has none: above 2 kHz. Beginnings of shots have some (the knock); anything elsewhere is a fault
hi = sosfiltfilt(butter(4, 2000, 'high', fs=r, output='sos'), mono); win = int(0.002 * r); e = np.sqrt(np.convolve(hi ** 2, np.ones(win) / win, 'same')); starts = np.zeros(len(x), bool)
for t in at: starts[max(0, int((t - 0.004) * r)):int((t + 0.055) * r)] = True
print(f"above 2 kHz: {db(e[starts].max()):.1f} dB at the beginnings of shots, {db(e[~starts].max()):.1f} dB elsewhere, at {np.argmax(np.where(starts, 0, e)) / r:.2f} s")
# where each shot really begins: the first moment the knock stands out
off = []
for t in at:
    i = int((t - 0.004) * r); s = e[i:int((t + 0.045) * r)]; before = e[max(0, i - 2000):i].max() if i > 0 else 0
    k = np.argmax(s > max(0.25 * s.max(), 3 * before)); off.append((i + k + win / 2) / r - t)
off = np.array(off) * 1000; print(f"sound against table: {np.median(off):.1f} ms in the middle, from {off.min():.1f} to {off.max():.1f} ms (one picture is 16.7 ms)")
env = np.sqrt(np.convolve(sosfiltfilt(butter(4, [30, 300], 'band', fs=r, output='sos'), mono) ** 2, np.ones(int(.05 * r)) / int(.05 * r), 'same')); seg = 20 * np.log10(env[int(a * r):int(b * r):441] + 1e-6); print(f"thunder or hum: the level is at {np.percentile(seg, 90):.0f} dB one tenth of the time and below {np.percentile(seg, 10):.0f} dB another tenth; {100 * (seg < seg.max() - 20).mean():.0f} of 100 parts are 20 dB under the loudest")
l, q = [np.sqrt((x[int(a * r):int(b * r), c] ** 2).mean()) for c in (0, 1)]; print(f"left {db(l):.1f} dB, right {db(q):.1f} dB")
if len(sys.argv) > 3:
    import matplotlib; matplotlib.use('Agg'); import matplotlib.pyplot as plt
    f, ax = plt.subplots(2, 1, figsize=(18, 7)); m = min(b, a + 20)
    for k, (u, v) in enumerate([(a, m), (at[min(8, len(at) - 1)] - 0.2, at[min(8, len(at) - 1)] + 2)]):
        n = slice(max(0, int(u * r)), int(v * r)); ax[k].plot(np.arange(n.start, n.start + len(x[n])) / r, x[n], lw=.5); [ax[k].axvline(t, color='r', lw=.6) for t in at if u <= t <= v]; ax[k].set_xlabel('seconds of the film; red: the table')
    f.tight_layout(); f.savefig(sys.argv[3], dpi=70)
