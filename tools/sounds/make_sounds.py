#!/usr/bin/env python3
"""
Praedra battle sounds, made in code (screen step 4). Every sound in godot/audio/battle/ is synthesised here from sine waves,
noise and filters: no recordings, no samples, no third-party material, so there is nothing to license (see SOUND-SOURCES.md).

    python3 tools/sounds/make_sounds.py            # writes godot/audio/battle/*.ogg (needs numpy and ffmpeg with libvorbis)
    python3 tools/sounds/make_sounds.py --wav DIR  # also keeps the .wav files in DIR, for listening

The same script always writes the same sounds (fixed seeds). Change a recipe, re-run, listen, commit.
"""
import os, subprocess, sys, tempfile, wave
import numpy as np

SR = 48000
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "godot", "audio", "battle")

# ------------------------------------------------------------------ building blocks

def t(dur):
    return np.arange(int(dur * SR)) / SR

def rng(seed):
    return np.random.default_rng(seed)

def noise(dur, seed):
    return rng(seed).uniform(-1, 1, int(dur * SR))

def env(n, attack, decay, hold=0.0, curve=1.0):
    """Attack (s), hold (s), then exponential decay with time constant 'decay' (s)."""
    x = np.arange(n) / SR
    a = np.clip(x / max(attack, 1e-4), 0, 1)
    d = np.where(x < attack + hold, 1.0, np.exp(-(x - attack - hold) / decay))
    return (a * d) ** curve

def sweep(f0, f1, dur, shape=1.0, phase=0.0):
    """A sine whose frequency glides from f0 to f1 (shape > 1 bends the glide toward the end)."""
    x = t(dur) / dur
    f = f0 + (f1 - f0) * x ** shape
    return np.sin(2 * np.pi * np.cumsum(f) / SR + phase)

def band(sig, lo, hi, soft=0.25):
    """Band-pass by FFT with soft edges (lo/hi in Hz; lo 0 = low-pass, hi None = high-pass)."""
    n = len(sig)
    spec = np.fft.rfft(sig)
    f = np.fft.rfftfreq(n, 1 / SR)
    g = np.ones_like(f)
    if lo > 0:
        g *= 1 / (1 + (lo / np.maximum(f, 1)) ** (2 / soft))
    if hi:
        g *= 1 / (1 + (f / hi) ** (2 / soft))
    return np.fft.irfft(spec * g, n)

def sweep_band(sig, f0, f1, width=0.5, steps=48):
    """A band-pass whose centre glides from f0 to f1 over the sound (done in overlapping slices)."""
    n = len(sig); out = np.zeros(n); win = np.zeros(n)
    hop = n // steps; size = hop * 2
    for i in range(steps + 1):
        s = i * hop; e = min(n, s + size)
        if e - s < 64: break
        c = f0 * (f1 / f0) ** (i / steps)
        w = np.hanning(e - s)
        out[s:e] += band(sig[s:e], c * (1 - width), c * (1 + width)) * w
        win[s:e] += w
    return out / np.maximum(win, 1e-3)

def modes(dur, freqs, decays, amps, seed=0):
    """Struck metal: a few decaying sine partials (modal synthesis)."""
    x = t(dur); r = rng(seed); s = np.zeros_like(x)
    for f, d, a in zip(freqs, decays, amps):
        s += a * np.sin(2 * np.pi * f * x + r.uniform(0, 6.28)) * np.exp(-x / d)
    return s

def pad(sig, dur):
    n = int(dur * SR)
    return np.concatenate([sig, np.zeros(max(0, n - len(sig)))])[:n] if n > len(sig) else sig

def mix(*parts):
    n = max(len(p) for p in parts)
    out = np.zeros(n)
    for p in parts: out[:len(p)] += p
    return out

def soft_clip(sig, drive=1.0):
    return np.tanh(sig * drive) / np.tanh(drive)

def finish(sig, peak=0.89, fade=0.01):
    sig = sig - np.mean(sig)
    m = np.max(np.abs(sig)) or 1
    sig = sig / m * peak
    k = int(fade * SR)
    if k > 0 and len(sig) > 2 * k: sig[-k:] *= np.linspace(1, 0, k)
    k0 = int(0.002 * SR)
    sig[:k0] *= np.linspace(0, 1, k0)
    return sig

# ------------------------------------------------------------------ the sounds (name -> recipe). Weapon names follow WeaponKind.

def laser(seed):
    r = rng(seed); f0 = r.uniform(1700, 2100); f1 = r.uniform(320, 420); d = 0.22
    s = sweep(f0, f1, d, 0.6) + 0.35 * np.sign(sweep(f0 / 2, f1 / 2, d, 0.6)) * 0.4
    s += 0.15 * band(noise(d, seed), 2000, 8000)
    return finish(s * env(len(s), 0.002, 0.06), 0.8)

def heavy(seed):
    r = rng(seed); d = 0.75
    body = sweep(r.uniform(200, 240), 55, d, 0.5) * env(int(d * SR), 0.003, 0.18)
    zap = sweep(r.uniform(900, 1100), 160, 0.3, 0.5) * env(int(0.3 * SR), 0.002, 0.07) * 0.6
    crack = band(noise(0.08, seed), 1500, 9000) * env(int(0.08 * SR), 0.0005, 0.015) * 0.9
    thump = band(noise(d, seed + 1), 30, 300) * env(int(d * SR), 0.004, 0.2) * 0.8
    return finish(soft_clip(mix(body, zap, crack, thump), 1.6))

def ion(seed):
    d = 0.45; x = t(d)
    mod = np.sin(2 * np.pi * 70 * x) * 9
    car = np.sin(2 * np.pi * np.cumsum(520 + 180 * (1 - x / d)) / SR + mod)
    buzz = np.sign(np.sin(2 * np.pi * 140 * x)) * 0.25
    trem = 0.6 + 0.4 * np.sin(2 * np.pi * 28 * x)
    s = (car + buzz) * trem + 0.3 * band(noise(d, seed), 3000, 10000) * np.exp(-x / 0.05)
    return finish(band(s, 120, 7000) * env(len(x), 0.004, 0.14))

def torpedo(seed):
    d = 0.9
    whoosh = sweep_band(noise(d, seed), 300, 2200, 0.45) * env(int(d * SR), 0.05, 0.3, 0.1)
    thump = sweep(120, 45, 0.25) * env(int(0.25 * SR), 0.002, 0.06)
    hiss = band(noise(d, seed + 5), 4000, 12000) * env(int(d * SR), 0.02, 0.25) * 0.2
    return finish(mix(whoosh, thump * 0.9, hiss))

def hit_shield(seed):
    d = 0.6; x = t(d); r = rng(seed)
    parts = [1180, 1770, 2410, 3150, 4020]
    s = sum(np.sin(2 * np.pi * f * r.uniform(0.97, 1.03) * x + r.uniform(0, 6)) / (i + 1) for i, f in enumerate(parts))
    s *= 0.55 + 0.45 * np.sin(2 * np.pi * 34 * x)          # shimmer
    sizzle = band(noise(d, seed), 2500, 11000) * np.exp(-x / 0.08) * 0.7
    return finish((s * np.exp(-x / 0.16) + sizzle) * env(len(x), 0.003, 1.0))

def hit_hull(seed):
    d = 0.7; r = rng(seed)
    thud = sweep(r.uniform(110, 140), 50, d, 0.4) * env(int(d * SR), 0.002, 0.09)
    crunch = band(noise(d, seed), 300, 3000) * env(int(d * SR), 0.001, 0.05) * 0.9
    metal = modes(d, [r.uniform(320, 360), r.uniform(510, 560), r.uniform(790, 860), r.uniform(1240, 1330)], [0.25, 0.18, 0.12, 0.08], [0.5, 0.4, 0.3, 0.2], seed)
    return finish(soft_clip(mix(thud, crunch, metal * 0.7), 1.4))

def explosion(seed, size):
    r = rng(seed)
    d = {"small": 1.6, "large": 4.2}[size]
    n = int(d * SR); x = t(d)
    # rumble: noise whose low-pass closes as the blast dies (slices)
    raw = noise(d, seed)
    rumble = np.zeros(n); win = np.zeros(n); steps = 40; hop = n // steps
    for i in range(steps + 1):
        s = i * hop; e = min(n, s + hop * 2)
        if e - s < 64: break
        cut = 3500 * (0.08 ** (i / steps)) + 120
        w = np.hanning(e - s); rumble[s:e] += band(raw[s:e], 20, cut) * w; win[s:e] += w
    rumble /= np.maximum(win, 1e-3)
    rumble *= env(n, 0.004, d * (0.22 if size == "small" else 0.3))
    sub = sweep(70, 28, d, 0.4) * env(n, 0.003, d * 0.18) * 1.2
    crack = band(noise(0.12, seed + 1), 800, 10000) * env(int(0.12 * SR), 0.0005, 0.025)
    layers = [rumble * 1.3, sub, crack * 1.1]
    if size == "large":
        # secondary blasts and falling debris
        for k in range(7):
            at = r.uniform(0.25, d * 0.6); dd = r.uniform(0.3, 0.9)
            b = band(noise(dd, seed + 10 + k), 60, r.uniform(900, 2500)) * env(int(dd * SR), 0.003, dd * 0.25) * r.uniform(0.3, 0.7)
            layers.append(np.concatenate([np.zeros(int(at * SR)), b]))
        crackle = (r.uniform(0, 1, n) > 0.9985) * r.uniform(-1, 1, n)
        layers.append(band(crackle, 1500, 9000) * np.exp(-x / (d * 0.35)) * 6)
    return finish(soft_clip(mix(*layers), 1.8), 0.95, 0.2)

def engine_loop():
    """4 s seamless loop: every partial makes a whole number of cycles in the loop, the noise bed is cross-faded."""
    d = 4.0; x = t(d); n = len(x)
    s = np.zeros(n)
    for f, a in [(55.0, 1.0), (55.25, 0.8), (110.0, 0.45), (110.5, 0.35), (165.0, 0.2), (220.25, 0.12)]:
        s += a * np.sin(2 * np.pi * f * x)
    s *= 0.85 + 0.15 * np.sin(2 * np.pi * 0.5 * x)
    bed = band(noise(d + 1, 7), 40, 500)
    k = SR // 2
    loopbed = bed[:n].copy()
    loopbed[:k] = bed[:k] * np.linspace(0, 1, k) + bed[n:n + k] * np.linspace(1, 0, k)
    out = s * 0.5 + loopbed * 0.9
    out = out - out.mean()
    return out / np.max(np.abs(out)) * 0.7

def fighter_pass(seed):
    d = 1.6; x = t(d); n = len(x)
    centre = d * 0.45
    amp = np.exp(-((x - centre) / 0.32) ** 2)
    whoosh = sweep_band(noise(d, seed), 3200, 500, 0.5) * amp
    tone = sweep(620, 330, d, 1.0) * amp * 0.35
    return finish(whoosh + tone, 0.85, 0.05)

def jump_out(seed):
    d = 1.3; x = t(d)
    rise = sweep(80, 1600, d * 0.7, 2.2) * env(int(d * 0.7 * SR), 0.2, 0.5, 0.25)
    shimmer = band(noise(d, seed), 3000, 12000) * np.exp(-((x - d * 0.68) / 0.12) ** 2)
    pop = np.concatenate([np.zeros(int(d * 0.66 * SR)), sweep(1400, 200, 0.4) * env(int(0.4 * SR), 0.002, 0.08)])
    return finish(mix(rise * 0.7, shimmer * 0.8, pop * 0.8), 0.85, 0.1)

def blip(freqs, dur, shape="sine", gap=0.0):
    out = []
    for f in freqs:
        x = t(dur)
        w = np.sin(2 * np.pi * f * x)
        if shape == "square": w = soft_clip(w * 4, 1.0) * 0.7
        out.append(w * env(len(x), 0.002, dur * 0.35))
        if gap: out.append(np.zeros(int(gap * SR)))
    return finish(np.concatenate(out), 0.5)

def alarm_ship_lost():
    notes = [(587.3, 0.22), (493.9, 0.22), (392.0, 0.5)]
    out = []
    for f, d in notes:
        x = t(d)
        w = np.sin(2 * np.pi * f * x) + 0.3 * np.sin(2 * np.pi * 2 * f * x) + 0.15 * np.sin(2 * np.pi * 3 * f * x)
        out.append(w * env(len(x), 0.01, d * 0.5))
    return finish(np.concatenate(out), 0.6, 0.05)

def alarm_closing():
    out = []
    for i in range(3):
        x = t(0.18)
        w = np.sign(np.sin(2 * np.pi * (520 + 40 * i) * x)) * 0.4 + np.sin(2 * np.pi * (1040 + 80 * i) * x) * 0.5
        out.append(band(w, 200, 4000) * env(len(x), 0.004, 0.08, 0.06)); out.append(np.zeros(int(0.07 * SR)))
    return finish(np.concatenate(out), 0.55)

def alarm_interdiction():
    d = 1.4; x = t(d)
    f = 240 + 90 * np.sin(2 * np.pi * 2.2 * x)
    w = np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.35 * np.sin(2 * np.pi * np.cumsum(2 * f) / SR)
    return finish(w * env(len(x), 0.05, 0.6, 0.5), 0.6, 0.1)

def sighted():
    x = t(0.5)
    w = np.sin(2 * np.pi * 1318.5 * x) * np.exp(-x / 0.12) + 0.5 * np.sin(2 * np.pi * 1975.5 * x) * np.exp(-x / 0.08)
    return finish(w, 0.45, 0.05)

SOUNDS = {
    # guns per weapon type (WeaponKind), two takes each so a salvo is not one sound repeated
    "gun-laser-1": lambda: laser(11), "gun-laser-2": lambda: laser(12),
    "gun-heavy-1": lambda: heavy(21), "gun-heavy-2": lambda: heavy(22),
    "gun-ion-1": lambda: ion(31), "gun-ion-2": lambda: ion(32),
    "gun-torpedo-1": lambda: torpedo(41), "gun-torpedo-2": lambda: torpedo(42),
    # hits
    "hit-shield-1": lambda: hit_shield(51), "hit-shield-2": lambda: hit_shield(52),
    "hit-hull-1": lambda: hit_hull(61), "hit-hull-2": lambda: hit_hull(62),
    # explosions, engines, fighters, jump
    "explosion-small": lambda: explosion(71, "small"), "explosion-large": lambda: explosion(72, "large"),
    "engine-loop": engine_loop,
    "fighter-pass-1": lambda: fighter_pass(81), "fighter-pass-2": lambda: fighter_pass(82),
    "jump-out": lambda: jump_out(91),
    # order confirmations
    "ui-select": lambda: blip([1400], 0.05),
    "ui-move": lambda: blip([660, 990], 0.07),
    "ui-attack": lambda: blip([880, 587], 0.08, "square"),
    "ui-refused": lambda: blip([180, 180], 0.09, "square", 0.04),
    # alarms
    "alarm-ship-lost": alarm_ship_lost,
    "alarm-closing": alarm_closing,
    "alarm-interdiction": alarm_interdiction,
    "alarm-sighted": sighted,
}

def write_wav(path, sig):
    data = (np.clip(sig, -1, 1) * 32767).astype("<i2").tobytes()
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(data)

def main():
    keep = sys.argv[sys.argv.index("--wav") + 1] if "--wav" in sys.argv else None
    os.makedirs(OUT, exist_ok=True)
    if keep: os.makedirs(keep, exist_ok=True)
    with tempfile.TemporaryDirectory() as tmp:
        for name, make in SOUNDS.items():
            sig = make()
            wav = os.path.join(keep or tmp, name + ".wav")
            write_wav(wav, sig)
            ogg = os.path.join(OUT, name + ".ogg")
            # -map_metadata -1 and -fflags +bitexact: no encoder tags or dates, so re-runs give the same bytes
            subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-i", wav, "-c:a", "libvorbis", "-q:a", "5",
                            "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:a", "+bitexact", ogg], check=True)
            print(f"{name:22s} {len(sig) / SR:5.2f} s  {os.path.getsize(ogg):7d} bytes")

if __name__ == "__main__":
    main()
