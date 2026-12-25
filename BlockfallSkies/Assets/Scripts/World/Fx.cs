using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>All explosions, smoke, tracers and flares, drawn by five shared particle systems.</summary>
    public class Fx : MonoBehaviour
    {
        public static Fx I { get; private set; }
        public static bool Rain; private ParticleSystem _smoke, _fire, _spark, _tracer, _glow, _debris, _rain;
        private readonly List<Light> _lights = new(); private readonly List<float> _lightPower = new(); private int _nextLight;
        private class Flare { public Vector3 P, V; public float T, Life; public Vector3 Last; }
        private class Burn { public Transform On; public Vector3 P; public float T, Size, Next; }
        private readonly List<Flare> _flares = new(); private readonly List<Burn> _burns = new();

        private void Awake()
        {
            I = this;
            _smoke = Make("Smoke", Models.FxMat(0, false, Color.white, true), 3500, .35f, 2.6f); _fire = Make("Fire", Models.FxMat(0, true, Color.white * 2.2f), 1200, .45f, 1.9f);
            _spark = Make("Sparks", Models.FxMat(2, true, Color.white * 6f), 1200, 1f, .3f, true); _tracer = Make("Tracers", Models.FxMat(2, true, Color.white * 7f), 900, 1f, 1f, true, .012f);
            _glow = Make("Glow", Models.FxMat(1, true, Color.white * 4f), 700, .6f, .6f);
            var dm0 = new Material(Shader.Find("BlockfallSkies/Surface")); dm0.SetFloat("_VCol", 1f); _debris = Make("Debris", dm0, 3000, 1f, .55f); var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); var dr = _debris.GetComponent<ParticleSystemRenderer>(); dr.renderMode = ParticleSystemRenderMode.Mesh; dr.mesh = cube.GetComponent<MeshFilter>().sharedMesh; Destroy(cube);
            var dm = _debris.main; dm.gravityModifier = 1.4f; dm.startRotation3D = true; var rot = _debris.rotationOverLifetime; rot.enabled = true; rot.separateAxes = true; rot.x = new ParticleSystem.MinMaxCurve(-6f, 6f); rot.y = new ParticleSystem.MinMaxCurve(-6f, 6f); rot.z = new ParticleSystem.MinMaxCurve(-6f, 6f);
            _rain = Make("Rain", Models.FxMat(2, false, new Color(.62f, .72f, .85f, .30f)), 1500, 1f, 1f, true, .035f);
            for (int i = 0; i < 5; i++) { var l = new GameObject("FlashLight").AddComponent<Light>(); l.transform.SetParent(transform); l.type = LightType.Point; l.enabled = false; _lights.Add(l); _lightPower.Add(0f); }
        }

        private ParticleSystem Make(string n, Material mat, int max, float s0, float s1, bool stretch = false, float velScale = .03f)
        {
            var go = new GameObject(n); go.transform.SetParent(transform); var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var m = ps.main; m.loop = false; m.playOnAwake = false; m.maxParticles = max; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startSpeed = 0f;
            var e = ps.emission; e.enabled = false; var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(n == "Fire" ? new Color(.7f, .25f, .1f) : Color.white, 1f) }, n == "Tracers" ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, .9f), new GradientAlphaKey(0f, 1f) } : new[] { new GradientAlphaKey(n == "Smoke" ? .3f : 1f, 0f), new GradientAlphaKey(1f, .08f), new GradientAlphaKey(0f, 1f) });
            col.color = g; var sz = ps.sizeOverLifetime; sz.enabled = !(n == "Tracers"); sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, s0, 0f, (s1 - s0) * 2f), new Keyframe(1f, s1)));
            if (n == "Smoke" || n == "Sparks") { var lv = ps.limitVelocityOverLifetime; lv.enabled = true; lv.drag = n == "Smoke" ? 1.4f : .6f; lv.limit = 9999f; lv.dampen = 0f; }
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.maxParticleSize = 5f;
            if (stretch) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = velScale; r.lengthScale = 1f; }
            return ps;
        }

        private static void Emit(ParticleSystem ps, Vector3 p, Vector3 v, float size, float life, Color c) =>
            ps.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = size, startLifetime = life, startColor = c, rotation = Random.Range(0f, 360f), applyShapeToPosition = false }, 1);

        public static void Smoke(Vector3 p, Vector3 v, float size, float life, Color c) { if (I != null) Emit(I._smoke, p, v, size, life, c); }
        public static void Fire(Vector3 p, Vector3 v, float size, float life) { if (I != null) Emit(I._fire, p, v, size, life, new Color(1f, .62f, .25f)); }
        public static void Glow(Vector3 p, float size, float life, Color c) { if (I != null) Emit(I._glow, p, Vector3.zero, size, life, c); }
        public static void Tracer(Vector3 p, Vector3 v, float life, Color c, float width = .5f) { if (I != null) I._tracer.Emit(new ParticleSystem.EmitParams { position = p, velocity = v, startSize = width, startLifetime = life, startColor = c }, 1); }

        public static void Sparks(Vector3 p, int n, float speed, Vector3 drift = default)
        { if (I != null) for (int i = 0; i < n; i++) Emit(I._spark, p, drift + Random.onUnitSphere * speed * Random.Range(.4f, 1f), Random.Range(.08f, .2f), Random.Range(.25f, .7f), new Color(1f, .75f, .4f)); }

        /// <summary>size is the fireball radius in metres.</summary>
        public static void Explosion(Vector3 p, float size, Vector3 drift = default, bool sound = true)
        {
            if (I == null) return;
            Glow(p, size * 7f, .22f, new Color(1f, .8f, .5f));
            for (int i = 0; i < 12; i++) Fire(p + Random.insideUnitSphere * size * .4f, drift * .35f + Random.onUnitSphere * size * 1.1f, size * Random.Range(.9f, 1.6f), Random.Range(.45f, 1f));
            for (int i = 0; i < 12; i++) { float g = Random.Range(.10f, .22f); Smoke(p + Random.insideUnitSphere * size * .6f, drift * .3f + Random.onUnitSphere * size * .9f + Vector3.up * size * .35f, size * Random.Range(1.1f, 1.9f), Random.Range(2.2f, 4.6f), new Color(g, g, g, .85f)); }
            Sparks(p, 22, size * 7f, drift * .3f); for (int i = 0; i < 16; i++) Emit(I._debris, p + Random.insideUnitSphere * size * .4f, drift * .5f + Random.onUnitSphere * size * Random.Range(1.5f, 4f) + Vector3.up * size, Mathf.Clamp(size * Random.Range(.05f, .17f), .3f, 3.5f), Random.Range(1.6f, 3.2f), new Color(.12f, .12f, .13f));
            I.Flash(p, size * 26f, size * size * 160f + 2000f); if (sound) Sfx.At(Sfx.Clip.Explosion, p, Mathf.Clamp01(.35f + size * .03f), size > 14f ? .7f : Random.Range(.9f, 1.15f));
        }

        /// <summary>Loose voxels thrown from a hit.</summary>
        public static void Blocks(Vector3 p, int n, float size, Vector3 drift, Color c, float speed)
        {
            if (I == null) return; for (int i = 0; i < n; i++) { float k = Random.Range(.65f, 1.2f); Emit(I._debris, p + Random.insideUnitSphere * size, drift + Random.onUnitSphere * speed * Random.Range(.3f, 1f), size * Random.Range(.5f, 1.1f), Random.Range(1.4f, 3f), new Color(c.r * k, c.g * k, c.b * k)); }
        }

        public static void Splash(Vector3 p, float size)
        {
            for (int i = 0; i < 14; i++) Smoke(p + Random.insideUnitSphere * size * .3f, new Vector3(Random.Range(-1f, 1f) * size * .5f, Random.Range(.8f, 3f) * size, Random.Range(-1f, 1f) * size * .5f), size * Random.Range(.6f, 1.1f), Random.Range(1.2f, 2.4f), new Color(.85f, .92f, .96f, .7f));
            Sfx.At(Sfx.Clip.Explosion, p, .35f, .55f);
        }

        public static void Flares(Vector3 p, Vector3 v) => I?._flares.Add(new Flare { P = p, Last = p, V = v, Life = Random.Range(2.6f, 3.6f) });
        public static void Burning(Vector3 p, float size, float seconds, Transform on = null) => I?._burns.Add(new Burn { P = p, Size = size, T = seconds, On = on });
        /// <summary>Puts out fixed fires inside a volume, used when the building under them falls.</summary>
        public static void Quench(Bounds v) { v.Expand(6f); I?._burns.RemoveAll(b => b.On == null && v.Contains(b.P)); }
        public static void ClearAll() { Wreckage.ClearAll(); if (I == null) return; I._flares.Clear(); I._burns.Clear(); foreach (var ps in new[] { I._smoke, I._fire, I._spark, I._tracer, I._glow, I._debris, I._rain }) ps.Clear(); }

        /// <summary>Nearest burning flare to a point, used to decoy missiles.</summary>
        public static bool NearestFlare(Vector3 p, float range, out Vector3 pos)
        {
            pos = default; if (I == null) return false; float best = range * range; bool hit = false;
            foreach (var f in I._flares) { float d = (f.P - p).sqrMagnitude; if (d < best) { best = d; pos = f.P; hit = true; } }
            return hit;
        }

        private void Flash(Vector3 p, float range, float power) { int i = _nextLight++ % _lights.Count; _lights[i].transform.position = p; _lights[i].range = range; _lights[i].color = new Color(1f, .66f, .35f); _lights[i].enabled = true; _lightPower[i] = power; }

        private void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            if (Rain) { var pl = GameLoopManager.Instance.Player; Transform c = CameraRig.Instance.Cam.transform; Vector3 v = new(6f, -62f, 3f); for (int i = 0; i < 9; i++) _rain.Emit(new ParticleSystem.EmitParams { position = c.position + pl.Velocity * .35f + Random.insideUnitSphere * 75f + Vector3.up * 18f, velocity = v, startSize = .09f, startLifetime = .7f, startColor = Color.white }, 1); }
            for (int i = 0; i < _lights.Count; i++) if (_lights[i].enabled) { _lightPower[i] *= Mathf.Exp(-7f * dt); _lights[i].intensity = _lightPower[i]; if (_lightPower[i] < 30f) _lights[i].enabled = false; }
            for (int i = _flares.Count - 1; i >= 0; i--)
            {
                var f = _flares[i]; f.T += dt; f.V += Vector3.down * 9.8f * dt; f.V *= Mathf.Exp(-1.1f * dt); f.P += f.V * dt;
                float k = 1f - f.T / f.Life; Glow(f.P, 9f * Mathf.Sqrt(Mathf.Max(0f, k)), .07f, new Color(1f, .82f, .5f));
                if ((f.P - f.Last).sqrMagnitude > 9f) { f.Last = f.P; Smoke(f.P, Random.insideUnitSphere, 2.4f, 2.8f, new Color(.95f, .9f, .82f, .4f)); }
                if (f.T >= f.Life) _flares.RemoveAt(i);
            }
            for (int i = _burns.Count - 1; i >= 0; i--)
            {
                var b = _burns[i]; b.T -= dt; b.Next -= dt; if (b.T <= 0f) { _burns.RemoveAt(i); continue; }
                if (b.Next > 0f) continue; b.Next = .14f; Vector3 p = b.On != null ? b.On.position : b.P;
                Fire(p + Random.insideUnitSphere * b.Size * .4f, Vector3.up * b.Size * .9f, b.Size, .7f); Smoke(p + Vector3.up * b.Size, new Vector3(4f, b.Size * 1.1f, 2f), b.Size * 1.5f, 5f, new Color(.09f, .085f, .08f, .75f));
            }
        }
    }
}
