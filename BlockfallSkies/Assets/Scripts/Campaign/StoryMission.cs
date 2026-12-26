using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BlockfallSkies
{
    /// <summary>What the player has done so far. Kept between sessions.</summary>
    public static class Story
    {
        public const int Chapters = 10;
        private static bool Get(string k, bool d) => PlayerPrefs.GetInt("bfs." + k, d ? 1 : 0) == 1;
        private static void Put(string k, int v) { PlayerPrefs.SetInt("bfs." + k, v); PlayerPrefs.Save(); }
        public static bool Done(int chapter) => Get("done" + chapter, false);
        public static void Finish(int chapter) => Put("done" + chapter, 1);
        /// <summary>First chapter not finished yet.</summary>
        public static int Next { get { for (int i = 1; i <= Chapters; i++) if (!Done(i)) return i; return 1; } }
        /// <summary>Chapter 4: the carrier's lifeboats were left alone.</summary>
        public static bool Mercy { get => Get("mercy", true); set => Put("mercy", value ? 1 : 0); }
        /// <summary>Chapter 9: who was reached in time.</summary>
        public static bool AnvilFlies { get => Get("anvil", true); set => Put("anvil", value ? 1 : 0); }
        public static bool FerrySafe { get => Get("ferry", true); set => Put("ferry", value ? 1 : 0); }
        public static int Number(string k, int d) => PlayerPrefs.GetInt("bfs." + k, d);
        public static void SetNumber(string k, int v) => Put(k, v);
        public static void Clear() { for (int i = 1; i <= Chapters; i++) PlayerPrefs.DeleteKey("bfs.done" + i); foreach (var k in new[] { "mercy", "anvil", "ferry", "salvage", "hull", "crates" }) PlayerPrefs.DeleteKey("bfs." + k); PlayerPrefs.Save(); }
    }

    /// <summary>
    /// A chapter built from numbered beats. Each beat is set up in one place, whether it is reached by playing or
    /// restored from a checkpoint, and cutscene shots are timed from the lines being spoken.
    /// </summary>
    public abstract class StoryMission : MissionBase
    {
        private readonly List<(float t, Action a)> _cues = new(); private readonly List<float> _starts = new(); private int _fired, _gen; protected int Beat;

        /// <summary>World state shared by the whole chapter: light, ships, scenery.</summary>
        protected abstract void Dress();
        protected abstract void Enter(int beat);
        protected virtual void Run(int beat, float t) { }

        protected sealed override void OnBegin() { Setup(); Dress(); Go(0); }
        protected sealed override void OnRestore(MissionCheckpoint cp) { foreach (var p in Props) if (p != null) Destroy(p); Props.Clear(); foreach (var w in Wingmen) if (w != null) Destroy(w.gameObject); Wingmen.Clear(); OnCleanup(); Setup(); Dress(); Go(cp.BeatIndex); }
        private static void Setup() { Pl.SetCargoHandling(false); Gm.PlayerPlane.BuildFighter(); Gm.PlayerPlane.Guarded = false; Pl.MissilesJammed = false; }

        protected sealed override void Tick()
        {
            int gen = _gen; float t = Seq.BeatElapsed;
            while (_fired < _cues.Count && t >= _cues[_fired].t) { var a = _cues[_fired++].a; a(); if (gen != _gen || !Active) return; }
            Run(Beat, t);
        }

        protected void Go(int beat, bool save = false) { Cam.Hold(); _gen++; _cues.Clear(); _starts.Clear(); _fired = 0; Step = 0; Beat = beat; if (save) { Checkpoint(beat); Gm.PlayerPlane.Repair(7f); } Enter(beat); }
        protected void Cut(string title = "") { Missile.ClearAll(); Seq.SetBeat(Beat, MissionMode.Cutscene, title); }
        protected void Fight(string objective) { Seq.SetBeat(Beat, MissionMode.Combat, objective); Cam.Chase(); }
        protected void Unarmed(string objective) { Seq.SetBeat(Beat, MissionMode.Play, objective); Cam.Chase(); }

        // -- Timing ---------------------------------------------------------------------------------
        protected void Cue(float t, Action a) { int i = _cues.Count; while (i > _fired && _cues[i - 1].t > t) i--; _cues.Insert(i, (t, a)); }
        /// <summary>Start time of a line in the latest Talk.</summary>
        protected float At(int line) => _starts[Mathf.Min(line, _starts.Count - 1)];
        protected void On(int line, Action a) => Cue(At(line), a);

        /// <summary>Plays an exchange, each line held long enough to read. Returns the beat time at which it ends.</summary>
        protected float Talk(params (SpeakerId who, string text)[] lines)
        {
            float t = Seq.BeatIndex == Beat ? Seq.BeatElapsed : 0f; _starts.Clear();
            for (int i = 0; i < lines.Length; i++) { float d = Mathf.Max(2f, 1.1f + .052f * lines[i].text.Length); _starts.Add(t); t += d; if (i == 0) Radio.ClearAndPlay(lines[i].who, lines[i].text, d); else Radio.Enqueue(lines[i].who, lines[i].text, d); }
            return t;
        }

        // -- Flying and staging -----------------------------------------------------------------------
        protected static void Fly(Vector3 p, float yaw, float speed = -1f) => Pl.ResetFlight(p, Quaternion.Euler(0f, yaw, 0f), speed);
        protected static Vector3 Ahead(float dist, float side = 0f, float up = 0f) { Vector3 f = Vector3.ProjectOnPlane(Ptf.forward, Vector3.up).normalized; return Ptf.position + f * dist + Vector3.Cross(Vector3.up, f) * side + Vector3.up * up; }
        protected static void Citadels(float alert) { foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetAlert(alert); }

        protected GameObject Prop(string model, Vector3 p, float yaw = 0f, Livery l = Livery.Civil, float scale = 1f)
        {
            var g = new GameObject(model); g.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f)); Models.Spawn(model, g.transform, l).transform.localScale *= scale; if (scale == 1f) LandingGear.Dress(g, model, l); Props.Add(g); return g;
        }

        protected GameObject Person(Vector3 p, float yaw, string coat, string hair = "#1C1614", string skin = "#8A5A3C", bool lamp = false) { var g = Figure.Spawn(p, yaw, coat, hair, skin, lamp); Props.Add(g); return g; }

        /// <summary>The lamp Anvil keeps burning beside the strip, with someone standing by it.</summary>
        protected static readonly Vector3 LampSpot = new(27f, World.RunwayY, -1500f);
        /// <summary>A soft light carried above an aircraft so its shape reads at night.</summary>
        protected static void KeyLight(Transform on) { if (on.Find("KeyLight") != null) return; var l = new GameObject("KeyLight").AddComponent<Light>(); l.transform.SetParent(on, false); l.transform.localPosition = new Vector3(8f, 13f, 12f); l.type = LightType.Point; l.range = 60f; l.intensity = 900f; l.color = new Color(.75f, .86f, 1f); }
        protected static void Unlight(Transform on) { var l = on != null ? on.Find("KeyLight") : null; if (l != null) { l.name = "Spent"; Destroy(l.gameObject); } }
        protected void Lamp(Vector3 p) => Props.Add(Figure.Lantern(p));

        protected List<EnemyCraft> Pack(CraftKind kind, string name, int n, Vector3 centre, float spread, float hp, float roam = 900f)
        {
            var l = new List<EnemyCraft>(); for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; var e = Add(kind, n > 1 ? $"{name} {i + 1}" : name, centre + new Vector3(Mathf.Cos(a) * spread, i % 3 * 45f, Mathf.Sin(a) * spread), hp); e.Home = centre; e.Roam = roam; l.Add(e); } return l;
        }

        protected Wingman Mate(string name) => Wingmen.Find(w => w != null && w.name == "Wingman_" + name);

        protected static string RockHint => Pl.ActiveInput switch { InputDeviceType.Gamepad => "left stick: left, then right", InputDeviceType.Touch => "stick: left, then right", _ => "A, then D" };
    }

    /// <summary>Block people and the storm lantern, for cutscenes on the ground.</summary>
    public static class Figure
    {
        private static Mesh Cube => Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        private static Material Flat(string hex) { var m = new Material(Models.Mat("Concrete")); m.SetColor("_BaseColor", Palette.Hex(hex)); m.SetFloat("_Panel", 0f); m.SetFloat("_Wear", 0f); return m; }

        public static GameObject Spawn(Vector3 pos, float yaw, string coat, string hair, string skin, bool lamp)
        {
            var g = new GameObject("Person"); g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f)); var who = g.AddComponent<Actor>(); Transform Joint(string n, Transform on, Vector3 p) { var j = new GameObject(n).transform; j.SetParent(on, false); j.position = g.transform.TransformPoint(p); return j; }
            Transform body = who.Body = Joint("Body", g.transform, Vector3.zero), head = who.Head = Joint("Head", body, new(0f, 1.5f, 0f)); var at = body; Transform On(string hex, Vector3 p, Vector3 s) { var m = Models.AddMesh(at, "Part", Cube, Flat(hex), at.InverseTransformPoint(g.transform.TransformPoint(p)), s, true).transform; return m; } void Part(string hex, Vector3 p, Vector3 s) => On(hex, p, s);
            for (int i = 0; i < 2; i++) { float s = i * 2 - 1; at = who.Leg[i] = Joint("Leg", g.transform, new(s * .13f, .84f, 0f)); Part("#2A2E36", new(s * .13f, .42f, 0f), new(.2f, .84f, .24f)); Part("#15171A", new(s * .13f, .07f, .05f), new(.22f, .14f, .36f)); at = who.Arm[i] = Joint("Arm", body, new(s * .37f, 1.4f, .02f)); Part(coat, new(s * .37f, 1.12f, .02f), new(.16f, .62f, .2f)); Part(skin, new(s * .37f, .76f, .02f), new(.14f, .12f, .16f)); } at = body;
            Part(coat, new(0f, 1.16f, 0f), new(.56f, .66f, .34f)); Part("#D8D2C4", new(0f, 1.46f, .02f), new(.4f, .1f, .36f)); Part("#2A2620", new(0f, .87f, 0f), new(.57f, .07f, .35f)); at = head; Part(skin, new(0f, 1.66f, 0f), new(.36f, .36f, .34f)); Part(hair, new(0f, 1.82f, -.01f), new(.4f, .14f, .42f)); for (int i = 0; i < 2; i++) { float s = i * .16f - .08f; Part("#F1E9DC", new(s, 1.68f, .172f), new(.085f, .075f, .01f)); who.Eye[i] = On("#120E0C", new(s * .95f, 1.677f, .18f), new(.045f, .065f, .01f)); Part(hair, new(s, 1.74f, .175f), new(.095f, .022f, .012f)); } Part(skin, new(0f, 1.625f, .185f), new(.05f, .06f, .04f)); who.Mouth = On("#4A211B", new(0f, 1.555f, .174f), new(.12f, .024f, .01f)); Part(hair, new(0f, 1.67f, -.17f), new(.38f, .3f, .08f));
            if (lamp) { var l = Lantern(g.transform.TransformPoint(.46f, .3f, .22f)); l.transform.SetParent(g.transform, true); var glow = l.GetComponentInChildren<Light>(); glow.transform.position = g.transform.TransformPoint(.7f, 1.5f, 2.2f); glow.intensity = 9f; } return g;
        }

        public static GameObject Lantern(Vector3 pos)
        {
            var g = new GameObject("Lantern"); g.transform.position = pos; Models.AddMesh(g.transform, "Base", Cube, Models.Mat("Dark"), new(0f, .06f, 0f), new(.34f, .12f, .34f), true); Models.AddMesh(g.transform, "Glass", Cube, Models.Mat("EmWarm"), new(0f, .3f, 0f), new(.24f, .36f, .24f)); Models.AddMesh(g.transform, "Cap", Cube, Models.Mat("Dark"), new(0f, .53f, 0f), new(.36f, .1f, .36f), true);
            var l = new GameObject("Glow").AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = new(0f, 4.2f, 0f); l.type = LightType.Point; l.range = 26f; l.intensity = 34f; l.color = new Color(1f, .72f, .38f); return g;
        }
    }

    /// <summary>Moves a block person: breathing, blinking, looking about, talking in time with the radio, walking and holding someone.</summary>
    public class Actor : MonoBehaviour
    {
        public Transform Body, Head, Mouth; public readonly Transform[] Arm = new Transform[2], Leg = new Transform[2], Eye = new Transform[2];
        /// <summary>Whose lines move this mouth.</summary>
        public SpeakerId? Voice; public Vector2 Gaze; public float Hold, Wave; private float _seed, _hold, _wave, _stride, _phase, _blink = 2f, _yaw, _pace; private Vector2 _gaze; private Vector3 _to; private bool _go, _turn;
        private void Start() { _seed = Random.value * 50f; if (!_turn) _yaw = transform.eulerAngles.y; }
        public void Walk(Vector3 to, float pace = 1.25f) { _to = to; _pace = pace; _go = true; Vector3 d = to - transform.position; d.y = 0f; if (d.sqrMagnitude > .01f) Face(Quaternion.LookRotation(d).eulerAngles.y); }
        public void Face(float yaw) { _yaw = yaw; _turn = true; }
        public Vector3 Eyes => transform.TransformPoint(0f, 1.66f, 0f);

        private void Update()
        {
            float dt = Time.deltaTime, t = Time.time + _seed; if (dt <= 0f) return; transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.Euler(0f, _yaw, 0f), 150f * dt); float left = 0f; if (_go) { Vector3 d = _to - transform.position; left = d.magnitude; if (left < .02f) _go = false; else transform.position += d.normalized * Mathf.Min(left, _pace * Mathf.Clamp(left * 1.6f, .25f, 1f) * dt); }
            _stride = Mathf.MoveTowards(_stride, _go ? Mathf.Clamp01(left * 1.4f) : 0f, 3f * dt); _phase += _pace * 4.6f * dt; _hold = Mathf.MoveTowards(_hold, Hold, 1.1f * dt); _wave = Mathf.MoveTowards(_wave, Wave, 2f * dt); float hold = Mathf.SmoothStep(0f, 1f, _hold), up = Mathf.SmoothStep(0f, 1f, _wave), step = Mathf.Sin(_phase) * _stride, sway = Mathf.Sin(t * .55f) * (1f - _stride);
            Body.localPosition = new Vector3(0f, .012f * Mathf.Sin(t * 1.8f) + .03f * Mathf.Abs(Mathf.Cos(_phase)) * _stride, 0f); Body.localRotation = Quaternion.Euler(3f * _stride + 5f * hold, 0f, 1.1f * sway);
            for (int i = 0; i < 2; i++) { float s = i * 2 - 1; Leg[i].localRotation = Quaternion.Euler(s * 30f * step, 0f, 0f); Arm[i].localRotation = Quaternion.Slerp(Quaternion.Euler(-s * 24f * step + 2f * Mathf.Sin(t * .9f + i), 0f, s * (3f + Mathf.Sin(t * .7f))), Quaternion.Euler(i == 0 ? -96f : -72f, -s * 34f, 0f), hold); if (i == 1 && up > 0f) Arm[i].localRotation = Quaternion.Slerp(Arm[i].localRotation, Quaternion.Euler(0f, 0f, 150f + 20f * Mathf.Sin(t * 8f)), up); }
            _gaze = Vector2.Lerp(_gaze, Gaze, 1f - Mathf.Exp(-3f * dt)); bool speak = Voice.HasValue && DialogueSystem.Instance.HasActiveLine && DialogueSystem.Instance.CurrentLine.Speaker == Voice; float say = speak ? DialogueSystem.Instance.Speech : 0f;
            Head.localRotation = Quaternion.Euler(_gaze.y + 2f * Mathf.Sin(t * .7f) + 3f * say * Mathf.Sin(t * 5f) + 10f * hold, _gaze.x + 4f * Mathf.Sin(t * .43f) * (1f - hold), 1.6f * Mathf.Sin(t * .9f) + 13f * hold); Mouth.localScale = new Vector3(.12f - .03f * say, .024f + .05f * say * (.6f + .4f * Mathf.Sin(t * 21f)), .01f);
            if ((_blink -= dt) < -.12f) _blink = Random.Range(1.8f, 5f); float open = _blink < 0f ? .1f : 1f - .75f * hold; foreach (var e in Eye) e.localScale = new Vector3(.045f, .065f * open, .01f);
        }
    }

    /// <summary>Small signs of life for a figure: it breathes, shifts its weight, looks about, and can wave.</summary>
    public class Life : MonoBehaviour
    {
        public Transform Head, Arm; public bool Wave; public Vector2 Gaze; private Vector3 _home; private float _seed, _wave; private Vector2 _gaze;
        private void Start() { _home = transform.position; _seed = Random.value * 50f; }
        private void Update()
        {
            float t = Time.time + _seed, dt = Time.deltaTime; _wave = Mathf.MoveTowards(_wave, Wave ? 1f : 0f, 2.4f * dt); float up = Mathf.SmoothStep(0f, 1f, _wave); transform.position = _home + Vector3.up * (up * .07f * Mathf.Abs(Mathf.Sin(t * 5.2f)) + .008f * Mathf.Sin(t * 1.9f));
            _gaze = Vector2.Lerp(_gaze, Gaze, 1f - Mathf.Exp(-2f * dt)); if (Head != null) Head.localRotation = Quaternion.Euler(_gaze.y + 3f * Mathf.Sin(t * .7f), _gaze.x + 6f * Mathf.Sin(t * .43f), 2f * Mathf.Sin(t * .9f)); if (Arm != null) Arm.localRotation = Quaternion.Euler(0f, 0f, -up * (152f + 24f * Mathf.Sin(t * 10.4f)));
        }
    }

    /// <summary>Makes a capital ship something to fear: red light under the hull, searchlights, a rumble, and cloud torn off it as it comes through the deck.</summary>
    public class Dread : MonoBehaviour
    {
        public float Deck; public Vector3 Drift; private readonly List<Transform> _beams = new(); private float _rumble, _flash, _puff;
        public static Dread On(GameObject ship, float deck, Vector3 drift)
        {
            var d = ship.AddComponent<Dread>(); d.Deck = deck; d.Drift = drift; foreach (float z in new[] { -230f, -80f, 80f, 230f }) { var l = new GameObject("Underlight").AddComponent<Light>(); l.transform.SetParent(ship.transform, false); l.transform.localPosition = new Vector3(0f, -95f, z); l.type = LightType.Point; l.color = new Color(1f, .16f, .07f); l.range = 330f; l.intensity = 26000f; }
            foreach (var (x, z) in new[] { (-50f, 210f), (50f, 210f), (0f, 40f), (-50f, -150f), (50f, -150f) })
            {
                var p = new GameObject("Searchlight").transform; p.SetParent(ship.transform, false); p.localPosition = new Vector3(x, -38f, z); Models.AddMesh(p, "Beam", Models.Tube(true, 34f, 4f), Models.FxMat(5, true, new Color(1f, .42f, .26f, .5f)), new Vector3(0f, -520f, 0f), new Vector3(1f, 520f, 1f)); Models.AddMesh(p, "Lamp", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), Models.Mat("EmRed"), Vector3.zero, new Vector3(11f, 6f, 11f)); d._beams.Add(p);
            }
            return d;
        }
        private void Update()
        {
            float dt = Time.deltaTime, t = Time.time; if (dt <= 0f) return; transform.position += Drift * dt; for (int i = 0; i < _beams.Count; i++) _beams[i].localRotation = Quaternion.Euler(20f * Mathf.Sin(t * .31f + i * 1.9f), 0f, 24f * Mathf.Sin(t * .24f + i * 2.7f));
            if ((_rumble -= dt) <= 0f) { _rumble = Random.Range(2.2f, 3.4f); Sfx.Ui(Sfx.Clip.FarBoom, .55f, Random.Range(.42f, .55f)); GameLoopManager.Instance.Shake(.32f); } if (Deck <= 0f) return;
            float keel = transform.position.y - 44f, top = transform.position.y + 170f; if (keel > Deck - 190f && (_flash -= dt) <= 0f) { _flash = Random.Range(.25f, .8f); Vector3 p = transform.TransformPoint(Random.Range(-90f, 90f), 0f, Random.Range(-280f, 280f)); p.y = Deck - 70f; Fx.Glow(p, Random.Range(280f, 460f), .9f, new Color(1f, .14f, .05f, .34f)); }
            if (keel > Deck || top < Deck) return; for (_puff += 26f * dt; _puff >= 1f; _puff -= 1f) { float side = Random.value < .5f ? -1f : 1f; Vector3 o = transform.TransformDirection(new Vector3(side, 0f, 0f)), p = transform.TransformPoint(side * Random.Range(30f, 108f), 0f, Random.Range(-320f, 320f)); p.y = Deck - Random.Range(30f, 90f); Fx.Smoke(p, o * 14f + Vector3.down * 16f, Random.Range(50f, 95f), Random.Range(3f, 5f), new Color(.34f, .36f, .42f, .5f)); }
        }
    }

    /// <summary>Many boxes in one mesh, for tunnels, walls and candle-lit roofs.</summary>
    public static class BoxMesh
    {
        public static Mesh Build(List<(Vector3 p, Vector3 s, Quaternion q)> boxes)
        {
            var src = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var parts = new CombineInstance[boxes.Count]; for (int i = 0; i < parts.Length; i++) parts[i] = new CombineInstance { mesh = src, transform = Matrix4x4.TRS(boxes[i].p, boxes[i].q, boxes[i].s) };
            var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.CombineMeshes(parts, true, true); var c = new Color[m.vertexCount]; Array.Fill(c, Color.white); m.colors = c; m.RecalculateBounds(); return m;
        }
    }

    /// <summary>A ship that blows apart into blocks and pulls itself back together.</summary>
    public class Regrow : MonoBehaviour
    {
        private readonly List<(Transform t, Vector3 home, Vector3 far)> _bits = new(); private float _t, _length, _extent, _clank; private GameObject _model;
        public static Regrow Start(GameObject ship, float length, Vector3 extents)
        {
            var r = ship.AddComponent<Regrow>(); r._length = length; r._extent = extents.magnitude; r._model = ship.transform.GetChild(0).gameObject; r._model.SetActive(false); var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            for (int i = 0; i < 260; i++) { float side = Random.value < .5f ? -1f : 1f; var h = new Vector3(side * Random.Range(.35f, 1f) * extents.x, Random.Range(-1f, 1f) * extents.y, Random.Range(-1f, 1f) * extents.z); var b = Models.AddMesh(ship.transform, "Block", cube, Models.Mat(i % 9 == 0 ? "EmCyan" : i % 4 == 0 ? "Paint2" : "Paint", Livery.Korrin), h, Vector3.one * Random.Range(10f, 28f), true).transform; r._bits.Add((b, h, h * Random.Range(1.5f, 3f) + Random.insideUnitSphere * 130f + Vector3.down * 40f)); }
            return r;
        }
        private void Update()
        {
            _t += Time.deltaTime; float k = Mathf.Clamp01(_t / _length), w = k < .25f ? 1f - Mathf.Pow(1f - k / .25f, 3f) : k < .5f ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (k - .5f) / .5f);
            foreach (var (t, home, far) in _bits) { t.localPosition = Vector3.LerpUnclamped(home, far, w); t.Rotate(40f * w * Time.deltaTime, 30f * w * Time.deltaTime, 0f); if (k > .5f && Random.value < .4f * Time.deltaTime) Fx.Glow(t.position, 26f, .25f, new Color(.35f, .8f, 1f)); }
            if (k > .45f && k < 1f && (_clank -= Time.deltaTime) <= 0f) { _clank = Mathf.Lerp(.7f, .25f, k); Sfx.At(Sfx.Clip.Assemble, transform.position + Random.onUnitSphere * _extent * .5f, 1f, Random.Range(.55f, .8f)); }
            if (k < 1f) return; Sfx.At(Sfx.Clip.Hit, transform.position, 1f, .35f); foreach (var b in _bits) Destroy(b.t.gameObject); _model.SetActive(true); Destroy(this);
        }
    }

    /// <summary>A wall that assembles itself from blocks as the player nears it, with one hole left to fly through.</summary>
    public class AssemblyWall : MonoBehaviour
    {
        private readonly List<(Transform t, Vector3 home, Vector3 far)> _cells = new(); private Vector3 _gap; private float _gapR, _last, _size; private bool _solid;
        private float _clank; public bool Sealed; public Action Struck; public Vector3 Gap => transform.TransformPoint(_gap);

        public static AssemblyWall Spawn(Vector3 centre, Quaternion rot, float half, Vector2 gap, float gapR, float cell, bool round = true)
        {
            var g = new GameObject("BlockWall"); g.transform.SetPositionAndRotation(centre, rot); var w = g.AddComponent<AssemblyWall>(); w._gap = gap; w._gapR = gapR; w._size = half; var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            for (float x = -half + cell / 2f; x < half; x += cell) for (float y = -half + cell / 2f; y < half; y += cell)
            {
                var p = new Vector3(x, y, 0f); if ((round && p.magnitude > half) || ((Vector2)p - gap).magnitude < gapR + cell * .5f) continue; bool rim = ((Vector2)p - gap).magnitude < gapR + cell * 1.5f;
                var t = Models.AddMesh(g.transform, "Block", cube, Models.Mat(rim && gapR > 0f ? "EmCyan" : Random.value < .3f ? "Paint2" : "Paint", Livery.Korrin), p, new Vector3(cell * .97f, cell * .97f, cell * Random.Range(.7f, 1.2f)), true).transform; w._cells.Add((t, p, p * Random.Range(1.6f, 2.4f) + Random.insideUnitSphere * 70f));
            }
            w.Place(0f); return w;
        }

        private void Place(float k) { foreach (var (t, home, far) in _cells) { t.localPosition = Vector3.Lerp(far, home, k); t.localRotation = Quaternion.Slerp(Quaternion.Euler(70f, 40f, 20f), Quaternion.identity, k); } }

        private void Update()
        {
            var gm = GameLoopManager.Instance; if (gm.State != LoopState.Playing) return; Vector3 l = transform.InverseTransformPoint(gm.Player.transform.position); if (!_solid) { float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1250f, 480f, l.magnitude)); Place(k); if (k > .02f && (_clank -= Time.deltaTime) <= 0f) { _clank = .4f; Sfx.At(Sfx.Clip.Assemble, transform.position, .9f); } if (k >= 1f) _solid = true; }
            bool crossed = _last != 0f && Mathf.Sign(l.z) != Mathf.Sign(_last) && Mathf.Abs(l.z - _last) < 60f; _last = l.z; Vector2 at = l; if (!crossed || !gm.Player.ControlAllowed || Mathf.Abs(l.x) > _size || Mathf.Abs(l.y) > _size) return;
            if (!Sealed && (at - (Vector2)_gap).magnitude < _gapR + 9f) return; gm.PlayerPlane.DamageAtWorldPoint(gm.Player.transform.position + gm.Player.transform.forward * 5f, 5f); Shatter(); Struck?.Invoke();
        }

        public void Shatter()
        {
            Sfx.At(Sfx.Clip.Crumble, transform.position, .8f, 1.5f);
            Vector3 v = GameLoopManager.Instance.Player.Velocity * .3f; int n = 0; foreach (var c in _cells) if (n++ % 4 == 0) Fx.Blocks(c.t.position, 7, 4f, v, new Color(.22f, .23f, .26f), 45f); bool near = (GameLoopManager.Instance.Player.transform.position - transform.position).sqrMagnitude < 160f * 160f;      // flying through it must not white out the screen
            Fx.Explosion(transform.TransformPoint(_gap), near ? 9f : 26f, v, !near); if (!near) Fx.Energy(transform.position, 20f); GameLoopManager.Instance.Shake(.5f); Destroy(gameObject);
        }
    }
}
