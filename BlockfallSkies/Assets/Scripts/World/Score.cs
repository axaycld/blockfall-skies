using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

namespace BlockfallSkies
{
    public enum Mood { Silence, Home, Tension, Battle, Grief, Finale }

    /// <summary>
    /// The soundtrack, composed in code. One short melody runs through every piece, so the theme heard on Noor's roof is
    /// the same one that returns in the last battle. In flight the music is five layers of one piece played in step, and
    /// danger decides how many are heard: open air, a pulse, drums, brass, then full alarm.
    /// </summary>
    public class Score : MonoBehaviour
    {
        private const int Rate = 22050; private static Score _i;
        private readonly Dictionary<Mood, Task<float[]>> _work = new(); private readonly Dictionary<Mood, AudioClip> _clips = new(); private AudioSource _a, _b; private Mood _now = Mood.Silence; private Mood? _set;

        /// <summary>Chooses the music until the next beat. Without it, the music follows what is happening.</summary>
        public static void Play(Mood m) { if (_i != null) _i._set = m; }
        public static void Auto() { if (_i != null) _i._set = null; }

        private void Awake()
        {
            _i = this; AudioSource Src() { var s = gameObject.AddComponent<AudioSource>(); s.loop = true; s.playOnAwake = false; s.volume = 0f; s.ignoreListenerPause = true; return s; } _a = Src(); _b = Src(); for (int l = 0; l < Layers; l++) _stems[l] = Src();
            foreach (Mood m in Enum.GetValues(typeof(Mood))) if (m is Mood.Home or Mood.Grief or Mood.Finale) _work[m] = Task.Run(() => Compose(m));
        }

        private void Update()
        {
            var gm = GameLoopManager.Instance; if (gm == null) return; Prepare(gm); Mood want = gm.State == LoopState.Lost ? Mood.Grief : _set ?? (gm.State == LoopState.Briefing || gm.State == LoopState.Won ? Mood.Home : Mood.Tension);
            bool flight = want is Mood.Tension or Mood.Battle; if (flight) want = _layers == null ? _now : Mood.Silence;
            if (want != _now && (want == Mood.Silence || Ready(want))) { _now = want; (_a, _b) = (_b, _a); if (want != Mood.Silence) { _a.clip = _clips[want]; _a.volume = 0f; _a.Play(); } }
            float dt = Time.unscaledDeltaTime, room = (gm.IsPaused ? .4f : 1f) * (StudioIntro.Showing ? 0f : 1f) * Sfx.MusicVolume * Mathf.Lerp(.65f, 1f, Sfx.Duck); _a.volume = Mathf.MoveTowards(_a.volume, _now == Mood.Silence ? 0f : (_now == Mood.Finale ? .52f : .42f) * room, .45f * dt); _b.volume = Mathf.MoveTowards(_b.volume, 0f, .3f * dt); if (_b.volume <= 0f && _b.isPlaying) _b.Stop();
            Fly(gm, flight && _layers != null, room, dt);
        }

        // -- Flight layers ----------------------------------------------------------------------------
        private const int Layers = 5; private readonly AudioSource[] _stems = new AudioSource[Layers]; private AudioClip[] _layers; private Task<float[][]> _writing; private int _chapter = int.MinValue; private float _fade;
        private static readonly float[] Enter = { -1f, .16f, .36f, .54f, .66f }, Loud = { .5f, .42f, .6f, .5f, .48f };
        /// <summary>0 is empty sky, 1 is the worst moment of a fight.</summary>
        public static float Intensity { get; private set; }

        /// <summary>Every chapter has its own key, and its own one of three pieces.</summary>
        private void Prepare(GameLoopManager gm)
        {
            if (gm.CurrentMissionNumber != _chapter && _writing == null) { _chapter = gm.CurrentMissionNumber; int c = Mathf.Abs(_chapter); _writing = Task.WhenAll(Enumerable.Range(0, Layers).Select(l => Task.Run(() => Flight(c % 3, c * 5 % 7 - 3, l)))); }
            if (_writing == null || !_writing.IsCompleted) return; if (_writing.IsFaulted) { Debug.LogException(_writing.Exception); _writing = null; return; }
            var old = _layers; _layers = new AudioClip[Layers]; for (int l = 0; l < Layers; l++) { var d = _writing.Result[l]; _layers[l] = AudioClip.Create("Flight " + l, d.Length, 1, Rate, false); _layers[l].SetData(d, 0); _stems[l].Stop(); _stems[l].clip = _layers[l]; } if (old != null) foreach (var o in old) Destroy(o); _writing = null; _fade = 0f;
        }

        private void Fly(GameLoopManager gm, bool on, float room, float dt)
        {
            float to = on ? Danger(gm) : 0f; if (_set == Mood.Battle) to = Mathf.Max(to, .6f); else if (_set == Mood.Tension) to = Mathf.Clamp(to, .25f, .5f);
            if (!gm.IsPaused) Intensity = Mathf.MoveTowards(Intensity, to, (to > Intensity ? .32f : .045f) * dt); _fade = Mathf.MoveTowards(_fade, on ? 1f : 0f, .5f * dt);
            if (_fade <= 0f) { if (_stems[0].isPlaying) foreach (var s in _stems) s.Stop(); return; }
            if (on && !_stems[0].isPlaying) { double at = AudioSettings.dspTime + .1; foreach (var s in _stems) { s.volume = 0f; s.timeSamples = 0; s.PlayScheduled(at); } }
            for (int l = 0; l < Layers; l++) { float v = l == 0 ? Mathf.Lerp(1f, .4f, (Intensity - .3f) / .4f) : Mathf.SmoothStep(0f, 1f, (Intensity - Enter[l]) / .14f); _stems[l].volume = Mathf.MoveTowards(_stems[l].volume, v * Loud[l] * _fade * room, .8f * dt); }
        }

        private static float Danger(GameLoopManager gm)
        {
            if (gm.InCutscene) return Mathf.Clamp(Intensity, .1f, .45f); var plane = gm.PlayerPlane; Vector3 me = plane.transform.position; bool armed = gm.CombatActive; float near = 0f; bool big = false;
            foreach (var e in gm.Targets)
            {
                if (e == null || !e.IsAlive || !e.Hostile || e.Kind is CraftKind.Contact or CraftKind.Lifeboat) continue; float d = Vector3.Distance(me, e.transform.position), w = Mathf.InverseLerp(1900f, 500f, d);
                if (e.Kind is CraftKind.Ace or CraftKind.Command or CraftKind.ShipPart or CraftKind.Node) big |= d < 1600f; else if (e.Kind is CraftKind.Balloon) w *= .3f; near += w;
            }
            float x = (armed ? .26f : .1f) + .4f * (1f - Mathf.Exp(-near * .42f)); if (big) x += .28f; if (Missile.Inbound.Count > 0) x += .16f; if (Time.time - plane.LastHitTime < 4f) x += .1f; if (plane.IntegrityRatio < .4f && (armed || near > .5f)) x += .14f; if (Time.time - gm.LastKillTime < 3f) x += .05f; return Mathf.Clamp01(x);
        }

        // Theme and Chords must stay above Roads, which is built from them
        private static readonly (float at, float len, int note)[][] Theme =
        {
            new[] { (0f, 1.5f, 69), (1.5f, .5f, 71), (2f, 2f, 72) }, new[] { (0f, 1f, 71), (1f, 3f, 67) }, new[] { (0f, 1.5f, 69), (1.5f, .5f, 72), (2f, 2f, 76) }, new[] { (0f, 4f, 74) },
            new[] { (0f, 1.5f, 76), (1.5f, .5f, 77), (2f, 1f, 76), (3f, 1f, 72) }, new[] { (0f, 1f, 74), (1f, 3f, 71) }, new[] { (0f, 1.5f, 72), (1.5f, .5f, 71), (2f, 1f, 69), (3f, 1f, 67) }, new[] { (0f, 4f, 69) }
        };
        private static readonly int[][] Chords = { new[] { 57, 60, 64 }, new[] { 52, 59, 67 }, new[] { 53, 60, 65 }, new[] { 55, 59, 62 }, new[] { 48, 60, 64 }, new[] { 55, 59, 62 }, new[] { 53, 57, 60 }, new[] { 57, 60, 64 } };
        private static readonly int[][][] Roads =
        {
            Chords,
            new[] { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 50, 57, 65 }, new[] { 52, 56, 59 }, new[] { 57, 60, 64 }, new[] { 58, 62, 65 }, new[] { 50, 57, 65 }, new[] { 52, 56, 64 } },
            new[] { new[] { 57, 60, 64 }, new[] { 57, 62, 65 }, new[] { 55, 59, 62 }, new[] { 52, 55, 59 }, new[] { 53, 57, 60 }, new[] { 48, 55, 64 }, new[] { 50, 57, 62 }, new[] { 52, 59, 64 } }
        };
        // Sixteen steps a bar: the bass figure as steps above the root (-1 rests), then the kick
        private static readonly int[][] Figure = { new[] { 0, -1, 0, 0, -1, 0, 0, -1, 0, -1, 0, 0, 12, -1, 7, -1 }, new[] { 0, 0, 0, -1, 0, 0, 0, -1, 0, 0, 0, -1, 7, 0, 12, 7 }, new[] { 0, -1, -1, 0, -1, -1, 0, -1, 0, -1, -1, 0, -1, -1, 10, 12 } };
        private static readonly int[][] Kicks = { new[] { 0, 4, 8, 12 }, new[] { 0, 3, 8, 11 }, new[] { 0, 6, 8, 14 } };

        /// <summary>One layer of a flight piece: 32 bars in four parts, so it takes about a minute to come round.</summary>
        private static float[] Flight(int piece, int key, int layer)
        {
            float bpm = piece == 0 ? 126f : piece == 1 ? 138f : 116f; const int bars = 32; var m = new Band(bpm, bars, 31 * piece + layer); var fig = Figure[piece];
            for (int b = 0; b < bars; b++)
            {
                float o = b * 4f; int part = b / 8; var c = System.Array.ConvertAll(Roads[piece][b % 8], n => n + key); var tune = piece == 0 ? Theme[b % 8] : null; int root = c[0] - 12; bool last = b % 8 == 7;
                switch (layer)
                {
                    case 0: m.Pad(o, 4f, root, .08f); m.Pad(o, 4f, c[1], .035f); m.Pad(o, 4f, c[2], .035f); if (part == 1) for (int i = 0; i < 4; i++) m.Piano(o + i, c[i % 3] + 12, .08f); if (part == 2) foreach (var (at, _, note) in Theme[b % 8]) if (piece == 0 || System.Array.Exists(c, n => (n - note - key) % 12 == 0)) m.Piano(o + at, note + key, .15f); if (part == 3) { m.Piano(o, c[2] + 12, .11f, 3.5f); m.Piano(o + 2.5f, c[1] + 12, .08f, 3f); } break;
                    case 1: for (int i = 0; i < 8; i++) { m.Bass(o + i * .5f, .5f, root + (last && i == 7 ? 12 : 0), i % 4 == 0 ? .2f : .12f); if (i % 2 == 1) m.Hat(o + i * .5f, .05f); } if (b % 2 == 1) m.Kick(o + 3.5f, .3f); if (part % 2 == 1) m.Piano(o + 3f, c[2], .05f); break;
                    case 2: for (int i = 0; i < 16; i++) { if (fig[i] >= 0) m.Bass(o + i * .25f, .25f, root + fig[i], .15f); m.Hat(o + i * .25f, i % 4 == 2 ? .1f : .045f); } foreach (int k in Kicks[piece]) m.Kick(o + k * .25f, .45f); if (part == 2 && b % 8 < 4) m.Snare(o + 2f, .26f); else { m.Snare(o + 1f, .24f); m.Snare(o + 3f, .24f); } if (b % 4 == 3) for (int i = 0; i < 4; i++) m.Snare(o + 3f + i * .25f, .12f + .03f * i); break;
                    case 3: foreach (int n in c) { m.Brass(o, 1.3f, n, .035f); m.Brass(o + 1.5f, .4f, n, .03f); if (part != 1) m.Brass(o + 2.5f, 1.2f, n, .03f); } if (part % 2 == 1) { if (tune != null) foreach (var (at, len, note) in tune) m.Brass(o + at, len * .95f, note + key, .06f); else { m.Brass(o, 1.9f, c[b % 2 == 0 ? 2 : 1] + 12, .055f); m.Brass(o + 2f, .9f, c[2] + 12, .05f); m.Brass(o + 3f, .9f, c[0] + (last ? 24 : 12), .05f); } } break;
                    default: for (int i = 0; i < 16; i++) m.Strings(o + i * .25f, .25f, c[(part % 2 == 0 ? i : i / 2) % 3] + 12 + (i % 8 == 6 ? 12 : 0), i % 4 == 0 ? .07f : .045f); m.Brass(o, 3.6f, root, .07f); if (b % 2 == 1) m.Brass(o + 3f, .9f, root + 1, .06f); for (int i = 0; i < 3; i++) m.Tom(o + 3f + i * .33f, .3f, 92f - 14f * i); m.Tom(o, .38f, 58f); m.Tom(o + 1.5f, .28f, 70f); break;
                }
            }
            return m.Finish(1f);
        }

        private bool Ready(Mood m) { if (_clips.ContainsKey(m)) return true; var w = _work[m]; if (!w.IsCompletedSuccessfully) return false; var c = AudioClip.Create(m.ToString(), w.Result.Length, 1, Rate, false); c.SetData(w.Result, 0); _clips[m] = c; _work.Remove(m); return true; }

        // -- Composition ------------------------------------------------------------------------------
        /// <summary>The instruments, playing into one looping buffer. Times are in beats.</summary>
        private class Band
        {
            private readonly float[] d; private readonly float beat; private readonly System.Random rng; private float N() => (float)rng.NextDouble() * 2f - 1f;
            public Band(float bpm, int bars, int seed) { beat = 60f / bpm; d = new float[(int)(bars * 4 * beat * Rate)]; rng = new System.Random(seed); }
            private static float Hz(int n) => 440f * Mathf.Pow(2f, (n - 69) / 12f);
            private void Add(float at, float len, Func<float, float> f) { int s = (int)(at * beat * Rate), n = (int)(len * Rate); for (int i = 0; i < n; i++) d[(s + i) % d.Length] += f(i / (float)Rate); }
            public void Pad(float at, float beats, int note, float v) { float h = Hz(note) * 6.28318f, l = beats * beat + .5f; Add(at, l, t => v * Mathf.Min(1f, t / .5f) * Mathf.Min(1f, (l - t) / .5f) * (Mathf.Sin(h * t) + .5f * Mathf.Sin(h * 1.004f * t) + .28f * Mathf.Sin(2f * h * t) + .12f * Mathf.Sin(3f * h * t))); }
            public void Piano(float at, int note, float v, float ring = 2.4f) { float h = Hz(note) * 6.28318f; Add(at, ring, t => v * Mathf.Min(1f, t * 180f) * Mathf.Exp(-t * 2.1f) * Mathf.Min(1f, (ring - t) * 4f) * (Mathf.Sin(h * t) + .42f * Mathf.Sin(2f * h * t) * Mathf.Exp(-t * 2f) + .2f * Mathf.Sin(3f * h * t) * Mathf.Exp(-t * 5f) + .07f * Mathf.Sin(5.02f * h * t) * Mathf.Exp(-t * 9f))); }
            public void Brass(float at, float beats, int note, float v) { float h = Hz(note) * 6.28318f, l = beats * beat; Add(at, l, t => { float e = Mathf.Min(1f, t / .05f) * Mathf.Min(1f, (l - t) / .06f), s = 0f; for (int k = 1; k <= 6; k++) s += Mathf.Sin(h * k * (t + .0006f * Mathf.Sin(33f * t))) / k; return v * e * s; }); }
            public void Bass(float at, float beats, int note, float v) { float h = Hz(note) * 6.28318f, l = beats * beat; Add(at, l, t => v * Mathf.Min(1f, t * 120f) * Mathf.Exp(-t * 4f) * Mathf.Min(1f, (l - t) * 60f) * (Mathf.Sin(h * t) + .5f * Mathf.Sin(2f * h * t) + .3f * Mathf.Sin(3f * h * t))); }
            public void Kick(float at, float v) => Add(at, .3f, t => v * Mathf.Sin(6.28318f * (48f * t + 7f * (1f - Mathf.Exp(-t * 28f)))) * Mathf.Exp(-t * 13f));
            public void Snare(float at, float v) => Add(at, .22f, t => v * (.7f * N() + .4f * Mathf.Sin(1200f * t)) * Mathf.Exp(-t * 20f));
            public void Hat(float at, float v) => Add(at, .05f, t => v * N() * Mathf.Exp(-t * 90f));
            public void Tom(float at, float v, float hz) => Add(at, .4f, t => v * (Mathf.Sin(6.28318f * (hz * t + 3f * (1f - Mathf.Exp(-t * 20f)))) + .12f * N() * Mathf.Exp(-t * 40f)) * Mathf.Exp(-t * 9f));
            public void Strings(float at, float beats, int note, float v) { float h = Hz(note) * 6.28318f, l = beats * beat * .9f; Add(at, l, t => { float s = 0f; for (int k = 1; k <= 5; k++) s += (Mathf.Sin(h * k * t) + Mathf.Sin(h * 1.006f * k * t)) / (k * 1.6f); return v * s * Mathf.Min(1f, t * 90f) * Mathf.Min(1f, (l - t) * 40f) * Mathf.Exp(-t * 3f); }); }
            public float[] Finish(float drive) { float peak = .01f; foreach (float x in d) peak = Mathf.Max(peak, Mathf.Abs(x)); for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(d[i] / peak * drive) * .85f; return d; }
        }

        private static float[] Compose(Mood m)
        {
            float bpm = m switch { Mood.Home => 76f, Mood.Grief => 56f, _ => 152f }; int bars = m == Mood.Grief ? 8 : 16; var q = new Band(bpm, bars, 7);
            for (int b = 0; b < bars; b++)
            {
                float o = b * 4f; var c = Chords[b % 8]; var tune = Theme[b % 8]; bool second = b >= 8;
                switch (m)
                {
                    case Mood.Home: foreach (int n in c) q.Pad(o, 4f, n, .045f); for (int i = 0; i < 8; i++) q.Piano(o + i * .5f, c[i % 3] + (i % 4 == 3 ? 12 : 0), .07f); if (second || b < 4) foreach (var (at, len, note) in tune) { q.Piano(o + at, note, .2f); if (second) q.Pad(o + at, len, note - 12, .03f); } break;
                    case Mood.Grief: foreach (int n in c) q.Pad(o, 4f, n - 12, .05f); q.Piano(o, c[0] - 12, .12f, 4f); foreach (var (at, _, note) in tune) q.Piano(o + at, note, .2f, 3.6f); break;
                    default:
                        for (int i = 0; i < 16; i++) { q.Bass(o + i * .25f, .25f, c[0] - 12 + (i % 8 == 6 ? 12 : i % 8 == 7 ? 7 : 0), .15f); q.Hat(o + i * .25f, i % 4 == 2 ? .09f : .045f); } for (int i = 0; i < 4; i++) q.Kick(o + i, .4f); q.Snare(o + 1f, .22f); q.Snare(o + 3f, .22f); if (b % 4 == 3) for (int i = 0; i < 4; i++) q.Snare(o + 3f + i * .25f, .16f);
                        foreach (int n in c) { q.Brass(o, 1.4f, n, .035f); q.Brass(o + 1.5f, .4f, n, .03f); q.Brass(o + 2.5f, 1.3f, n, .03f); q.Pad(o, 4f, n + 12, .03f); } foreach (var (at, len, note) in tune) { q.Brass(o + at, len * .95f, note, .085f); if (second) q.Brass(o + at, len * .95f, note + 12, .035f); } break;
                }
            }
            return q.Finish(1.4f);
        }
    }
}
