using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace BlockfallSkies
{
    public enum Mood { Silence, Home, Tension, Battle, Grief, Finale }

    /// <summary>
    /// The soundtrack, composed in code. One short melody runs through every piece, so the theme heard on Noor's roof is
    /// the same one that returns in the last battle.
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
            _i = this; AudioSource Src() { var s = gameObject.AddComponent<AudioSource>(); s.loop = true; s.playOnAwake = false; s.volume = 0f; s.ignoreListenerPause = true; return s; } _a = Src(); _b = Src();
            foreach (Mood m in Enum.GetValues(typeof(Mood))) if (m != Mood.Silence) _work[m] = Task.Run(() => Compose(m));
        }

        private void Update()
        {
            var gm = GameLoopManager.Instance; if (gm == null) return; Mood want = gm.State == LoopState.Lost ? Mood.Grief : _set ?? (gm.State == LoopState.Briefing || gm.State == LoopState.Won ? Mood.Home : gm.CombatActive ? Mood.Battle : Mood.Tension);
            if (want != _now && (want == Mood.Silence || Ready(want))) { _now = want; (_a, _b) = (_b, _a); if (want != Mood.Silence) { _a.clip = _clips[want]; _a.volume = 0f; _a.Play(); } }
            float dt = Time.unscaledDeltaTime, full = (_now == Mood.Battle ? .52f : .42f) * (gm.IsPaused ? .4f : 1f) * (StudioIntro.Showing ? 0f : 1f); _a.volume = Mathf.MoveTowards(_a.volume, _now == Mood.Silence ? 0f : full * Sfx.MusicVolume * Mathf.Lerp(.65f, 1f, Sfx.Duck), .45f * dt); _b.volume = Mathf.MoveTowards(_b.volume, 0f, .3f * dt); if (_b.volume <= 0f && _b.isPlaying) _b.Stop();
        }

        private bool Ready(Mood m) { if (_clips.ContainsKey(m)) return true; var w = _work[m]; if (!w.IsCompletedSuccessfully) return false; var c = AudioClip.Create(m.ToString(), w.Result.Length, 1, Rate, false); c.SetData(w.Result, 0); _clips[m] = c; _work.Remove(m); return true; }

        // -- Composition ------------------------------------------------------------------------------
        private static readonly (float at, float len, int note)[][] Theme =
        {
            new[] { (0f, 1.5f, 69), (1.5f, .5f, 71), (2f, 2f, 72) }, new[] { (0f, 1f, 71), (1f, 3f, 67) }, new[] { (0f, 1.5f, 69), (1.5f, .5f, 72), (2f, 2f, 76) }, new[] { (0f, 4f, 74) },
            new[] { (0f, 1.5f, 76), (1.5f, .5f, 77), (2f, 1f, 76), (3f, 1f, 72) }, new[] { (0f, 1f, 74), (1f, 3f, 71) }, new[] { (0f, 1.5f, 72), (1.5f, .5f, 71), (2f, 1f, 69), (3f, 1f, 67) }, new[] { (0f, 4f, 69) }
        };
        private static readonly int[][] Chords = { new[] { 57, 60, 64 }, new[] { 52, 59, 67 }, new[] { 53, 60, 65 }, new[] { 55, 59, 62 }, new[] { 48, 60, 64 }, new[] { 55, 59, 62 }, new[] { 53, 57, 60 }, new[] { 57, 60, 64 } };

        private static float[] Compose(Mood m)
        {
            float bpm = m switch { Mood.Home => 76f, Mood.Tension => 92f, Mood.Battle => 140f, Mood.Grief => 56f, _ => 152f }, beat = 60f / bpm; int bars = m == Mood.Grief ? 8 : 16; var d = new float[(int)(bars * 4 * beat * Rate)]; var rng = new System.Random(7); float N() => (float)rng.NextDouble() * 2f - 1f;
            static float Hz(int n) => 440f * Mathf.Pow(2f, (n - 69) / 12f);
            void Add(float at, float len, Func<float, float> f) { int s = (int)(at * beat * Rate), n = (int)(len * Rate); for (int i = 0; i < n; i++) d[(s + i) % d.Length] += f(i / (float)Rate); }
            void Pad(float at, float beats, int note, float v) { float h = Hz(note) * 6.28318f, l = beats * beat + .5f; Add(at, l, t => v * Mathf.Min(1f, t / .5f) * Mathf.Min(1f, (l - t) / .5f) * (Mathf.Sin(h * t) + .5f * Mathf.Sin(h * 1.004f * t) + .28f * Mathf.Sin(2f * h * t) + .12f * Mathf.Sin(3f * h * t))); }
            void Piano(float at, int note, float v, float ring = 2.4f) { float h = Hz(note) * 6.28318f; Add(at, ring, t => v * Mathf.Min(1f, t * 180f) * Mathf.Exp(-t * 2.1f) * Mathf.Min(1f, (ring - t) * 4f) * (Mathf.Sin(h * t) + .42f * Mathf.Sin(2f * h * t) * Mathf.Exp(-t * 2f) + .2f * Mathf.Sin(3f * h * t) * Mathf.Exp(-t * 5f) + .07f * Mathf.Sin(5.02f * h * t) * Mathf.Exp(-t * 9f))); }
            void Brass(float at, float beats, int note, float v) { float h = Hz(note) * 6.28318f, l = beats * beat; Add(at, l, t => { float e = Mathf.Min(1f, t / .05f) * Mathf.Min(1f, (l - t) / .06f), s = 0f; for (int k = 1; k <= 6; k++) s += Mathf.Sin(h * k * (t + .0006f * Mathf.Sin(33f * t))) / k; return v * e * s; }); }
            void Bass(float at, float beats, int note, float v) { float h = Hz(note) * 6.28318f, l = beats * beat; Add(at, l, t => v * Mathf.Min(1f, t * 120f) * Mathf.Exp(-t * 4f) * Mathf.Min(1f, (l - t) * 60f) * (Mathf.Sin(h * t) + .5f * Mathf.Sin(2f * h * t) + .3f * Mathf.Sin(3f * h * t))); }
            void Kick(float at, float v) => Add(at, .3f, t => v * Mathf.Sin(6.28318f * (48f * t + 7f * (1f - Mathf.Exp(-t * 28f)))) * Mathf.Exp(-t * 13f));
            void Snare(float at, float v) => Add(at, .22f, t => v * (.7f * N() + .4f * Mathf.Sin(1200f * t)) * Mathf.Exp(-t * 20f));
            void Hat(float at, float v) => Add(at, .05f, t => v * N() * Mathf.Exp(-t * 90f));
            for (int b = 0; b < bars; b++)
            {
                float o = b * 4f; var c = Chords[b % 8]; var tune = Theme[b % 8]; bool second = b >= 8;
                switch (m)
                {
                    case Mood.Home: foreach (int n in c) Pad(o, 4f, n, .045f); for (int i = 0; i < 8; i++) Piano(o + i * .5f, c[i % 3] + (i % 4 == 3 ? 12 : 0), .07f); if (second || b < 4) foreach (var (at, len, note) in tune) { Piano(o + at, note, .2f); if (second) Pad(o + at, len, note - 12, .03f); } break;
                    case Mood.Grief: foreach (int n in c) Pad(o, 4f, n - 12, .05f); Piano(o, c[0] - 12, .12f, 4f); foreach (var (at, _, note) in tune) Piano(o + at, note, .2f, 3.6f); break;
                    case Mood.Tension: Pad(o, 4f, c[0] - 12, .09f); Pad(o, 4f, c[0] - 5, .035f); for (int i = 0; i < 8; i++) Bass(o + i * .5f, .5f, c[0] - 12 + (i == 7 ? 1 : 0), i % 4 == 0 ? .16f : .08f); if (b % 4 == 2) foreach (var (at, _, note) in tune) Piano(o + at, note, .1f); if (b % 2 == 1) Kick(o + 3.5f, .3f); break;
                    default:
                        bool fin = m == Mood.Finale; for (int i = 0; i < 16; i++) { Bass(o + i * .25f, .25f, c[0] - 12 + (i % 8 == 6 ? 12 : i % 8 == 7 ? 7 : 0), .15f); Hat(o + i * .25f, i % 4 == 2 ? .09f : .045f); } for (int i = 0; i < 4; i++) Kick(o + i, .4f); Snare(o + 1f, .22f); Snare(o + 3f, .22f); if (b % 4 == 3) for (int i = 0; i < 4; i++) Snare(o + 3f + i * .25f, .16f);
                        foreach (int n in c) { Brass(o, 1.4f, n, .035f); Brass(o + 1.5f, .4f, n, .03f); Brass(o + 2.5f, 1.3f, n, .03f); if (fin) Pad(o, 4f, n + 12, .03f); } if (b >= 4 || fin) foreach (var (at, len, note) in tune) { Brass(o + at, len * .95f, note, fin ? .085f : .055f); if (fin && second) Brass(o + at, len * .95f, note + 12, .035f); } break;
                }
            }
            float peak = .01f; foreach (float x in d) peak = Mathf.Max(peak, Mathf.Abs(x)); for (int i = 0; i < d.Length; i++) d[i] = (float)Math.Tanh(d[i] / peak * 1.4f) * .85f; return d;
        }
    }
}
