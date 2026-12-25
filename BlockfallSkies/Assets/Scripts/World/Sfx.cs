using System;
using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Every sound in the game, synthesised at startup so no audio files are needed.</summary>
    public class Sfx : MonoBehaviour
    {
        public enum Clip { Jet, Prop, Wind, Gun, Missile, Explosion, Lock, Warning, Radio, Hit, Kill, Click, Flare }
        public static Sfx I { get; private set; }
        private const int Rate = 32000;
        private readonly Dictionary<Clip, AudioClip> _clips = new();
        private AudioSource _engine, _wind, _alarm, _ui; private readonly List<AudioSource> _pool = new(); private int _next; private Clip _engineKind;

        private void Awake()
        {
            I = this; var rng = new System.Random(3); float N() => (float)rng.NextDouble() * 2f - 1f; float T(float f, float t) => Mathf.Sin(6.28318f * f * t);
            float lp = 0f, lp2 = 0f;
            _clips[Clip.Jet] = Loop("Jet", 3f, t => { lp += (N() - lp) * .16f; lp2 += (lp - lp2) * .3f; return lp2 * 1.5f + .05f * T(420f, t) + .10f * T(62f, t); });
            _clips[Clip.Prop] = Loop("Prop", 2f, t => { lp += (N() - lp) * .06f; float b = Mathf.Repeat(t * 68f, 1f); return .42f * (Mathf.Exp(-b * 5f) - .2f) + .22f * T(68f, t) + .12f * T(136f, t) + lp * .7f; });
            _clips[Clip.Wind] = Loop("Wind", 4f, t => { lp += (N() - lp) * .05f; return lp * 1.6f; });
            _clips[Clip.Gun] = One("Gun", .16f, t => (N() * .8f + T(95f, t)) * Mathf.Exp(-t * 34f));
            _clips[Clip.Missile] = One("Missile", 1.6f, t => { lp += (N() - lp) * .35f; return lp * 1.6f * Mathf.Min(1f, t * 30f) * Mathf.Exp(-t * 2.4f); });
            _clips[Clip.Explosion] = One("Explosion", 2.6f, t => { lp += (N() - lp) * Mathf.Lerp(.35f, .02f, Mathf.Clamp01(t * 1.6f)); return (lp * 2.6f + .7f * T(46f - 9f * t, t)) * Mathf.Exp(-t * 2.3f) * Mathf.Min(1f, t * 300f); });
            _clips[Clip.Lock] = One("Lock", .1f, t => .4f * T(1450f, t) * Mathf.Min(1f, (.1f - t) * 60f)); _clips[Clip.Warning] = Loop("Warning", .24f, t => t < .13f ? .45f * Mathf.Sign(T(980f, t)) * .6f : 0f);
            _clips[Clip.Radio] = One("Radio", .12f, t => (N() * .3f + .2f * T(700f, t)) * Mathf.Exp(-t * 22f)); _clips[Clip.Hit] = One("Hit", .35f, t => (N() * .7f + .6f * T(170f, t) + .3f * T(410f, t)) * Mathf.Exp(-t * 15f));
            _clips[Clip.Kill] = One("Kill", .3f, t => .32f * T(t < .1f ? 660f : 990f, t) * Mathf.Exp(-t * 7f)); _clips[Clip.Click] = One("Click", .05f, t => .4f * T(900f, t) * Mathf.Exp(-t * 90f));
            _clips[Clip.Flare] = One("Flare", .5f, t => { lp += (N() - lp) * .5f; return lp * Mathf.Exp(-t * 7f) + .5f * T(120f, t) * Mathf.Exp(-t * 28f); });
            AudioSource Src(bool loop, float spatial) { var go = new GameObject("Audio"); go.transform.SetParent(transform); var s = go.AddComponent<AudioSource>(); s.loop = loop; s.playOnAwake = false; s.spatialBlend = spatial; s.dopplerLevel = 0f; s.minDistance = 90f; s.maxDistance = 4000f; s.rolloffMode = AudioRolloffMode.Logarithmic; return s; }
            _engine = Src(true, 0f); _wind = Src(true, 0f); _alarm = Src(true, 0f); _ui = Src(false, 0f); for (int i = 0; i < 14; i++) _pool.Add(Src(false, 1f));
            _wind.clip = _clips[Clip.Wind]; _wind.volume = 0f; _wind.Play(); _alarm.clip = _clips[Clip.Warning]; _alarm.volume = .3f; _engine.volume = 0f;
        }

        private static AudioClip One(string n, float len, Func<float, float> f) { var d = new float[(int)(len * Rate)]; for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f); var c = AudioClip.Create(n, d.Length, 1, Rate, false); c.SetData(d, 0); return c; }

        private static AudioClip Loop(string n, float len, Func<float, float> f)
        {
            int k = (int)(len * Rate), fade = Mathf.Min(k / 4, Rate / 5); if (len < 1f) fade = 0; var raw = new float[k + fade]; for (int i = 0; i < raw.Length; i++) raw[i] = f(i / (float)Rate);
            var d = new float[k]; for (int i = 0; i < k; i++) { float w = i < fade ? i / (float)fade : 1f; d[i] = Mathf.Clamp(raw[i] * w + (i < fade ? raw[k + i] * (1f - w) : 0f), -1f, 1f); }
            var c = AudioClip.Create(n, k, 1, Rate, false); c.SetData(d, 0); return c;
        }

        public static void At(Clip c, Vector3 p, float vol = 1f, float pitch = 1f) { if (I == null) return; var s = I._pool[I._next++ % I._pool.Count]; s.transform.position = p; s.clip = I._clips[c]; s.volume = vol; s.pitch = pitch; s.Play(); }
        public static void Ui(Clip c, float vol = .5f, float pitch = 1f) { if (I == null) return; I._ui.pitch = pitch; I._ui.PlayOneShot(I._clips[c], vol); }

        /// <summary>power 0..1; called every frame by the flight controller, zero to silence.</summary>
        public static void Engine(bool prop, float power, float airspeed)
        {
            if (I == null) return; var kind = prop ? Clip.Prop : Clip.Jet; var e = I._engine;
            if (I._engineKind != kind || !e.isPlaying) { I._engineKind = kind; e.clip = I._clips[kind]; e.Play(); }
            float k = 5f * Time.unscaledDeltaTime; e.volume = Mathf.Lerp(e.volume, power <= 0f ? 0f : .16f + .22f * power, k); e.pitch = Mathf.Lerp(e.pitch, .75f + .55f * power, k); I._wind.volume = Mathf.Lerp(I._wind.volume, .24f * airspeed, k); I._wind.pitch = .8f + .5f * airspeed;
        }

        public static void Alarm(bool on, float pitch = 1f) { if (I == null) return; I._alarm.pitch = pitch; if (on && !I._alarm.isPlaying) I._alarm.Play(); else if (!on && I._alarm.isPlaying) I._alarm.Stop(); }
    }
}
