# The game's own copy of a sound Paul gave: cut at the end with a soft fade, nothing else changed. Its first sample stays as it is: a rise of a thousandth of a second took 9 dB from the peak of the knock and 25 dB from what it has above 1 kHz, the part a small loudspeaker plays. python -I cut.py IN.wav OUT.wav SECONDS
import sys, numpy as np, soundfile as sf
src, out, end = sys.argv[1], sys.argv[2], float(sys.argv[3])
x, r = sf.read(src, dtype='float64'); n = int(end * r); x = x[:n].copy()
down = int(0.060 * r); x[-down:] *= (0.5 + 0.5 * np.cos(np.pi * np.arange(1, down + 1) / down))[:, None]
sf.write(out, x, r, subtype='PCM_16'); kept = sf.read(out, dtype='int16')[0][:n - down]; assert (kept == sf.read(src, dtype='int16')[0][:n - down]).all(), 'before the fade it is no longer the sound Paul gave'
