"""Speaks the radio lines of the story and saves them as Assets/Resources/Voices/<Speaker>_<hash>.ogg.

Runs offline in Blender's Python (numpy and aud are built in), with two Apache 2.0 downloads from
https://github.com/k2-fsa/sherpa-onnx/releases : sherpa-onnx v2.0.4 win-x64-shared-MD-Release and kokoro-multi-lang-v1_0.

  blender -b --python Tools/build_voices.py -- <sherpa folder> <kokoro folder> [--force]

Only missing lines are spoken; files whose line no longer exists are listed, not deleted. The hash must match Voices.Key in
Scripts/Dialogue/Voices.cs.
"""
import os, re, subprocess, sys, tempfile
from concurrent.futures import ThreadPoolExecutor

import aud
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(ROOT, "BlockfallSkies", "Assets")
OUT = os.path.join(ASSETS, "Resources", "Voices")
CHAPTERS = ["Mission1NightFreight.cs"]
RATE = 24000

# Kokoro speaker id, speed, pitch (1 = as recorded), drive (how hard the radio is pushed)
CAST = {
    "Tower": (16, 1.06, 1.00, 1.0),   # am_michael: calm controller
    "Pip": (18, 1.08, 1.02, 1.0),     # am_puck: quick and restless
    "Noor": (3, 1.00, 1.06, 0.7),     # af_heart, raised a little towards a child's pitch
    "Varga": (2, 1.02, 0.96, 1.0),    # af_bella, lowered: tired authority
    "Drenn": (21, 1.02, 0.98, 1.0),   # bf_emma: British, so Korrin sounds like another country
    "Anvil": (14, 1.06, 0.95, 1.2),   # am_fenrir, lowered
}

# How a mood changes a phrase: speed, pitch at its start and end, loudness, tremble, pause after it in seconds.
# Pitch moves stay small: bending a voice further makes the words unclear and artificial.
MOODS = {
    "calm": (1.00, 1.000, 0.991, 1.00, 0.0000, 0.26),
    "warm": (0.94, 1.009, 0.996, 0.92, 0.0000, 0.32),
    "joy": (1.06, 1.022, 1.045, 1.12, 0.0000, 0.16),
    "wonder": (0.90, 1.000, 1.022, 0.80, 0.0012, 0.36),
    "urgent": (1.12, 1.018, 1.022, 1.15, 0.0000, 0.10),
    "shout": (1.08, 1.054, 1.032, 1.35, 0.0000, 0.12),
    "afraid": (1.04, 1.027, 1.045, 0.95, 0.0042, 0.22),
    "sad": (0.87, 0.991, 0.969, 0.76, 0.0018, 0.42),
    "grim": (0.93, 0.986, 0.973, 0.95, 0.0000, 0.36),
    "steel": (0.98, 0.991, 0.982, 1.10, 0.0000, 0.26),
}

# The performance of each line: mood, then the words, phrase by phrase. Lines not listed are read calmly.
DIRECTION = """
calm: Freight Two-Six, ten heater batteries for District Four. | warm: Cleared for takeoff.
joy: Kite, that kid is on the roof of your building again. | warm: She waits up for you every night, you know.
joy: Kite! It's Noor! I can see your lights! | sad: Grandma's hands are cold. | wonder: Is our heater on your plane?
calm: Two-Six, climb out and follow the five marked gates. | grim: Ignore the noise from the border.
steel: Cruiser Lead, hold fire on housing blocks. | grim: We came for the grid, not a slaughter.
urgent: Heater batteries! They burn at two thousand degrees! | shout: Kite, open the ramp and kick them out!
warm: Kite, you never say anything on the radio. | joy: So rock your wings if you can hear me!
shout: I saw it! You did it! | joy: That's our signal now, okay? | warm: That's how I'll always know it's you.
urgent: Tower, north apron is empty! Who moved Valkyrie Wing? | afraid: All forty one alert fighters were sent south two hours ago!
calm: The order carries Commander Varga's seal. | grim: And now the southern bands are dead. | afraid: Something is very wrong.
grim: Korrin's northern towns sat in the cold for two winters after our price hike. | calm: They are calling this a rescue. | afraid: Tower? Tower, is that ours?
shout: Contacts, straight up! | urgent: Strike pods diving on the nearest citadel!
steel: Korrin Strike Lead to boarding pods: latch the override transponders. | grim: Two winters in the dark end tonight.
shout: Boarding pods on the citadel! | urgent: They are hijacking the repair relays! | afraid: We lost the grid, District Four is dark!
shout: Unidentified Valmoran freighter, get out of that bomb corridor! | urgent: Korrin siege cruiser overhead!
afraid: Kite? The big tower on Ninth just fell down. | sad: The whole thing.
shout: Drenn said no housing blocks! | steel: Tell that to Ninth Street!
urgent: Another one coming down! | afraid: There were lights on in that one. | shout: There were lights on!
steel: Freighter, this is Varga. | grim: That order has my name on it, and I will answer for it. | sad: Tonight, stay alive. | steel: I am launching every wreck that flies.
shout: Radar lock! Flak on your wing! | urgent: Stay under one eighty meters!
urgent: Hunter drones dropping in behind you! | steel: Freighter, what are you carrying?
urgent: Battery away! | sad: That is one flat with no heat tonight. | steel: Make it count.
wonder: Kite, there are lights falling from your plane. | afraid: Are those ours?
urgent: Two more hunters! | afraid: They are learning, they are spreading out!
shout: Last two! Finish them, Kite!
shout: Missile on your tail! Flares or break hard!
afraid: No, no, no. | urgent: A whole second swarm, right on your tail! | shout: Kite, get out of there!
urgent: A piece of that drone is stuck in your wing! | wonder: And Kite, it is still blinking. | afraid: Zero four, one seven. Over and over.
wonder: Kite, there are two lights behind them. | afraid: What is that?
steel: Freight Two-Six, Patchwork Lead. | warm: Hold her steady and keep your head down.
shout: Weapons free! Get off my freighter!
calm: Swarm is down. | warm: You are not flying home alone tonight, Two-Six.
wonder: Look at that... | joy: they're rocking their wings at us!
grim: Korrin seized the Lattice overnight. | sad: Valmora's grid is dark, and forty one of our alert pilots never made it off the ground.
grim: That core in your wing is humming zero four, one seven. | calm: We bolt fighter wings on tonight. | steel: Tomorrow, you shoot back.
shout: Close blast! | urgent: Hull took shrapnel from the cruiser bomb!
sad: Kite? One flat is cold, so they came to ours. | warm: Everybody's alive. | wonder: Come home, okay?
joy: Kite? All ten heaters came! Grandma's hands are warm! | warm: Come home, okay?
"""

# Words the model's dictionary does not have. Without these they would be skipped.
LEXICON = {
    "noor": "n ˈ ʊ ɹ", "drenn": "d ɹ ˈ ɛ n", "varga": "v ˈ ɑ ɹ ɡ ə", "varga's": "v ˈ ɑ ɹ ɡ ə z",
    "korrin": "k ˈ ɔ ɹ ɪ n", "korrin's": "k ˈ ɔ ɹ ɪ n z", "valmora": "v æ l m ˈ ɔ ɹ ə", "valmora's": "v æ l m ˈ ɔ ɹ ə z",
    "valmoran": "v æ l m ˈ ɔ ɹ ə n", "that's": "ð ˈ æ t s", "everybody's": "ˈ ɛ v ɹ i b ˌ ɑ d i z", "grandma's": "ɡ ɹ ˈ æ n d m ˌ ɑ z",
    "carries": "k ˈ ɛ ɹ i z", "carrying": "k ˈ ɛ ɹ i ɪ ŋ", "opened": "ˈ O p ə n d", "degrees": "d ə ɡ ɹ ˈ i z",
}

# How a line is read aloud when that differs from what is on screen
SPOKEN = [("04-17", "zero four, one seven"), ("41", "forty one"), ("180", "one eighty")] + [(f"Kite? {n} ", f"Kite? {w} ") for n, w in zip(range(2, 11), "two three four five six seven eight nine ten".split())]

# Lines the game puts together while playing
EXTRA = [("Pip", "Radar lock! Flak on your wing! Stay under 180 meters!"), ("Pip", "Missile on your tail! Flares or break hard!"),
         ("Pip", "Two more hunters! They are learning, they are spreading out!"), ("Pip", "Last two! Finish them, Kite!")]
EXTRA += [("Noor", f"Kite? {n} flats are cold. So we opened our door. Everybody's alive. Come home, okay?") for n in range(2, 11)]
EXTRA += [("Noor", "Kite? One flat is cold, so they came to ours. Everybody's alive. Come home, okay?"), ("Noor", "Kite? All ten heaters came! Grandma's hands are warm! Come home, okay?")]


def key(who, text):
    h = 2166136261
    for c in re.sub(r" \([^)]*\)", "", text):
        h = ((h ^ ord(c)) * 16777619) & 0xFFFFFFFF
    return f"{who}_{h:08x}"


def script():
    lines = list(EXTRA)
    for name in CHAPTERS:
        src = open(os.path.join(ASSETS, "Scripts", "Campaign", name), encoding="utf-8").read()
        for who, text in re.findall(r'SpeakerId\.(\w+), "([^"]+)"', src):
            lines.append((who, text))
    return list(dict.fromkeys(lines))


def plain(text):
    return re.sub(r"[^a-z0-9']+", " ", text.lower()).strip()


def perform(text):
    """The line split into (mood, words). Falls back to a calm reading."""
    say = re.sub(r" \([^)]*\)", "", text)
    for a, b in SPOKEN:
        say = say.replace(a, b)
    for row in DIRECTION.strip().splitlines():
        parts = [tuple(p.strip().split(": ", 1)) for p in row.split(" | ")]
        if plain(" ".join(w for _, w in parts)) == plain(say):
            return parts
    if "flats are cold" in say:
        return [("sad", say.split(" So ")[0]), ("warm", "So we opened our door. Everybody's alive."), ("wonder", "Come home, okay?")]
    print("NO DIRECTION", text)
    return [("calm", say)]


def shape(x, pitch, mood, rng):
    """Trims a phrase, then bends its pitch from start to end, with a tremble in the voice where the mood asks for it."""
    _, start, end, loud, tremble, _ = MOODS[mood]
    on = np.where(np.abs(x) > 0.012)[0]
    x = x[max(0, on[0] - 300):on[-1] + 900]
    u = np.linspace(0, 1, len(x))
    wobble = tremble * np.sin(2 * np.pi * (5.6 * u * len(x) / RATE + rng.random()))
    at = np.cumsum(pitch * (start + (end - start) * u) * (1 + wobble))
    y = np.interp(at[at < len(x) - 1], np.arange(len(x)), x)
    fade = 160
    y[:fade] *= np.linspace(0, 1, fade)
    y[-fade:] *= np.linspace(1, 0, fade)
    voiced = np.abs(y) > 0.1 * np.abs(y).max()
    return y * loud * 0.13 / np.sqrt(np.mean(y[voiced] ** 2))


def radio(x, drive, seed):
    """A light cockpit radio: thin lows, soft highs and a breath of static. The rise and fall of the voice is kept."""
    n = len(x)
    f = np.fft.rfftfreq(n, 1 / RATE)
    band = 1 / (1 + (190 / np.maximum(f, 1)) ** 4) / (1 + (f / 5600) ** 6) * (1 + 0.35 * np.exp(-((f - 2600) / 1100) ** 2))
    y = np.fft.irfft(np.fft.rfft(x) * band, n)
    y = 0.92 * np.tanh(y * 1.9 * drive)      # loud enough to sit above engines and gunfire
    hiss = np.fft.irfft(np.fft.rfft(np.random.default_rng(seed).normal(0, 1, n)) * band, n)
    y = y + hiss * 0.0025
    y[:240] *= np.linspace(0, 1, 240)
    y[-960:] *= np.linspace(1, 0, 960)
    return np.clip(y, -0.95, 0.95).astype(np.float32)


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    exe = os.path.join(args[0], "bin", "sherpa-onnx-offline-tts.exe")
    model = args[1]
    os.makedirs(OUT, exist_ok=True)
    tmp = tempfile.mkdtemp()
    words = {}
    base = os.path.join(model, "lexicon-us-en.txt")
    for row in open(base, encoding="utf-8"):
        words.setdefault(row.split(" ", 1)[0], None)
    lex = os.path.join(tmp, "lexicon.txt")
    with open(lex, "w", encoding="utf-8", newline="\n") as f:
        f.write("".join(f"{w} {p}\n" for w, p in LEXICON.items() if w not in words))
        f.write(open(base, encoding="utf-8").read())

    lines = script()
    todo = [(w, t) for w, t in lines if "--force" in args or not os.path.exists(os.path.join(OUT, key(w, t) + ".ogg"))]
    jobs = {}
    for who, text in todo:
        for mood, say in perform(text):
            unknown = [w for w in re.findall(r"[a-z0-9']+", say.lower()) if w not in words and w not in LEXICON]
            if unknown:
                print("UNKNOWN WORDS", unknown, "in", text)
            jobs.setdefault((who, mood, say), os.path.join(tmp, f"{len(jobs)}.wav"))

    def speak(job):
        (who, mood, say), wav = job
        sid, speed, pitch, _ = CAST[who]
        pace, start, end = MOODS[mood][:3]
        r = subprocess.run([exe, f"--kokoro-model={model}/model.onnx", f"--kokoro-voices={model}/voices.bin", f"--kokoro-tokens={model}/tokens.txt", f"--kokoro-lexicon={lex}", "--num-threads=2", f"--sid={sid}", f"--kokoro-length-scale={pitch * (start + end) / 2 / speed / pace:.4f}", f"--output-filename={wav}", say], capture_output=True, text=True, encoding="utf-8", errors="replace")
        if not os.path.exists(wav):
            raise RuntimeError(r.stderr[-800:])
        if "OOV" in r.stderr:
            print("SKIPPED WORD in", say)

    with ThreadPoolExecutor(6) as pool:
        list(pool.map(speak, jobs.items()))
    total = 0.0
    for who, text in todo:
        _, _, pitch, drive = CAST[who]
        name = key(who, text)
        rng = np.random.default_rng(int(name[-8:], 16))
        track = []
        for mood, say in perform(text):
            x = aud.Sound.file(jobs[(who, mood, say)]).data()[:, 0].astype(np.float64)
            track += [shape(x, pitch, mood, rng), np.zeros(int(MOODS[mood][5] * RATE))]
        y = radio(np.concatenate(track[:-1] + [np.zeros(1400)]), drive, int(name[-6:], 16))
        path = os.path.join(OUT, name + ".ogg")
        if os.path.exists(path):
            os.remove(path)
        aud.Sound.buffer(y.reshape(-1, 1).copy(), RATE).write(path, RATE, 1, aud.FORMAT_FLOAT32, aud.CONTAINER_OGG, aud.CODEC_VORBIS, 96000)
        total += len(y) / RATE
        print(f"VOICE {len(y) / RATE:5.2f}s peak {np.abs(y).max():.2f} {name} {os.path.getsize(path) // 1024}KB {text[:70]}")
    keep = {key(w, t) + ".ogg" for w, t in lines}
    print("UNUSED", [f for f in os.listdir(OUT) if f.endswith(".ogg") and f not in keep])
    print(f"DONE {len(todo)} spoken, {len(lines)} lines, {total:.0f}s")


main()
