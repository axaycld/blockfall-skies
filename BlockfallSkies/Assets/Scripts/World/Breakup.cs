using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BlockfallSkies
{
    /// <summary>A big block structure coming apart: chunks let go one after another, tumble, burn and fall.</summary>
    public class Breakup : MonoBehaviour
    {
        private class Bit { public Transform T; public Vector3 V, W; public float At, Size, Puff; }
        private readonly List<Bit> _bits = new(); private float _t;
        public float Gravity = 11f, Drag = .02f, Trail = 1f;

        /// <summary>Cuts a set of boxes into chunks. Boxes with the same key stay together, and look exactly as they did in one piece.</summary>
        public static Breakup Cut(List<(Vector3 p, Vector3 s, Quaternion q)> boxes, Func<Vector3, int> key, Func<int, Material> mat)
        {
            var b = new GameObject("Breakup").AddComponent<Breakup>(); var groups = new Dictionary<int, List<(Vector3 p, Vector3 s, Quaternion q)>>(); foreach (var x in boxes) { int k = key(x.p); if (!groups.TryGetValue(k, out var l)) groups[k] = l = new(); l.Add(x); }
            foreach (var (k, l) in groups)
            {
                Vector3 c = Vector3.zero; foreach (var x in l) c += x.p; c /= l.Count; var local = new List<(Vector3, Vector3, Quaternion)>(); foreach (var x in l) local.Add((x.p - c, x.s, x.q)); var mesh = BoxMesh.Build(local);
                b._bits.Add(new Bit { T = Models.AddMesh(b.transform, "Chunk", mesh, mat(k), c, Vector3.one, true).transform, At = float.MaxValue, Size = Mathf.Min(mesh.bounds.extents.magnitude, 260f) });
            }
            return b;
        }

        /// <summary>Sets when each chunk lets go, counted from now, and how it is thrown. Chunks already falling are left alone.</summary>
        public void Release(Func<Vector3, float> when, Func<Vector3, Vector3> push, float spin = 14f)
        { foreach (var b in _bits) { float at = _t + when(b.T.position); if (b.At <= _t || at >= b.At) continue; b.At = at; b.V = push(b.T.position); b.W = Random.onUnitSphere * Random.Range(.3f, 1f) * spin; } }

        /// <summary>Puts a fire light on the first few chunks, so the wreck is lit by its own burning.</summary>
        public void Burn(int n, float range, float power) { for (int i = 0; i < _bits.Count && n > 0; i += Mathf.Max(1, _bits.Count / 9), n--) { var l = new GameObject("FireLight").AddComponent<Light>(); l.transform.SetParent(_bits[i].T, false); l.transform.localPosition = new Vector3(0f, 0f, -_bits[i].Size); l.type = LightType.Point; l.range = range; l.intensity = power; l.color = new Color(1f, .5f, .2f); } }

        private void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return; _t += dt;
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i]; if (_t < b.At) continue; b.V += Vector3.down * (Gravity * dt); b.V *= 1f - Drag * dt; b.T.position += b.V * dt; b.T.Rotate(b.W * dt, Space.World); Vector3 p = b.T.position; float s = b.Size;
                if (Trail > 0f && (b.Puff -= dt) <= 0f) { b.Puff = Random.Range(.16f, .3f) / Trail; Vector3 o = p + Random.insideUnitSphere * s * .6f; Fx.Smoke(o, b.V * .25f + Vector3.up * 6f, s * Random.Range(.5f, .9f), Random.Range(2.5f, 4.5f), new Color(.09f, .085f, .085f, .7f)); if (_t - b.At < 7f) Fx.Fire(p + Random.insideUnitSphere * s * .5f, b.V * .7f, s * Random.Range(.25f, .5f), .6f); }
                float floor = World.Surface(p); if (p.y > floor) continue; if (floor < 1f) { Fx.Splash(p, Mathf.Clamp(s * .8f, 14f, 90f)); if (s > 30f) Fx.Surge(new Vector3(p.x, 0f, p.z), s * 1.2f); } else Fx.Explosion(p, Mathf.Min(40f, s * .4f)); Destroy(b.T.gameObject); _bits.RemoveAt(i);
            }
        }
    }

    /// <summary>A small flame that catches, wavers and steadies, instead of switching on.</summary>
    public class Flicker : MonoBehaviour
    {
        public float Delay, Rise = 1.4f, Power = 1f; private static readonly int Emission = Shader.PropertyToID("_Emission"), Base = Shader.PropertyToID("_BaseColor"); private static MaterialPropertyBlock _mpb; private float _t, _seed; private Renderer _r; private Light _l; private float _full; private Color _em, _bc;
        private void Awake() { _seed = Random.value * 60f; }
        private void Start() { _r = GetComponentInChildren<Renderer>(); _l = GetComponentInChildren<Light>(); if (_l != null) _full = _l.intensity; if (_r != null) { _em = _r.sharedMaterial.GetColor(Emission); _bc = _r.sharedMaterial.GetColor(Base); } Show(); }
        private void Update() { _t += Time.deltaTime; Show(); }
        private void Show()
        {
            float a = Mathf.Clamp01((_t - Delay) / Rise), n = Mathf.PerlinNoise(_seed, Time.time * 3.1f) - .5f, wild = Mathf.Lerp(1.5f, .34f, a), k = a <= 0f ? 0f : Mathf.Clamp(a * a * (3f - 2f * a) * (1f + n * wild), 0f, 1.3f) * Power; if (_l != null) _l.intensity = _full * k; if (_r == null) return; _r.enabled = k > .01f; if (!_r.enabled) return;
            _mpb ??= new MaterialPropertyBlock(); _mpb.SetColor(Emission, _em * k); _mpb.SetColor(Base, _bc * k); _r.SetPropertyBlock(_mpb);
        }
    }
}
