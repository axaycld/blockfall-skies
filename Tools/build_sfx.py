"""Builds the blast, weapon and rain sounds from real recordings.

    blender -b --python Tools/build_sfx.py -- <folder with the recordings> [sound names to rebuild, default all]

The recordings are CC0, from https://bigsoundbank.com/UPLOAD/ogg/<number>.ogg (Joseph Sardin). Each game sound layers a few of
them: a sharp crack, a body and a tail. Names are <Sfx.Clip>_<take>; Sfx.cs picks a take at random.
"""
import os, sys, wave
import aud, numpy as np

R = 44100
SRC, *ONLY = sys.argv[sys.argv.index("--") + 1:]
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../BlockfallSkies/Assets/Resources/Audio/Sfx")
rng = np.random.default_rng(5)
_raw = {}


def rec(num, at=0.0, length=None, pitch=1.0):
    """Part of a recording as mono at R. pitch below 1 makes it deeper and longer; length is the length that comes out."""
    if num not in _raw:
        s = aud.Sound(os.path.join(SRC, num + ".ogg")); _raw[num] = (s.data().astype(float).mean(1), s.specs[0])
    x, sr = _raw[num]; step = sr * pitch / R; n = int((len(x) - 1 - at * sr) / step); n = n if length is None else min(n, int(length * R))
    pos = at * sr + np.arange(n) * step; y = np.interp(pos, np.arange(len(x)), x)
    return y / max(1e-6, abs(y).max())


def hit(num, at, length, pitch=1.0):
    """The same, but starting exactly on the bang."""
    x = rec(num, at, length + .12, pitch); k = max(0, int(np.argmax(abs(x) > .3)) - int(.002 * R)); return x[k:k + int(length * R)]


def band(x, lo=0.0, hi=0.0):
    f = np.fft.rfft(x, len(x) + 4096); q = np.fft.rfftfreq(len(x) + 4096, 1 / R); g = np.ones_like(q)
    if lo: g /= np.sqrt(1 + (lo / np.maximum(q, 1e-3)) ** 6)
    if hi: g /= np.sqrt(1 + (q / hi) ** 6)
    return np.fft.irfft(f * g, len(x) + 4096)[:len(x)]


def fade(x, decay=0.0, attack=0.0, out=0.15):
    t = np.arange(len(x)) / R; y = x * np.exp(-t * decay)
    if attack: y = y * np.minimum(1, t / attack)
    n = min(len(y), int(out * R)); y[-n:] *= np.linspace(1, 0, n) ** 2
    return y


def mix(length, *parts):
    """parts: (start seconds, gain, sound)"""
    d = np.zeros(int(length * R))
    for at, gain, x in parts:
        s = int(at * R); n = min(len(x), len(d) - s)
        if n > 0: d[s:s + n] += gain * x[:n]
    return d


def write(name, d):
    if ONLY and name.split("_")[0] not in ONLY:
        return
    if name.startswith("Rain"):  # a loop must keep its exact length
        w = wave.open(os.path.join(OUT, name + ".wav"), "wb"); w.setnchannels(d.shape[1]); w.setsampwidth(2); w.setframerate(R); w.writeframes((d * 32767).astype("<i2").tobytes()); w.close()
    else:
        aud.Sound.buffer(d.astype(np.float32), R).write(os.path.join(OUT, name + ".ogg"), R, aud.CHANNELS_MONO, aud.FORMAT_FLOAT32, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 192000)


def save(name, d, drive=1.0, peak=0.95, lo=28, out=0.2):
    d = np.atleast_2d(d.T).T if d.ndim == 1 else d; cols = []
    for c in range(d.shape[1]):
        x = band(d[:, c], lo=lo); cols.append(x if name.startswith("Rain") else fade(x, out=out))
    d = np.stack(cols, 1); d /= abs(d).max(); d = np.tanh(d * drive); d *= peak / abs(d).max()
    write(name, d)
    m = d.mean(1); h = m[:int(.3 * R)]; f = abs(np.fft.rfft(m)) ** 2; q = np.fft.rfftfreq(len(m), 1 / R); c = np.cumsum(f) / f.sum()
    print("SFX %-12s %.2fs first %.3f all %.3f at %.3f hz %s" % (name, len(m) / R, np.sqrt((h ** 2).mean()), np.sqrt((m ** 2).mean()), abs(m).argmax() / R, [int(q[np.searchsorted(c, p)]) for p in (.1, .5, .9)]))


# The loudest moment of each thunderclap
CLAPS = [("3115", 3.40), ("3180", .13), ("3113", 3.98), ("2718", 3.38), ("3114", 1.42), ("3116", 2.42)]
CRACKS = [("2853", 0.0), ("2854", 0.0), ("0397", .985), ("0438", .06), ("1808", 0.0), ("0437", .07)]


def debris(length, count, lo, hi):
    return mix(length, *[(rng.uniform(.25, length * .7), rng.uniform(.3, 1), fade(rec("1776", rng.choice([.03, .4, .9]), .6, rng.uniform(lo, hi)), 7)) for _ in range(count)])


def main():
    os.makedirs(OUT, exist_ok=True)
    for i, ((clap, at), (crack, c0)) in enumerate(zip(CLAPS, CRACKS)):
        p = [.8, .7, .9, .75, .85, .65][i]
        save(f"Explosion_{i}", mix(3.6,
            (0, .8, fade(hit(crack, c0, 1.2, .62), 5)), (0, .6, fade(band(hit(crack, c0, .5, .95), 700), 9)), (0, .9, fade(rec("1807" if i % 2 else "1806", 0, .5, .45), 6)),
            (.01, 1.1, fade(rec(clap, at, 3.4, p), 1.3, .004)), (.01, .75, fade(band(rec("0124", 2 + 3 * i, 3.3, .5), 300, 5500), 2.3, .01)),
            (0, .10, debris(3.4, 5, .6, 1.1))), 2.6)
    for i, (clap, at) in enumerate(CLAPS[:4]):
        save(f"FarBoom_{i}", mix(4.8, (0, .7, fade(band(rec("1023", 0, 4, .55), hi=500), .9, .01)), (.05, 1, fade(band(rec(clap, at, 4.6, .6), hi=420), .8, .03))), 2.0, out=1)
    for i, (clap, at) in enumerate([("3115", 2.65), ("3116", .85), ("2718", 2.35), ("3114", 1.3), ("3180", .1)]):
        save(f"Thunder_{i}", fade(rec(clap, at, 9, .95), .12, .01), 1.6, out=3)
    for i, (shot, at) in enumerate([("0437", .075), ("0438", .06), ("0397", .99), ("2854", 0), ("2853", 0)]):
        save(f"Gun_{i}", mix(.34, (0, 1, fade(hit(shot, at, .34, .82), 13)), (0, .55, fade(rec("1807", 0, .2, .9), 22)), (.0, .3, fade(band(hit("2854", 0, .2, 1.3), 1500), 30))), 2.2, .9, 45, .08)
    for i in range(3):
        roar = band(rec("0124", 3 + 5 * i, 2.4, .42), 110, 5200); t = np.arange(len(roar)) / R; sweep = np.minimum(1, t / .05) * np.exp(-1.7 * t)
        save(f"Missile_{i}", mix(2.4, (0, .75, fade(hit(["2853", "2854", "0437"][i], [0, 0, .07][i], .8, .5), 7)), (0, 1.5, roar * sweep), (.02, .4, fade(band(rec("1278", 8 + 6 * i, 2.2, .5), 300, 7000), 1.6, .03)),
            (0, .5, fade(band(rec("3116", 3.2 + i, 2.3, .7), hi=300), 1.4, .04))), 2.0, .9, out=.6)
    for i in range(3):
        save(f"Flare_{i}", mix(1.0, (0, .8, fade(rec("1137", .03, .5, [.9, 1.05, .8][i]), 12)), (.09, .5, fade(rec("1137", .03, .4, [1.1, .95, 1.2][i]), 14)), (.02, .55, fade(band(rec("1278", 4 + 9 * i, .95, .8), 500), 3.5, .02))), 1.6, .85, 60, .3)
    for i in range(5):
        save(f"Hit_{i}", mix(.6, (0, .9, fade(rec("1776", .055, .55, [.7, .85, 1, .62, .78][i]), 9)), (0, .7, fade(hit(["2854", "2853", "0438", "1808", "0437"][i], [0, 0, .07, 0, .08][i], .3, [.9, 1.1, .8, .8, 1][i]), 20)), (.03 + .02 * i, .35, fade(rec("1776", .4, .5, 1.2 + .1 * i), 12))), 1.8, .9, 50, .15)
    for i in range(4):  # a kill: a dull thud and hull metal giving way
        save(f"Kill_{i}", mix(1.1, (0, 1, fade(band(rec("1806", 0, .5, [.5, .44, .56, .48][i]), hi=900), 7)), (.015, .8, fade(rec("1776", .055, 1.0, [.42, .5, .37, .46][i]), 6)), (.05, .3, debris(1.0, 3, .5, .9))), 1.8, .85, 40, .4)
    for i, (num, at, p) in enumerate([("1519", .27, .62), ("1521", .27, .6), ("1520", .06, .7), ("1519", .27, .75)]):
        save(f"Splash_{i}", mix(2.6, (0, 1, np.tanh(4 * fade(rec(num, at, 2.5, p), 1.1)) / 1.2), (.04, .35, fade(band(rec("0124", 6 + 4 * i, 2.4, .7), 300), 2.2, .08))), 1.8, .85, 40, .8)
    for i in range(3):
        clap, at = CLAPS[[4, 5, 3][i]]
        save(f"Crumble_{i}", mix(6.2, (0, 1, fade(rec(clap, at - .3, 6, .5), .35, .25)), (0, .4, debris(5.6, 16, .32, .7)), (.1, .4, fade(band(rec("0124", 1 + 5 * i, 5.8, .33), 90, 1800), .5, .5)), *[(rng.uniform(.3, 4), rng.uniform(.2, .5), fade(rec("1806", 0, .6, rng.uniform(.35, .6)), 6)) for _ in range(7)]), 2.2, out=2)
    for i in range(3):  # power letting go: a heavy thud, a crackle of sparks and strained metal
        save(f"Energy_{i}", mix(2.0, (0, 1, fade(band(rec("1806", 0, .9, [.42, .38, .47][i]), hi=700), 4)), (.02, .6, fade(band(rec("1278", 6 + 8 * i, 1.8, .9), 700, 7000), 3, .02)), (.04, .45, fade(rec("1776", .055, 1.6, [.3, .36, .27][i]), 3.4)), (.05, .3, fade(band(rec("0124", 3 + 4 * i, 1.8, .5), 200, 3000), 2.6, .03))), 1.8, .85, 35, .6)
    for i in range(4):  # blocks locking together: loose metal, then a clank
        save(f"Assemble_{i}", mix(1.5, *[(rng.uniform(0, .75), rng.uniform(.25, .7), fade(rec("1776", rng.choice([.03, .4, .9]), .5, rng.uniform(.38, .8)), 10)) for _ in range(6)], (.8, 1, fade(rec("1776", .055, .7, [.4, .34, .46, .37][i]), 6)), (.8, .6, fade(band(rec("1806", 0, .5, .5), hi=600), 9))), 1.6, .8, 45, .3)
    # Rain: steady rainfall with separate close drops on each side, joined into a loop
    n, f = 13 * R, R; w = np.linspace(0, 1, f); sides = []
    for a, b in ((1, 10), (13.5, 45)):
        x = band(rec("0124", a, 14), 180); y = band(rec("1289", b, 14), 350); y = np.tanh(y / y.std() * .25) / .25; x = x / x.std() + .45 * y / y.std()
        o = x[:n].copy(); o[:f] = x[:f] * np.sqrt(w) + x[n:n + f] * np.sqrt(1 - w); sides.append(o)
    save("Rain_0", np.stack(sides, 1), 2.5, .6, 100)


main()
