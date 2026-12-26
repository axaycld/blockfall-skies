using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>
    /// Every sound in the game, synthesised in the background at startup so no audio files are needed. One-shots have several
    /// takes, far blasts arrive late and muffled, and nearby aircraft are heard flying past.
    /// </summary>
    public class Sfx : MonoBehaviour
    {
        public enum Clip { Jet, Prop, Wind, Gun, Missile, Explosion, Lock, Warning, Radio, Hit, Kill, Click, Flare, FarBoom, Burner, Rain, Thunder, Splash, Crumble, Assemble, Energy, Whoosh, EnemyJet, Rotor, Voice }
        public static Sfx I { get; private set; }
        private const int Rate = 32000;
        private readonly Dictionary<Clip, AudioClip[]> _clips = new(); private readonly List<(Clip c, bool stereo, Task<float[][]> t)> _work = new(); private readonly Dictionary<Clip, float> _last = new();
        private AudioSource _engine, _burner, _wind, _rain, _alarm, _voice, _speech; private readonly List<AudioSource> _ui = new(); private readonly List<Shot> _pool = new(); private readonly List<Pass> _passes = new(); private int _nextUi; private Clip _engineKind; private float _burn;
        private class Shot { public AudioSource S; public AudioLowPassFilter F; public float Until; }
        private class Pass { public AudioSource S; public Transform On; public EnemyCraft Craft; public float Dist = -1f, Quiet; }

        // -- Volume ----------------------------------------------------------------------------------
        public static float MusicVolume = 1f, EffectsVolume = 1f, RadioVolume = 1f;
        public static void SaveVolumes() { PlayerPrefs.SetFloat("bfs.vol.music", MusicVolume); PlayerPrefs.SetFloat("bfs.vol.fx", EffectsVolume); PlayerPrefs.SetFloat("bfs.vol.radio", RadioVolume); PlayerPrefs.Save(); }

        /// <summary>1 when the radio is quiet, lower while someone speaks. Music and engines make room for the voice.</summary>
        public static float Duck { get; private set; } = 1f;

        private void Awake()
        {
            I = this; MusicVolume = PlayerPrefs.GetFloat("bfs.vol.music", 1f); EffectsVolume = PlayerPrefs.GetFloat("bfs.vol.fx", 1f); RadioVolume = PlayerPrefs.GetFloat("bfs.vol.radio", 1f); Compose();
            AudioSource Src(bool loop, float spatial, float near = 90f) { var go = new GameObject("Audio"); go.transform.SetParent(transform); var s = go.AddComponent<AudioSource>(); s.loop = loop; s.playOnAwake = false; s.spatialBlend = spatial; s.dopplerLevel = 0f; s.minDistance = near; s.maxDistance = 6000f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.volume = 0f; return s; }
            _engine = Src(true, 0f); _burner = Src(true, 0f); _wind = Src(true, 0f); _rain = Src(true, 0f); _alarm = Src(true, 0f); _voice = Src(false, 0f); _voice.volume = 1f; _speech = Src(false, 0f); _speech.priority = 0; _engine.priority = _voice.priority = _alarm.priority = 0;
            for (int i = 0; i < 12; i++) { var u = Src(false, 0f); u.volume = 1f; _ui.Add(u); } for (int i = 0; i < 18; i++) { var s = Src(false, 1f); _pool.Add(new Shot { S = s, F = s.gameObject.AddComponent<AudioLowPassFilter>() }); } for (int i = 0; i < 5; i++) _passes.Add(new Pass { S = Src(true, 1f, 38f) });
        }

        private static AudioClip Pick(Clip c) => I != null && I._clips.TryGetValue(c, out var a) ? a[UnityEngine.Random.Range(0, a.Length)] : null;

        /// <summary>A sound in the world. Distance dulls it and delays it; far explosions become a low rumble.</summary>
        public static void At(Clip c, Vector3 p, float vol = 1f, float pitch = 1f)
        {
            if (I == null || CameraRig.Instance == null) return; float d = Vector3.Distance(CameraRig.Instance.Cam.transform.position, p), gap = c switch { Clip.Hit => .07f, Clip.Assemble or Clip.Energy or Clip.Splash => .12f, _ => .025f };
            if (I._last.TryGetValue(c, out float was) && Time.unscaledTime - was < gap) return; I._last[c] = Time.unscaledTime; if (c == Clip.Explosion && d > 2500f) { c = Clip.FarBoom; vol *= 1.5f; } var clip = Pick(c); if (clip == null) return;
            Shot best = null; foreach (var s in I._pool) if (best == null || s.Until < best.Until) best = s; float wait = Mathf.Min(d / 2000f, .6f); if (d < 60f) wait = 0f; best.Until = Time.unscaledTime + wait + clip.length / Mathf.Max(.2f, pitch);
            var a = best.S; a.Stop(); a.transform.position = p; a.minDistance = c == Clip.Explosion ? 250f : c == Clip.FarBoom ? 600f : 90f; a.clip = clip; a.volume = Mathf.Min(1f, vol) * EffectsVolume * Mathf.Lerp(.6f, 1f, Duck); a.pitch = pitch * UnityEngine.Random.Range(.95f, 1.05f); best.F.cutoffFrequency = Mathf.Lerp(16000f, 700f, Mathf.Pow(Mathf.Clamp01(d / 3200f), .55f)); a.PlayDelayed(wait);
        }

        public static void Ui(Clip c, float vol = .5f, float pitch = 1f) { var clip = Pick(c); if (clip == null) return; int from = c == Clip.Gun ? 0 : 4, n = c == Clip.Gun ? 4 : I._ui.Count - 4; var s = I._ui[from + I._nextUi++ % n]; for (int i = 0; i < n && c != Clip.Gun && s.isPlaying; i++) s = I._ui[from + I._nextUi++ % n]; s.pitch = pitch; s.PlayOneShot(clip, vol * EffectsVolume * Mathf.Lerp(.6f, 1f, Duck)); }

        private void Loop(AudioSource s, Clip c) { var clip = Pick(c); if (clip != null && (s.clip != clip || !s.isPlaying)) { s.clip = clip; s.Play(); } }

        /// <summary>In a cutscene the player's engine is only as loud as the camera is close, and a parked aircraft is silent.</summary>
        private static float Away()
        {
            var gm = GameLoopManager.Instance; if (gm == null || !gm.InCutscene || CameraRig.Instance == null) return 1f; if (gm.Player.OnGround && gm.Player.Speed < 5f) return 0f;
            float d = Vector3.Distance(CameraRig.Instance.Cam.transform.position, gm.Player.transform.position); return d > 600f ? 0f : Mathf.Clamp01(60f / d);
        }

        /// <summary>power 0..1; called every frame by the flight controller, zero to silence. burn is the afterburner, 0..1.</summary>
        public static void Engine(bool prop, float power, float airspeed, float burn = 0f)
        {
            if (I == null) return; var kind = prop ? Clip.Prop : Clip.Jet; var e = I._engine; if (I._engineKind != kind) { I._engineKind = kind; e.Stop(); } I.Loop(e, kind); I.Loop(I._burner, Clip.Burner); I.Loop(I._wind, Clip.Wind); I._burn = Mathf.MoveTowards(I._burn, burn, 2.5f * Time.unscaledDeltaTime);
            float k = 1f - Mathf.Exp(-5f * Time.unscaledDeltaTime), v = EffectsVolume * Mathf.Lerp(.55f, 1f, Duck) * Away(); void To(AudioSource s, float vol) => s.volume = Mathf.Lerp(s.volume, vol * v, k);
            To(e, power <= 0f ? 0f : .14f + .18f * power); e.pitch = Mathf.Lerp(e.pitch, .75f + .55f * power, k); To(I._burner, power <= 0f ? 0f : .34f * I._burn); I._burner.pitch = .85f + .2f * I._burn; float gust = Mathf.PerlinNoise(Time.unscaledTime * .55f, 4f); To(I._wind, (.20f + .20f * gust) * airspeed); I._wind.pitch = .75f + .5f * airspeed + .16f * gust;
        }

        public static void Alarm(bool on, float pitch = 1f) { if (I == null) return; I._alarm.pitch = pitch; I._alarm.volume = .26f * EffectsVolume; if (on) I.Loop(I._alarm, Clip.Warning); else if (I._alarm.isPlaying) I._alarm.Stop(); }

        // -- Every frame -----------------------------------------------------------------------------
        private void Update()
        {
            for (int i = _work.Count - 1; i >= 0; i--) { var (c, stereo, t) = _work[i]; if (!t.IsCompleted) continue; _work.RemoveAt(i); if (t.IsFaulted) { Debug.LogException(t.Exception); continue; } var a = new AudioClip[t.Result.Length]; for (int k = 0; k < a.Length; k++) { var d = t.Result[k]; int ch = stereo ? 2 : 1; a[k] = AudioClip.Create($"{c} {k}", d.Length / ch, ch, Rate, false); a[k].SetData(d, 0); } _clips[c] = a; }
            var gm = GameLoopManager.Instance; if (gm == null || CameraRig.Instance == null) return; if (CameraRig.Instance.Cam.GetComponent<MixLimiter>() == null) CameraRig.Instance.Cam.gameObject.AddComponent<MixLimiter>();
            var ds = DialogueSystem.Instance; bool voice = ds != null && ds.HasActiveLine && gm.State != LoopState.Briefing && (_speech.isPlaying || _syl.Count > 0 && _t < _syl[^1].at + .5f); Duck = Mathf.MoveTowards(Duck, voice ? 0f : 1f, (voice ? 2.2f : 1f) * Time.unscaledDeltaTime); LockTone(gm);
            Loop(_rain, Clip.Rain); _rain.volume = Mathf.MoveTowards(_rain.volume, Fx.Rain && gm.State != LoopState.Briefing ? .2f * EffectsVolume : 0f, .3f * Time.unscaledDeltaTime); Babble(ds); Passes(gm);
        }

        private bool _locked; private float _lockQuiet, _lockSecond;

        /// <summary>Two soft notes when a missile lock is gained, never a steady tone.</summary>
        private void LockTone(GameLoopManager gm)
        {
            float dt = Time.deltaTime; _lockQuiet -= dt; bool on = gm.State == LoopState.Playing && !gm.InCutscene && gm.Player != null && gm.Player.WeaponsAllowed && gm.Player.HasMissileLock;
            if (on && !_locked && _lockQuiet <= 0f) { _lockQuiet = 2f; _lockSecond = .13f; Ui(Clip.Lock, .16f); } _locked = on; if (_lockSecond > 0f && (_lockSecond -= dt) <= 0f) Ui(Clip.Lock, .16f, 1.25f);
        }

        /// <summary>Engines of the nearest aircraft and missiles, bent in pitch as they close and leave, with a rush of air at the closest point.</summary>
        private void Passes(GameLoopManager gm)
        {
            Vector3 ear = CameraRig.Instance.Cam.transform.position; float dt = Time.deltaTime; bool on = gm.State == LoopState.Playing;
            foreach (var p in _passes)
            {
                p.Quiet -= dt; if (p.On == null || !on || (p.Craft != null && !p.Craft.IsAlive) || Vector3.Distance(p.On.position, ear) > 1500f) { p.On = null; p.Craft = null; p.S.volume = Mathf.MoveTowards(p.S.volume, 0f, 3f * Time.unscaledDeltaTime); if (p.S.volume <= 0f && p.S.isPlaying) p.S.Stop(); if (on && p.S.volume <= 0f) Seek(p, gm, ear); continue; }
                float d = Vector3.Distance(p.On.position, ear), rate = p.Dist < 0f || dt <= 0f ? 0f : Mathf.Clamp((d - p.Dist) / dt, -600f, 600f); bool turned = p.Dist >= 0f && d > p.Dist && p.S.pitch > 1.04f; p.Dist = d; p.S.transform.position = p.On.position; p.S.volume = Mathf.MoveTowards(p.S.volume, .85f * EffectsVolume, 2f * dt);
                p.S.pitch = Mathf.Lerp(p.S.pitch, 1f - rate / 1100f, 1f - Mathf.Exp(-14f * dt)); if (turned && d < 170f && p.Quiet <= 0f && rate > 40f) { p.Quiet = 1.5f; At(Clip.Whoosh, p.On.position, Mathf.Clamp01(1.25f - d / 170f), UnityEngine.Random.Range(.85f, 1.15f)); }
            }
        }

        private void Seek(Pass p, GameLoopManager gm, Vector3 ear)
        {
            Transform best = null; EnemyCraft craft = null; float near = 1300f; bool Taken(Transform t) { foreach (var q in _passes) if (q.On == t) return true; return false; }
            void Try(Transform t, EnemyCraft c) { float d = Vector3.Distance(t.position, ear); if (d < near && !Taken(t)) { near = d; best = t; craft = c; } }
            foreach (var m in Missile.Inbound) if (m != null) Try(m.transform, null); foreach (var e in gm.Targets) if (e != null && e.IsAlive && e.Kind is not (CraftKind.Balloon or CraftKind.AaTurret or CraftKind.ShipPart or CraftKind.Node)) Try(e.transform, e); foreach (var w in Wingman.All) if (w != null) Try(w.transform, null);
            if (best == null) return; p.On = best; p.Craft = craft; p.Dist = -1f; p.S.pitch = 1f; p.S.transform.position = best.position; Loop(p.S, craft != null && craft.Kind == CraftKind.Helicopter ? Clip.Rotor : Clip.EnemyJet);
        }

        // -- Radio voices ----------------------------------------------------------------------------
        private readonly List<(float at, float bend, int vowel)> _syl = new(); private string _said; private float _t; private int _at; private float _tone = 1f;

        /// <summary>Each character has a pitch of their own. The Lattice and the voices it copied never rise or fall.</summary>
        private static (float pitch, float lilt) Tone(SpeakerId s) => s switch { SpeakerId.Noor => (1.5f, 1f), SpeakerId.Child => (1.58f, 1f), SpeakerId.Pip => (1.26f, 1f), SpeakerId.Varga => (.89f, .5f), SpeakerId.Drenn => (1.12f, .6f), SpeakerId.Anvil => (.67f, .7f), SpeakerId.Teo => (.8f, .8f), SpeakerId.Vale => (.75f, .6f), SpeakerId.Driver => (.84f, .7f), SpeakerId.Tower => (1f, .4f), SpeakerId.Valkyrie => (.94f, 0f), SpeakerId.Lattice => (.5f, 0f), _ => (1f, .7f) };

        private void Babble(DialogueSystem ds)
        {
            bool live = ds != null && ds.HasActiveLine; string text = live ? ds.CurrentLine.Text : null;
            _speech.volume = Mathf.MoveTowards(_speech.volume, live ? RadioVolume : 0f, (live ? 60f : 8f) * Time.unscaledDeltaTime); if (!live && _speech.volume <= 0f && _speech.isPlaying) _speech.Stop();
            if (text != _said) { _said = text; _syl.Clear(); _at = 0; _t = 0f; if (live) { var spoken = ds.CurrentLine.Voice; _speech.Stop(); if (spoken != null) { _speech.clip = spoken; _speech.volume = RadioVolume; _speech.Play(); } else Script(text, ds.CurrentLine.Speaker, ds.CurrentLine.Duration); if (Pick(Clip.Radio) is { } open) { _voice.pitch = 1f; _voice.PlayOneShot(open, .12f * RadioVolume); } } }
            _t += Time.deltaTime; if (!live) return; if (_at < _syl.Count) { if (_t < _syl[_at].at) return; var (_, bend, vowel) = _syl[_at++]; if (_clips.TryGetValue(Clip.Voice, out var v)) { _voice.pitch = _tone * bend; _voice.PlayOneShot(v[vowel % v.Length], .2f * RadioVolume); } }
        }

        /// <summary>A few soft notes as a line opens, one a word, then quiet so the words can be read. A question ends on a rise.</summary>
        private void Script(string text, SpeakerId who, float duration)
        {
            var (pitch, lilt) = Tone(who); _tone = pitch; var rng = new System.Random(text.GetHashCode()); var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries); int n = Mathf.Min(words.Length, 5); var times = new List<(float at, int end)>(); DialogueSystem.Words(text, duration, times); float t = 0f;
            for (int i = 0; i < n; i++) { bool end = i == n - 1; float bend = 1f + lilt * (end ? text.EndsWith("?") ? .12f : -.1f : .07f * ((float)rng.NextDouble() * 2f - 1f)); t = Mathf.Max(t, times[i].at); _syl.Add((t, bend, words[i].Length)); t += .15f; }
        }

        // -- Synthesis -------------------------------------------------------------------------------
        private class Syn
        {
            private readonly System.Random _r; private float _a, _b, _low, _band, _low2, _band2; public Syn(int seed) { _r = new System.Random(seed); }
            public float N() => (float)_r.NextDouble() * 2f - 1f; public float R(float a, float b) => a + (float)_r.NextDouble() * (b - a); public static float T(float f, float t) => Mathf.Sin(6.28318f * f * t);
            public float Lp(float x, float k) { _a += (x - _a) * k; return _a; } public float Lp2(float x, float k) { _b += (x - _b) * k; return _b; }
            private static float Svf(float x, float hz, float q, ref float low, ref float band) { float f = 2f * Mathf.Sin(3.14159f * Mathf.Min(hz, Rate / 7f) / Rate); low += f * band; band += f * (x - low - q * band); return band; }
            public float Bp(float x, float hz, float q) => Svf(x, hz, q, ref _low, ref _band); public float Bp2(float x, float hz, float q) => Svf(x, hz, q, ref _low2, ref _band2);
        }

        private void Compose()
        {
            float T(float f, float t) => Syn.T(f, t); float Exp(float x) => Mathf.Exp(x);
            void One(Clip c, int takes, float len, float peak, Func<Syn, Func<float, float>> make) => _work.Add((c, false, Task.Run(() => { var o = new float[takes][]; for (int k = 0; k < takes; k++) { var f = make(new Syn(100 * (int)c + k)); var d = new float[(int)(len * Rate)]; for (int i = 0; i < d.Length; i++) d[i] = f(i / (float)Rate) * Mathf.Min(1f, (d.Length - i) / 400f); o[k] = Level(d, peak); } return o; })));
            void Ring(Clip c, float len, float peak, bool stereo, Func<Syn, Func<float, float>> make) => _work.Add((c, stereo, Task.Run(() =>
            {
                int n = (int)(len * Rate), fade = len < 1f ? 0 : Rate / 4, ch = stereo ? 2 : 1; var d = new float[n * ch]; for (int s = 0; s < ch; s++) { var f = make(new Syn(100 * (int)c + s)); var raw = new float[n + fade]; for (int i = 0; i < raw.Length; i++) raw[i] = f(i / (float)Rate); for (int i = 0; i < n; i++) { float w = i < fade ? i / (float)fade : 1f; d[i * ch + s] = raw[i] * Mathf.Sqrt(w) + (i < fade ? raw[n + i] * Mathf.Sqrt(1f - w) : 0f); } } return new[] { Level(d, peak) };
            })));

            Ring(Clip.Jet, 3f, .7f, true, s => t => s.Lp2(s.Lp(s.N(), .16f), .3f) * 1.5f + .035f * T(420f, t) + .02f * T(1267f, t) + .10f * T(62f, t));
            Ring(Clip.Burner, 4f, .85f, true, s => t => { float n = s.Lp(s.N(), .05f), g = .7f + .3f * T(23f, t) * T(7f, t); return n * 2.2f * g + s.Lp2(s.N(), .3f) * .12f + .16f * T(41f, t); });
            Ring(Clip.Prop, 2f, .75f, false, s => t => { float n = s.Lp(s.N(), .06f), b = Mathf.Repeat(t * 68f, 1f); return .42f * (Exp(-b * 5f) - .2f) + .22f * T(68f, t) + .12f * T(136f, t) + n * .7f; });
            Ring(Clip.Wind, 5f, .7f, true, s => t => s.Lp(s.N(), .05f) * (1f + .3f * T(.4f, t)));
            Ring(Clip.Rain, 5f, .6f, true, s => { float drop = 0f, tone = 0f; return t => { if (s.R(0f, 1f) < .0012f) { drop = s.R(.2f, 1f); tone = s.R(1500f, 4200f); } drop *= .994f; float n = s.N(); return (n - s.Lp(n, .25f)) * .16f + s.Lp2(n, .03f) * .5f + drop * .22f * T(tone, t); }; });
            Ring(Clip.EnemyJet, 3f, .85f, false, s => t => s.Bp(s.N(), 620f, .7f) * .8f + s.Lp(s.N(), .05f) * 1.6f + .06f * T(910f, t) + .04f * T(1373f, t));
            Ring(Clip.Rotor, 2f, .85f, false, s => t => { float b = Mathf.Repeat(t * 11f, 1f); return s.Lp(s.N(), .1f) * (1.6f * Exp(-b * 7f) + .15f) + .8f * T(74f, t) * Exp(-b * 9f) + .08f * T(310f, t); });
            Ring(Clip.Warning, .24f, .5f, false, s => t => t < .13f ? (T(980f, t) + .33f * T(2940f, t)) * Mathf.Min(1f, Mathf.Min(t, .13f - t) * 400f) : 0f);

            One(Clip.Gun, 5, .22f, .9f, s => { float f = s.R(80f, 112f), k = s.R(.45f, .75f); return t => s.Lp(s.N(), k) * 1.3f * Exp(-t * 42f) + s.N() * .7f * Exp(-t * 190f) + T(f, t) * Exp(-t * 26f) + s.Bp(s.N(), 1700f, .3f) * .16f * Exp(-t * 16f); });
            One(Clip.Missile, 3, 2.2f, .9f, s => { float k = s.R(.28f, .4f); return t => (s.Lp(s.N(), k) * 1.4f + s.Bp(s.N(), 900f + 700f * Exp(-t * 2f), .5f) * .5f) * Mathf.Min(1f, t * 30f) * Exp(-t * 1.9f) + s.N() * Exp(-t * 60f) * .8f + .5f * T(70f, t) * Exp(-t * 8f); });
            One(Clip.Explosion, 6, 3.6f, .95f, s =>
            {
                float bass = s.R(38f, 56f), open = s.R(.28f, .5f), tail = s.R(1.3f, 2.1f), second = s.R(.09f, .3f), pop = 0f; return t =>
                {
                    if (s.R(0f, 1f) < .0016f * Exp(-t * .9f)) pop = s.R(.3f, 1f); pop *= .985f; float n = s.N(), body = s.Lp(n, Mathf.Lerp(open, .018f, Mathf.Clamp01(Mathf.Sqrt(t * .8f)))) * 3.2f; float hit = Exp(-t * tail) + (t > second ? .6f * Exp(-(t - second) * 4f) : 0f);
                    return (float)Math.Tanh((body * hit + n * 1.2f * Exp(-t * 70f) + 1.3f * T(bass, t + .035f * (1f - Exp(-t * 14f))) * Exp(-t * 2.6f)) * 1.5f) + pop * s.N() * .3f;
                };
            });
            One(Clip.FarBoom, 4, 4.6f, .95f, s => { float f = s.R(30f, 42f), r = s.R(1.7f, 3.1f); return t => (s.Lp2(s.Lp(s.N(), .02f), .05f) * 9f * (1f + .5f * T(r, t)) + .5f * T(f, t) * Exp(-t * 1.6f)) * Mathf.Min(1f, t * 16f) * Exp(-t * 1.05f); });
            One(Clip.Thunder, 4, 6f, .95f, s => { float a = s.R(.12f, .5f), b = s.R(.7f, 1.4f), c = s.R(1.8f, 2.8f); return t => { float roll = Exp(-t * 1.6f) + (t > a ? .8f * Exp(-(t - a) * 2.4f) : 0f) + (t > b ? .7f * Exp(-(t - b) * 1.8f) : 0f) + (t > c ? .5f * Exp(-(t - c) * 1.3f) : 0f); return s.Lp2(s.Lp(s.N(), .035f), .09f) * 6f * roll + s.Bp(s.N(), 1900f, .8f) * .5f * Exp(-t * 9f) * (.5f + .5f * T(31f, t)); }; });
            One(Clip.Splash, 4, 1.9f, .85f, s => { float f = s.R(500f, 900f); return t => s.Bp(s.N(), f + 1500f * Exp(-t * 5f), .9f) * Mathf.Min(1f, t * 60f) * Exp(-t * 2.6f) + s.Lp(s.N(), .05f) * 2f * Exp(-t * 7f); });
            One(Clip.Crumble, 3, 6f, .95f, s => { float g = 0f, f = 90f, at = 0f; return t => { if (s.R(0f, 1f) < .0011f) { g = s.R(.3f, 1f); f = s.R(55f, 240f); at = t; } g *= .9988f; float e = Mathf.Min(1f, t * 5f) * Exp(-t * .55f); return (s.Lp(s.N(), .03f) * 3.4f + s.Lp2(s.N(), .22f) * g * 1.1f + .6f * g * T(f, t - at)) * e; }; });
            One(Clip.Assemble, 4, 1.5f, .8f, s => { float g = 0f, f = 300f, at = 0f; return t => { if (s.R(0f, 1f) < .0007f + .0009f * t) { g = s.R(.4f, 1f); f = s.R(180f, 340f) * (1f + t * .7f); at = t; } g *= .9975f; return g * (T(f, t - at) + .5f * T(f * 2.76f, t - at) + .4f * s.N() * Exp(-(t - at) * 160f)) * .5f + .14f * T(90f + 60f * t, t) * Mathf.Min(1f, t * 3f) * Mathf.Min(1f, (1.5f - t) * 3f); }; });
            One(Clip.Energy, 4, 1.8f, .85f, s => { float f = s.R(420f, 700f), m = s.R(1.4f, 2.2f); return t => { float p = f / 4f * (1f - Exp(-t * 4f)) + 60f * t; return (Mathf.Sin(6.28318f * p + 3f * Exp(-t * 3f) * Mathf.Sin(6.28318f * p * m)) * .6f + s.Bp(s.N(), 3200f * Exp(-t * 1.6f) + 300f, .4f) * .35f) * Mathf.Min(1f, t * 200f) * Exp(-t * 2.7f) + .7f * T(48f, t) * Exp(-t * 4f); }; });
            One(Clip.Whoosh, 4, 1.5f, .95f, s => { float top = s.R(900f, 1500f); return t => { float x = (t - .32f) / (t < .32f ? .16f : .36f), e = Exp(-x * x); return (s.Bp(s.N(), 240f + top * e * (t < .32f ? 1f : .7f), .55f) + s.Lp(s.N(), .04f) * 2.2f) * e; }; });
            One(Clip.Hit, 5, .4f, .9f, s => { float f = s.R(140f, 210f), g = s.R(380f, 620f); return t => s.Lp(s.N(), .6f) * 1.1f * Exp(-t * 28f) + .7f * T(f, t) * Exp(-t * 15f) + .3f * T(g, t) * Exp(-t * 11f) + .15f * T(g * 2.7f, t) * Exp(-t * 18f); });
            One(Clip.Flare, 3, .7f, .85f, s => t => s.Lp(s.N(), .5f) * Exp(-t * 6f) + .7f * T(120f, t) * Exp(-t * 26f) + s.Bp(s.N(), 2600f, .5f) * .3f * Exp(-t * 4f));
            One(Clip.Lock, 1, .1f, .4f, s => t => T(1450f, t) * Mathf.Min(1f, Mathf.Min(t * 400f, (.1f - t) * 60f))); One(Clip.Radio, 3, .13f, .4f, s => t => (s.Bp(s.N(), 1900f, .6f) + .2f * T(700f, t)) * Exp(-t * 20f));
            One(Clip.Kill, 1, .5f, .4f, s => t => (T(t < .1f ? 660f : 990f, t) + .3f * T(t < .1f ? 1320f : 1980f, t)) * Exp(-t * 6f)); One(Clip.Click, 1, .05f, .4f, s => t => T(900f, t) * Exp(-t * 90f));

            // Radio notes: rounded, almost pure tones with a soft start and a short fade, nothing buzzy
            One(Clip.Voice, 3, .2f, .6f, s => { float f = s.R(292f, 300f); return t => (T(f, t) + .16f * T(2f * f, t) * Exp(-t * 14f)) * Mathf.SmoothStep(0f, 1f, t / .018f) * Exp(-t * 15f); });
        }

        private static float[] Level(float[] d, float peak) { float p = .0001f; foreach (float x in d) p = Mathf.Max(p, Mathf.Abs(x)); for (int i = 0; i < d.Length; i++) d[i] *= peak / p; return d; }
    }

    /// <summary>Last stage of the mix: eases loud moments down instead of letting them clip.</summary>
    public class MixLimiter : MonoBehaviour
    {
        private float _gain = 1f; public static float Peak, Out;
        private void OnAudioFilterRead(float[] d, int channels)
        {
            const float top = .89f; for (int i = 0; i < d.Length; i += channels) { float p = 0f; for (int c = 0; c < channels; c++) p = Math.Max(p, Math.Abs(d[i + c])); float want = p > top ? top / p : 1f; _gain = want < _gain ? want : _gain + (1f - _gain) * .00006f; for (int c = 0; c < channels; c++) d[i + c] *= _gain; if (p > Peak) Peak = p; if (p * _gain > Out) Out = p * _gain; }
        }
    }
}
