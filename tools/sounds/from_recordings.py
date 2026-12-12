#!/usr/bin/env python3
"""
Praedra battle sounds from CC0 recordings (screen step 4, second try: Paul rejected the made-in-code set on 2026-12-12).

Every source is public domain (CC0 1.0) from opengameart.org, made by Kenney (www.kenney.nl); the Admiral allowed CC0 from opengameart only.
Download the three packs and unzip each into its own folder under one directory:

    https://opengameart.org/sites/default/files/sci-fi_sounds.zip          -> SRC/kenney-scifi/        ("Sci-Fi Sounds")
    https://opengameart.org/sites/default/files/kenney_interfaceSounds.zip -> SRC/kenney-interface/    ("Interface Sounds")
    https://opengameart.org/sites/default/files/Digital_SFX_Set.zip        -> SRC/digital-sfx/         ("63 Digital sound effects")

    python3 tools/sounds/from_recordings.py SRC                 # writes godot/audio/battle/*.ogg
    python3 tools/sounds/from_recordings.py SRC --mixes DIR     # also renders the three 20 s listening mixes into DIR

The recordings are cut, pitched, layered, filtered and levelled here; the recipe of each game sound is in RECIPES below and in
godot/audio/battle/SOUND-SOURCES.md. Same inputs, same bytes out (no randomness).
"""
import os, subprocess, sys, tempfile, wave
import numpy as np

SR = 48000
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "godot", "audio", "battle")

PACKS = {
    "scifi": ("kenney-scifi", "Sci-Fi Sounds 1.0 by Kenney", "https://opengameart.org/content/sci-fi-sounds"),
    "ui": ("kenney-interface", "Interface Sounds 1.0 by Kenney", "https://opengameart.org/content/interface-sounds"),
    "digital": ("digital-sfx", "63 Digital sound effects by Kenney", "https://opengameart.org/content/63-digital-sound-effects-lasers-phasers-space-etc"),
}

SRC = None


def find(pack, name):
    base = os.path.join(SRC, PACKS[pack][0])
    for d, _, files in os.walk(base):
        if name in files:
            return os.path.join(d, name)
    raise SystemExit(f"missing {pack}/{name} under {base}")


def load(pack, name):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", find(pack, name), "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64)


# ------------------------------------------------------------------ building blocks

def pitch(x, factor):
    """Plays faster (factor > 1, higher) or slower (factor < 1, lower, longer), like changing tape speed."""
    n = int(len(x) / factor)
    return np.interp(np.arange(n) * factor, np.arange(len(x)), x)


def trim(x, start, length=None):
    a = int(start * SR)
    b = len(x) if length is None else min(len(x), a + int(length * SR))
    return x[a:b].copy()


def fade(x, fin=0.003, fout=0.05):
    x = x.copy()
    n_in, n_out = min(len(x), int(fin * SR)), min(len(x), int(fout * SR))
    if n_in > 0: x[:n_in] *= np.linspace(0, 1, n_in)
    if n_out > 0: x[-n_out:] *= np.linspace(1, 0, n_out) ** 2
    return x


def lowpass(x, hz):
    a = np.exp(-2 * np.pi * hz / SR)
    y = np.empty_like(x); s = 0.0
    for i, v in enumerate(x):
        s = (1 - a) * v + a * s; y[i] = s
    return y


def highpass(x, hz):
    return x - lowpass(x, hz)


def echo(x, delay, gain, taps=4, length=None):
    """A few fading repeats: the tail of a big blast in an empty hull, not a room."""
    n = len(x) + int(delay * SR * taps)
    y = np.zeros(n if length is None else max(n, int(length * SR)))
    y[:len(x)] += x
    for k in range(1, taps + 1):
        d = int(delay * SR * k)
        y[d:d + len(x)] += x * (gain ** k)
    return y


def mix(*parts):
    """parts: (signal, gain_db, offset_s)."""
    n = max(int(o * SR) + len(s) for s, _, o in parts)
    y = np.zeros(n)
    for s, g, o in parts:
        a = int(o * SR)
        y[a:a + len(s)] += s * 10 ** (g / 20)
    return y


def level(x, peak_db=-1.0):
    m = np.max(np.abs(x))
    return x if m == 0 else x * (10 ** (peak_db / 20) / m)


def seamless(x, cross=0.5):
    """A loop with no click: the tail crossfades into the head."""
    c = int(cross * SR)
    head, body, tail = x[:c], x[c:-c], x[-c:]
    w = np.linspace(0, 1, c)
    return np.concatenate([tail * (1 - w) + head * w, body])


# ------------------------------------------------------------------ the game's sounds
# Each recipe: (what it plays for, sources used, function). Levels: every file peaks at -1 dBFS, then the per-sound trim below sets how it
# sits against the others (the game adds its own per-event dB on top: TacticalScreen.Audio.cs).

S = lambda n: load("scifi", n)
U = lambda n: load("ui", n)
D = lambda n: load("digital", n)


def gun_heavy(a, b):
    # low and heavy: a short laser slowed down to a thud, over a low-frequency blast, with the top cut
    body = pitch(trim(S(a), 0, 0.35), 0.62)
    boom = pitch(S("lowFrequency_explosion_001.ogg"), b)
    return fade(lowpass(mix((body, 0, 0), (boom, -2, 0)), 2600), 0.002, 0.35)


def explosion_large():
    blast = mix((S("lowFrequency_explosion_000.ogg"), 0, 0), (S("explosionCrunch_004.ogg"), -4, 0.0),
                (pitch(S("explosionCrunch_002.ogg"), 0.8), -8, 0.35), (pitch(S("explosionCrunch_001.ogg"), 0.7), -12, 0.9))
    return fade(lowpass(echo(blast, 0.23, 0.42, taps=5), 5000), 0.002, 1.4)


def fighter_pass(src, start):
    x = highpass(trim(S(src), start, 1.6), 180)
    env = np.sin(np.linspace(0, np.pi, len(x))) ** 1.6  # rises and falls as it goes by
    return x * env


RECIPES = {
    "gun-heavy-1": ("Heavy cannon salvo", ["scifi/laserSmall_004.ogg", "scifi/lowFrequency_explosion_001.ogg"], lambda: gun_heavy("laserSmall_004.ogg", 1.0), -2),
    "gun-heavy-2": ("Heavy cannon salvo", ["scifi/laserSmall_000.ogg", "scifi/lowFrequency_explosion_001.ogg"], lambda: gun_heavy("laserSmall_000.ogg", 0.9), -2),
    "gun-laser-1": ("Laser cannon salvo", ["scifi/laserSmall_001.ogg"], lambda: fade(highpass(trim(S("laserSmall_001.ogg"), 0, 0.25), 300), 0.001, 0.08), -6),
    "gun-laser-2": ("Laser cannon salvo", ["scifi/laserSmall_002.ogg"], lambda: fade(highpass(trim(S("laserSmall_002.ogg"), 0, 0.28), 300), 0.001, 0.08), -6),
    "gun-ion-1": ("Ion cannon salvo", ["scifi/laserRetro_004.ogg"], lambda: fade(pitch(S("laserRetro_004.ogg"), 0.85), 0.001, 0.08), -7),
    "gun-ion-2": ("Ion cannon salvo", ["scifi/laserRetro_001.ogg"], lambda: fade(pitch(S("laserRetro_001.ogg"), 0.8), 0.001, 0.08), -7),
    "gun-torpedo-1": ("Torpedo launch", ["scifi/thrusterFire_000.ogg", "scifi/impactMetal_001.ogg"],
                      lambda: fade(mix((trim(S("thrusterFire_000.ogg"), 0.2, 0.9), 0, 0.02), (S("impactMetal_001.ogg"), -4, 0)), 0.002, 0.45), -4),
    "gun-torpedo-2": ("Torpedo launch", ["scifi/thrusterFire_002.ogg", "scifi/impactMetal_002.ogg"],
                      lambda: fade(mix((trim(S("thrusterFire_002.ogg"), 0.4, 0.9), 0, 0.02), (S("impactMetal_002.ogg"), -4, 0)), 0.002, 0.45), -4),
    "hit-shield-1": ("Shield hit", ["scifi/forceField_002.ogg"], lambda: fade(trim(S("forceField_002.ogg"), 0.08, 0.5), 0.004, 0.2), -6),
    "hit-shield-2": ("Shield hit", ["scifi/forceField_003.ogg"], lambda: fade(trim(S("forceField_003.ogg"), 0.08, 0.5), 0.004, 0.2), -6),
    "hit-hull-1": ("Hull hit", ["scifi/impactMetal_000.ogg", "scifi/explosionCrunch_000.ogg"],
                   lambda: fade(mix((S("impactMetal_000.ogg"), 0, 0), (trim(S("explosionCrunch_000.ogg"), 0, 0.5), -10, 0.02)), 0.001, 0.25), -3),
    "hit-hull-2": ("Hull hit", ["scifi/impactMetal_003.ogg", "scifi/explosionCrunch_000.ogg"],
                   lambda: fade(mix((S("impactMetal_003.ogg"), 0, 0), (pitch(trim(S("explosionCrunch_000.ogg"), 0, 0.5), 0.85), -10, 0.02)), 0.001, 0.25), -3),
    "explosion-small": ("Small or medium ship destroyed", ["scifi/explosionCrunch_001.ogg", "scifi/lowFrequency_explosion_001.ogg"],
                        lambda: fade(mix((S("explosionCrunch_001.ogg"), 0, 0), (S("lowFrequency_explosion_001.ogg"), -3, 0)), 0.002, 0.5), -1),
    "explosion-large": ("Large or huge ship destroyed", ["scifi/lowFrequency_explosion_000.ogg", "scifi/explosionCrunch_004.ogg", "scifi/explosionCrunch_002.ogg", "scifi/explosionCrunch_001.ogg"],
                        explosion_large, 0),
    "engine-loop": ("Engine bed, 4 s seamless loop", ["scifi/spaceEngineLow_000.ogg"], lambda: seamless(lowpass(trim(S("spaceEngineLow_000.ogg"), 0.2, 4.5), 900)), -4),
    "fighter-pass-1": ("Fighter fly-by", ["scifi/spaceEngineSmall_000.ogg"], lambda: fighter_pass("spaceEngineSmall_000.ogg", 0.5), -4),
    "fighter-pass-2": ("Fighter fly-by", ["scifi/spaceEngineSmall_002.ogg"], lambda: fighter_pass("spaceEngineSmall_002.ogg", 1.5), -4),
    "jump-out": ("A ship jumps out", ["digital/phaseJump1.mp3", "scifi/lowFrequency_explosion_001.ogg"],
                 lambda: fade(echo(mix((pitch(D("phaseJump1.mp3"), 0.75), 0, 0), (pitch(S("lowFrequency_explosion_001.ogg"), 1.3), -9, 0.25)), 0.12, 0.35, 3), 0.002, 0.3), -3),
    "alarm-closing": ("Your edge starts closing / a row closed", ["digital/lowThreeTone.mp3"], lambda: fade(D("lowThreeTone.mp3"), 0.002, 0.1), -4),
    "alarm-interdiction": ("Interdiction on", ["digital/threeTone2.mp3"], lambda: fade(D("threeTone2.mp3"), 0.002, 0.15), -5),
    "alarm-ship-lost": ("One of your ships destroyed", ["digital/lowDown.mp3"], lambda: fade(D("lowDown.mp3"), 0.002, 0.15), -4),
    "alarm-sighted": ("Enemy sighted", ["ui/question_001.ogg"], lambda: fade(U("question_001.ogg"), 0.002, 0.1), -8),
    "ui-select": ("Order given (other)", ["ui/click_001.ogg"], lambda: U("click_001.ogg"), -10),
    "ui-move": ("Move order accepted", ["ui/select_003.ogg"], lambda: fade(U("select_003.ogg"), 0.001, 0.1), -10),
    "ui-attack": ("Attack order accepted", ["ui/confirmation_001.ogg"], lambda: fade(U("confirmation_001.ogg"), 0.001, 0.1), -9),
    "ui-refused": ("Order refused", ["ui/error_004.ogg"], lambda: U("error_004.ogg"), -9),
}


def encode(x, path):
    pcm = (np.clip(x, -1, 1) * 32767).astype("<i2").tobytes()
    with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as f:
        tmp = f.name
    with wave.open(tmp, "wb") as w:
        w.setnchannels(1 if x.ndim == 1 else 2); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes(pcm if x.ndim == 1 else (np.clip(x.T, -1, 1) * 32767).astype("<i2").tobytes())
    if path.endswith(".wav"):
        os.replace(tmp, path); return
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", tmp, "-c:a", "libvorbis", "-q:a", "5", "-map_metadata", "-1", "-fflags", "+bitexact",
                    "-flags:a", "+bitexact", path], check=True)
    os.remove(tmp)


def build():
    out = {}
    for name, (_, _, fn, trim_db) in RECIPES.items():
        out[name] = level(fn(), -1.0 + trim_db)
    return out


# ------------------------------------------------------------------ the three listening mixes (20 s each, stereo)
# Event levels follow TacticalScreen.Audio.cs: salvo -6 dB (+1.5 dB per doubling of guns), shield hit -5, hull hit -3, explosion 0 / +2,
# fighter pass -6, ship-lost alarm -4, sighted -8, orders -10, engine bed at most -10. Pans are fixed per event (no randomness).

def scene(snd, events, length=20.0, engine_db=-16):
    n = int(length * SR)
    L = np.zeros(n); R = np.zeros(n)
    bed = np.tile(snd["engine-loop"], int(length / 4) + 2)[:n] * 10 ** (engine_db / 20)
    L += bed; R += bed
    for t0, name, db, pan in events:
        x = snd[name] * 10 ** (db / 20)
        a = int(t0 * SR); b = min(n, a + len(x)); x = x[:b - a]
        L[a:b] += x * np.sqrt((1 - pan) / 2); R[a:b] += x * np.sqrt((1 + pan) / 2)
    y = np.stack([L, R])
    return y * (10 ** (-1 / 20) / max(1e-9, np.max(np.abs(y))))


def pans(i):
    return [-0.6, 0.35, -0.2, 0.7, 0.1, -0.45, 0.5, -0.75, 0.25][i % 9]


def mixes(snd):
    sk, hv, dy = [], [], []
    # skirmish: small ships and fighters trading laser and ion fire, shields holding
    t, i = 0.4, 0
    while t < 19.0:
        sk.append((t, f"gun-laser-{1 + i % 2}", -6 + (i % 3), pans(i)))
        if i % 3 == 0: sk.append((t + 0.18, f"hit-shield-{1 + i % 2}", -7, pans(i + 4)))
        if i % 5 == 2: sk.append((t + 0.05, f"gun-ion-{1 + i % 2}", -7, pans(i + 2)))
        if i % 7 == 3: sk.append((t + 0.3, f"hit-hull-{1 + i % 2}", -6, pans(i + 5)))
        t += 0.55 + 0.25 * ((i * 7) % 5) / 4; i += 1
    sk += [(1.0, "alarm-sighted", -8, 0), (2.5, "fighter-pass-1", -6, -0.5), (7.0, "fighter-pass-2", -6, 0.6), (11.2, "ui-attack", -10, 0),
           (12.5, "fighter-pass-1", -6, 0.2), (15.8, "explosion-small", 0, 0.4), (17.5, "fighter-pass-2", -6, -0.3)]
    # heavy fight: capital broadsides, torpedoes, shields failing into hull hits, one ship lost
    t, i = 0.3, 0
    while t < 19.5:
        hv.append((t, f"gun-heavy-{1 + i % 2}", -6 + 3 * (i % 3 == 0), pans(i)))
        hv.append((t + 0.42, f"hit-shield-{1 + i % 2}" if t < 8 else f"hit-hull-{1 + i % 2}", -5 if t < 8 else -3, pans(i + 3)))
        if i % 2 == 1: hv.append((t + 0.2, f"gun-laser-{1 + i % 2}", -4, pans(i + 6)))
        if i % 4 == 1: hv.append((t + 0.1, f"gun-torpedo-{1 + i % 2}", -4, pans(i + 1)))
        t += 0.8 + 0.3 * ((i * 5) % 4) / 3; i += 1
    hv += [(9.5, "explosion-small", 0, 0.5), (13.0, "explosion-large", 2, -0.3), (13.1, "alarm-ship-lost", -4, 0), (16.0, "ui-move", -10, 0)]
    # a ship dying: a capital of yours under fire, hull hits, it breaks up; the rest of the fleet jumps out
    t, i = 0.3, 0
    while t < 9.0:
        dy.append((t, f"gun-heavy-{1 + i % 2}", -5, pans(i)))
        dy.append((t + 0.4, f"hit-hull-{1 + i % 2}", -2 + (i > 6) * 2, -0.2))
        t += 0.7; i += 1
    dy += [(0.8, "alarm-closing", -4, 0), (9.6, "explosion-large", 2, -0.2), (9.7, "alarm-ship-lost", -4, 0), (13.0, "ui-select", -10, 0),
           (14.0, "alarm-interdiction", -6, 0), (16.5, "jump-out", -2, 0.4), (17.4, "jump-out", -2, -0.5)]
    return {"mix-1-skirmish.wav": scene(snd, sk), "mix-2-heavy-fight.wav": scene(snd, hv), "mix-3-ship-dying.wav": scene(snd, dy, engine_db=-14)}


def main():
    global SRC
    args = sys.argv[1:]
    if not args: raise SystemExit(__doc__)
    SRC = os.path.abspath(args[0])
    snd = build()
    for name, x in snd.items():
        encode(x, os.path.join(OUT, name + ".ogg"))
        print(f"{name}.ogg {len(x) / SR:5.2f} s")
    if "--mixes" in args:
        d = args[args.index("--mixes") + 1]
        os.makedirs(d, exist_ok=True)
        for name, y in mixes(snd).items():
            encode(y, os.path.join(d, name)); encode(y, os.path.join(d, name.replace(".wav", ".ogg")))
            print("mix", name)


if __name__ == "__main__":
    main()
