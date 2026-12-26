# The game's own copy of a sound Paul gave: cut at the end with a soft fade, at most a thousandth of a second of rise, nothing else changed. python -I cut_paul.py IN.wav OUT.wav SECONDS
import sys, numpy as np, soundfile as sf
src, out, end = sys.argv[1], sys.argv[2], float(sys.argv[3])
x, r = sf.read(src, dtype='float64'); n = int(end * r); x = x[:n].copy()
up = int(0.001 * r); x[:up] *= (0.5 - 0.5 * np.cos(np.pi * np.arange(up) / up))[:, None]
down = int(0.060 * r); x[-down:] *= (0.5 + 0.5 * np.cos(np.pi * np.arange(1, down + 1) / down))[:, None]
sf.write(out, x, r, subtype='PCM_16')
