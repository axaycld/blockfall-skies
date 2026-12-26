using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>All explosions, smoke, tracers and flares, drawn by a few shared particle systems. Smoke and fire are blocky to match the world.</summary>
    public class Fx : MonoBehaviour
    {
        public static Fx I { get; private set; }
        public static bool Rain; private ParticleSystem _smoke, _fire, _spark, _tracer, _glow, _debris, _ember, _ring, _ripple, _air, _mist, _vapour;
        private readonly List<Light> _lights = new(); private readonly List<float> _lightPower = new(); private int _nextLight;
        private class Flare { public Vector3 P, V; public float T, Life; public Vector3 Last; }
        private class Burn { public Transform On; public Vector3 P; public float T, Size, Next; }
        private readonly List<Flare> _flares = new(); private readonly List<Burn> _burns = new();
        private class Chunk { public Vector3 P, V; public Vector3 Last; public float Life, Size; }
        private class Late { public Vector3 P, V; public float T, Size; public bool Smoke; }
        private readonly List<Chunk> _chunks = new(); private readonly List<Late> _late = new();

        private void Awake()
        {
            I = this;
            _smoke = Make("Smoke", Models.FxMat(0, false, Color.white, true), 3500, .35f, 2.6f); _fire = Make("Fire", Models.FxMat(6, true, Color.white * 3.2f), 1800, .5f, 1.7f);
            _ring = Make("Ring", Models.FxMat(7, true, Color.white * 1.5f), 60, .08f, 1f); _ripple = Make("Ripple", Models.FxMat(7, false, Color.white, true), 60, .1f, 1f); _ripple.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            _spark = Make("Sparks", Models.FxMat(2, true, Color.white * 6f), 1200, 1f, .3f, true); _tracer = Make("Tracers", Models.FxMat(2, true, Color.white * 7f), 900, 1f, 1f, true, .012f);
            _glow = Make("Glow", Models.FxMat(1, true, Color.white * 4f), 700, .6f, .6f);
            var dm0 = new Material(Shader.Find("BlockfallSkies/Surface")); dm0.SetFloat("_VCol", 1f); _debris = Make("Debris", dm0, 3000, 1f, .55f); var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); var dr = _debris.GetComponent<ParticleSystemRenderer>(); dr.renderMode = ParticleSystemRenderMode.Mesh; dr.mesh = cube.GetComponent<MeshFilter>().sharedMesh; Destroy(cube);
            _ember = Make("Embers", Models.FxMat(8, true, Color.white * 5f), 2200, 1f, .25f); var er = _ember.GetComponent<ParticleSystemRenderer>(); er.renderMode = ParticleSystemRenderMode.Mesh; er.mesh = dr.mesh; var drag = _ember.limitVelocityOverLifetime; drag.enabled = true; drag.drag = .9f; drag.limit = 9999f; drag.dampen = 0f;
            foreach (var (ps, pull) in new[] { (_debris, 1.4f), (_ember, .55f) })
            {
                var dm = ps.main; dm.gravityModifier = pull; dm.startRotation3D = true; var rot = ps.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true; rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            }
            gameObject.AddComponent<Rainfall>();
            _mist = Make("Spray", Models.FxMat(0, false, Color.white, true), 1800, .5f, 1.9f); var mm = _mist.main; mm.gravityModifier = 2.6f;
            _vapour = Make("Vapour", Models.FxMat(0, false, Color.white, true), 7000, .75f, 1.15f);
            _air = Make("Air", Models.FxMat(2, false, new Color(.93f, .97f, 1f, .6f)), 500, 1f, 1f, true, .3f);
            for (int i = 0; i < 5; i++) { var l = new GameObject("FlashLight").AddComponent<Light>(); l.transform.SetParent(transform); l.type = LightType.Point; l.enabled = false; _lights.Add(l); _lightPower.Add(0f); }
        }

        private ParticleSystem Make(string n, Material mat, int max, float s0, float s1, bool stretch = false, float velScale = .03f)
        {
            var go = new GameObject(n); go.transform.SetParent(transform); var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var m = ps.main; m.loop = false; m.playOnAwake = false; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startSpeed = 0f;
            var e = ps.emission; e.enabled = false; var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(n == "Embers" ? new Color(1f, .22f, .05f) : Color.white, 1f) }, n == "Tracers" ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .9f), new GradientAlphaKey(0f, 1f) } : n is "Smoke" or "Fire" ? new[] { new GradientAlphaKey(n == "Smoke" ? .3f : 1f, 0f), new GradientAlphaKey(1f, .08f), new GradientAlphaKey(.8f, .6f), new GradientAlphaKey(0f, 1f) } : new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .08f), new GradientAlphaKey(0f, 1f) });
            col.color = g; var sz = ps.sizeOverLifetime; sz.enabled = !(n == "Tracers"); sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, s0, 0f, (s1 - s0) * 2f), new Keyframe(1f, s1)));
            if (n == "Smoke" || n == "Sparks") { var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = n == "Smoke" ? 1.4f : .6f; lv.limit = 9999f; lv.dampen = 0f; }
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.maxParticleSize = 5f; if (n is "Smoke" or "Fire" or "Ring" or "Ripple" or "Spray" or "Vapour") r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV, ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX }); if (n == "Smoke") r.sortMode = ParticleSystemSortMode.Distance;
            if (stretch) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = velScale; r.lengthScale = 1f; }
            return ps;
        }

        private static void Emit(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color c) =>
            ps.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = c, rotation = ps == I._smoke || ps == I._fire || ps == I._ring || ps == I._ripple ? 0f : Random.Range(0f, 360f), applyShapeToPosition = false }, 1);

        public static void Smoke(Vector3 p, Vector3 v, float size, float life, Color c) { if (I != null) Emit(I._smoke, p, v, size, life, c); }
        public static void Fire(Vector3 p, Vector3 v, float size, float life) { if (I != null) Emit(I._fire, p, v, size, life, new Color(1f, .62f, .25f)); }
        public static void Glow(Vector3 p, float size, float life, Color c) { if (I != null) Emit(I._glow, p, Vector3.zero, size, life, c); }
        public static void Tracer(Vector3 p, Vector3 v, float life, Color c, float width = .5f) { if (I != null) I._tracer.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = width, startLifetime = life, startColor = c }, 1); }

        /// <summary>Spray or dust that keeps up with a fast aircraft.</summary>
        public static void Mist(Vector3 p, Vector3 v, float size, float life, Color c) { if (I != null) I._mist.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = c }, 1); }

        /// <summary>Lit cubes whose places are set by hand every frame.</summary>
        public static ParticleSystem BlockSystem(string name, int max)
        {
            var ps = I.Make(name, new Material(Shader.Find("BlockfallSkies/Surface")), max, 1f, 1f); ps.GetComponent<ParticleSystemRenderer>().sharedMaterial.SetFloat("_VCol", 1f); var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = I._debris.GetComponent<ParticleSystemRenderer>().mesh; r.alignment = ParticleSystemRenderSpace.World; var c = ps.colorOverLifetime; c.enabled = false; var z = ps.sizeOverLifetime; z.enabled = false; return ps;
        }

        /// <summary>One block of a vapour trail, already a little old if the aircraft passed there earlier in the frame.</summary>
        public static void Vapour(Vector3 p, float size, float life, float age, Color c) { if (I != null && life > age) I._vapour.Emit(new ParticleSystem.EmitParams { position = p, startSize = size, startLifetime = life - age, startColor = c }, 1); }

        /// <summary>A streak of air, drawn out along its velocity.</summary>
        public static void Air(Vector3 p, Vector3 v, float width, float life, float alpha) { if (I != null) I._air.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = width, startLifetime = life, startColor = new Color(1f, 1f, 1f, alpha) }, 1); }

        public static void Sparks(Vector3 p, int n, float speed, Vector3 drift = default)
        { if (I != null) for (int i = 0; i < n; i++) Emit(I._spark, p, drift + Random.onUnitSphere * speed * Random.Range(.4f, 1f), Random.Range(.08f, .2f), Random.Range(.25f, .7f), new Color(1f, .75f, .4f)); }

        /// <summary>Glowing blocks that cool from white to red as they fall.</summary>
        public static void Embers(Vector3 p, int n, float size, Vector3 drift, float speed, Color c, float life = 1.6f)
        { if (I != null) for (int i = 0; i < n; i++) Emit(I._ember, p + Random.insideUnitSphere * size, drift + Random.onUnitSphere * speed * Random.Range(.25f, 1f), size * Random.Range(.4f, 1.1f), life * Random.Range(.5f, 1.2f), c); }

        /// <summary>size is the fireball radius in metres. Flash, shock ring, fireball, a second cook-off, then burning chunks that trail smoke.</summary>
        public static void Explosion(Vector3 p, float size, Vector3 drift = default, bool sound = true)
        {
            if (I == null) return; bool big = size >= 7f;
            bool flash = Time.time - I._lastFlash > .4f; if (flash && size >= 4f) I._lastFlash = Time.time; float soft = Options.Calm ? .25f : flash ? .6f : .3f;      // a chain of blasts may light the screen at most about twice a second
            if (!Options.Calm && flash) Glow(p, size * 3.2f, .14f, new Color(1f, .9f, .74f, .7f)); Glow(p, size * 7f, .4f, new Color(1f, .62f, .28f) * soft); if (big) Emit(I._ring, p, drift * .3f, size * 6.5f, .42f, new Color(1f, .78f, .5f, .55f));
            Burst(p, size, drift, big ? 13 : 8); for (int i = 0; i < (big ? 3 : 1); i++) I._late.Add(new Late { P = p + Random.insideUnitSphere * size * .8f, V = drift * .4f, T = Random.Range(.07f, .34f), Size = size * Random.Range(.4f, .65f) });
            // Smoke follows the fire: it billows out after the flash, leans one way and climbs
            Vector3 lean = new(Random.Range(-1f, 1f), .5f, Random.Range(-1f, 1f)); for (int i = 0; i < (big ? 18 : 9); i++) I._late.Add(new Late { Smoke = true, P = p + Vector3.Scale(Random.insideUnitSphere, new Vector3(1.1f, .8f, 1.1f)) * size * .8f, V = drift * .3f + (Random.onUnitSphere * .9f + lean * Random.value * 1.1f + Vector3.up * .5f) * size, T = Random.Range(.12f, .7f), Size = size * Random.Range(.55f, 1.25f) });
            Sparks(p, 24, size * 8f, drift * .3f); Embers(p, big ? 44 : 14, Mathf.Clamp(size * .085f, .2f, 1.6f), drift * .5f + Vector3.up * size * .5f, size * 4.5f, new Color(1f, .72f, .3f));
            for (int i = 0; i < 16; i++) Emit(I._debris, p + Random.insideUnitSphere * size * .4f, drift * .5f + Random.onUnitSphere * size * Random.Range(1.5f, 4f) + Vector3.up * size, Mathf.Clamp(size * Random.Range(.05f, .17f), .3f, 3.5f), Random.Range(1.6f, 3.2f), new Color(.3f, .3f, .32f));
            if (big) for (int i = 0; i < 5 && I._chunks.Count < 70; i++) I._chunks.Add(new Chunk { P = p, Last = p, V = drift * .6f + Random.onUnitSphere * size * Random.Range(2.4f, 4.4f) + Vector3.up * size * 1.6f, Life = Random.Range(1.3f, 2.6f), Size = Mathf.Clamp(size * .16f, .9f, 3f) });
            I.Flash(p, size * 26f, (size * size * 160f + 2000f) * soft); if (sound) Sfx.At(Sfx.Clip.Explosion, p, Mathf.Clamp01(.35f + size * .03f), size > 14f ? .7f : Random.Range(.9f, 1.15f));
        }

        private static void Burst(Vector3 p, float size, Vector3 drift, int n)
        { for (int i = 0; i < n; i++) Fire(p + Random.insideUnitSphere * size * .4f, drift * .35f + Random.onUnitSphere * size * 1.2f + Vector3.up * size * .3f, size * Random.Range(.9f, 1.7f), Random.Range(.4f, .95f)); }

        /// <summary>Lattice energy letting go: cyan light, a wide ring and a shower of glowing blocks.</summary>
        public static void Energy(Vector3 p, float size, Vector3 drift = default)
        {
            if (I == null) return; Sfx.At(Sfx.Clip.Energy, p, Mathf.Clamp(.35f + size * .012f, .4f, 1f), size > 60f ? .6f : 1f); var c = new Color(.35f, .85f, 1f); Glow(p, size * 9f, .45f, c); Emit(I._ring, p, drift * .3f, size * 9f, .6f, new Color(.4f, .85f, 1f, .8f)); Embers(p, 70, Mathf.Clamp(size * .09f, .3f, 1.6f), drift * .5f, size * 5f, c, 2.4f); I.Flash(p, size * 30f, size * size * 200f + 3000f, c);
        }

        /// <summary>A round striking a wall, the ground or the sea.</summary>
        public static void Impact(Vector3 p, bool wall)
        {
            if (I == null) return;
            if (!wall && World.Height(p.x, p.z) < 0f) { p.y = .3f; for (int i = 0; i < 3; i++) Smoke(p, new Vector3(Random.Range(-1f, 1f), 9f + i * 5f, Random.Range(-1f, 1f)), 1.3f + i * .4f, .8f, new Color(.85f, .93f, .97f, .8f)); Emit(I._ripple, p, Vector3.zero, 5f, .8f, new Color(.9f, .97f, 1f, .4f)); return; }
            if (wall) Sfx.At(Sfx.Clip.Hit, p, .35f, .8f); Sparks(p, 5, 20f); Smoke(p, Random.onUnitSphere * 3f + Vector3.up * 5f, 2.6f, 1.3f, wall ? new Color(.5f, .47f, .43f, .7f) : new Color(.36f, .30f, .22f, .7f)); Embers(p, 2, .14f, Vector3.zero, 9f, new Color(1f, .75f, .35f), .5f);
        }

        /// <summary>Loose voxels thrown from a hit.</summary>
        public static void Blocks(Vector3 p, int n, float size, Vector3 drift, Color c, float speed)
        {
            if (I == null) return; for (int i = 0; i < n; i++) { float k = Random.Range(.65f, 1.2f); Emit(I._debris, p + Random.insideUnitSphere * size, drift + Random.onUnitSphere * speed * Random.Range(.3f, 1f), size * Random.Range(.5f, 1.1f), Random.Range(1.4f, 3f), new Color(c.r * k, c.g * k, c.b * k)); }
        }

        public static void Splash(Vector3 p, float size)
        {
            for (int i = 0; i < 14; i++) Smoke(p + Random.insideUnitSphere * size * .3f, new Vector3(Random.Range(-1f, 1f) * size * .5f, Random.Range(.8f, 3f) * size, Random.Range(-1f, 1f) * size * .5f), size * Random.Range(.6f, 1.1f), Random.Range(1.2f, 2.4f), new Color(.85f, .92f, .96f, .7f));
            if (I != null) { Emit(I._ripple, new Vector3(p.x, .4f, p.z), Vector3.zero, size * 5f, 1.8f, new Color(.9f, .97f, 1f, .5f)); Blocks(p, 26, size * .05f, Vector3.up * size * 1.5f, new Color(.75f, .88f, .95f), size * 1.3f); }
            Sfx.At(Sfx.Clip.Splash, p, Mathf.Clamp(size * .04f, .3f, 1f), size > 24f ? .75f : 1f);
        }

        /// <summary>A tower of white water thrown up by something huge, about this many metres high, which hangs and then falls back.</summary>
        public static void Column(Vector3 p, float height)
        {
            // Spray falls at 25 m/s2, so this launch speed carries the middle of the tower to the height asked for
            if (I == null) return; float v = Mathf.Sqrt(51f * height), air = 2f * v / 25.5f; for (int i = 0; i < 46; i++) { float k = i / 45f; var q = Random.insideUnitCircle; Vector3 o = new(q.x, 0f, q.y); Mist(p + o * height * .12f, Vector3.up * v * Mathf.Lerp(.3f, 1.05f, k) + o * v * Mathf.Lerp(.5f, .16f, k), height * Mathf.Lerp(.3f, .13f, k) * Random.Range(.8f, 1.2f), Mathf.Max(1.6f, air * Mathf.Lerp(.55f, 1.05f, k)), new Color(.96f, .99f, 1f, 1f)); }
            Blocks(p + Vector3.up * 4f, 30, height * .03f, Vector3.up * v * .55f, new Color(.8f, .9f, .97f), v * .4f);
        }

        /// <summary>A ring of white water racing outward over the sea.</summary>
        public static void Surge(Vector3 p, float size)
        {
            if (I == null) return; p.y = 1f; for (int i = 0; i < 44; i++) { float a = (i + Random.value) / 44f * Mathf.PI * 2f; Vector3 o = new(Mathf.Cos(a), 0f, Mathf.Sin(a)); Smoke(p + o * size * .5f, o * size * Random.Range(.7f, 1.1f) + Vector3.up * size * Random.Range(.08f, .3f), size * Random.Range(.16f, .3f), Random.Range(2f, 3.6f), new Color(.86f, .93f, .97f, .6f)); }
            for (int i = 0; i < 3; i++) Emit(I._ripple, new Vector3(p.x, .5f + i * .1f, p.z), Vector3.zero, size * (3f + i * 2f), 2.6f + i, new Color(.9f, .97f, 1f, .5f));
        }

        public static void Flares(Vector3 p, Vector3 v) => I?._flares.Add(new Flare { P = p, Last = p, V = v, Life = Random.Range(2.6f, 3.6f) });
        public static void Burning(Vector3 p, float size, float seconds, Transform on = null) => I?._burns.Add(new Burn { P = p, Size = size, T = seconds, On = on });
        /// <summary>Puts out fixed fires inside a volume, used when the building under them falls.</summary>
        public static void Quench(Bounds v) { v.Expand(6f); I?._burns.RemoveAll(b => b.On == null && v.Contains(b.P)); }
        public static void ClearAll() { Wreckage.ClearAll(); if (I == null) return; I._flares.Clear(); I._burns.Clear(); I._chunks.Clear(); I._late.Clear(); foreach (var ps in new[] { I._smoke, I._fire, I._spark, I._tracer, I._glow, I._debris, I._ember, I._ring, I._ripple }) ps.Clear(); }

        /// <summary>Nearest burning flare to a point, used to decoy missiles.</summary>
        public static bool NearestFlare(Vector3 p, float range, out Vector3 pos)
        {
            pos = default; if (I == null) return false; float best = range * range; bool hit = false;
            foreach (var f in I._flares) { float d = (f.P - p).sqrMagnitude; if (d < best) { best = d; pos = f.P; hit = true; } }
            return hit;
        }

        private float _lastFlash = -9f;
        private void Flash(Vector3 p, float range, float power, Color? c = null) { int i = _nextLight++ % _lights.Count; _lights[i].transform.position = p; _lights[i].range = range; _lights[i].color = c ?? new Color(1f, .66f, .35f); _lights[i].enabled = true; _lightPower[i] = power; }

        private void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            for (int i = 0; i < _lights.Count; i++) if (_lights[i].enabled) { _lightPower[i] *= Mathf.Exp(-7f * dt); _lights[i].intensity = _lightPower[i]; if (_lightPower[i] < 30f) _lights[i].enabled = false; }
            for (int i = _late.Count - 1; i >= 0; i--) { var l = _late[i]; if ((l.T -= dt) > 0f) continue; _late.RemoveAt(i); if (l.Smoke) { float g = Random.Range(.3f, .58f); Smoke(l.P, l.V, l.Size, Random.Range(1.8f, 4.6f), new Color(g, g * .95f, g * .9f, .85f)); continue; } Glow(l.P, l.Size * 6f, .12f, new Color(1f, .7f, .35f)); Burst(l.P, l.Size, l.V, 6); Embers(l.P, 8, Mathf.Clamp(l.Size * .07f, .15f, .8f), l.V, l.Size * 5f, new Color(1f, .72f, .3f)); }
            for (int i = _chunks.Count - 1; i >= 0; i--)
            {
                var k = _chunks[i]; k.Life -= dt; k.V += Vector3.down * 16f * dt; k.V *= Mathf.Exp(-.35f * dt); k.P += k.V * dt; if (k.Life <= 0f || k.P.y < 1f) { _chunks.RemoveAt(i); continue; }
                float s = Mathf.Clamp01(k.Life), gap = k.Size * .9f; if ((k.P - k.Last).sqrMagnitude < gap * gap) continue; Fire(k.P, k.V * .7f, k.Size * 1.5f * s, .22f); for (int n = 0; n < 8 && (k.P - k.Last).sqrMagnitude > gap * gap; n++) { k.Last = Vector3.MoveTowards(k.Last, k.P, gap); Smoke(k.Last, Random.insideUnitSphere * 1.5f, k.Size * (.9f + s), Random.Range(.9f, 1.7f), new Color(.36f, .34f, .32f, .75f)); }
            }
            for (int i = _flares.Count - 1; i >= 0; i--)
            {
                var f = _flares[i]; f.T += dt; f.V += Vector3.down * 9.8f * dt; f.V *= Mathf.Exp(-1.1f * dt); f.P += f.V * dt;
                float k = 1f - f.T / f.Life; Glow(f.P, 9f * Mathf.Sqrt(Mathf.Max(0f, k)), .07f, new Color(1f, .82f, .5f));
                if ((f.P - f.Last).sqrMagnitude > 9f) { f.Last = f.P; Smoke(f.P, Random.insideUnitSphere, 2.4f, 2.8f, new Color(.95f, .9f, .82f, .4f)); }
                if (Random.value < 14f * dt) Embers(f.P, 1, .22f, f.V * .6f, 5f, new Color(1f, .88f, .6f), 1f);
                if (f.T >= f.Life) _flares.RemoveAt(i);
            }
            for (int i = _burns.Count - 1; i >= 0; i--)
            {
                var b = _burns[i]; b.T -= dt; b.Next -= dt; if (b.T <= 0f) { _burns.RemoveAt(i); continue; }
                if (b.Next > 0f) continue; b.Next = .14f; Vector3 p = b.On != null ? b.On.position : b.P;
                if (Random.value < .6f) Embers(p, 1, .3f, new Vector3(3f, b.Size * 2.2f, 1f), 5f, new Color(1f, .65f, .25f), 2f); Fire(p + Random.insideUnitSphere * b.Size * .4f, Vector3.up * b.Size * .9f, b.Size, .7f); Smoke(p + Vector3.up * b.Size, new Vector3(4f, b.Size * 1.1f, 2f), b.Size * 1.5f, 5f, new Color(.27f, .255f, .24f, .8f));
            }
        }
    }
}
