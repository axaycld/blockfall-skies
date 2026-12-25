using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Makes ordinary flight feel like moving through air: small block clouds at flying height, streaks rushing past, and spray or dust when low.</summary>
    public class AirFeel : MonoBehaviour
    {
        private const float Box = 3000f; private const int Count = 58;
        private class Puff { public Transform T; public Vector3 At, Cell; public float Height, Reach; public bool Passed, Hidden; }
        private readonly List<Puff> _puffs = new(); private float _streak, _spray, _whoosh; private Material _mat;

        private void Start()
        {
            _mat = new Material(Shader.Find("BlockfallSkies/Cloud")); _mat.SetVector("_Near", new Vector4(8f, 70f, 3f, 6f)); var root = new GameObject("LowClouds").transform; var shapes = new Mesh[5]; for (int i = 0; i < shapes.Length; i++) shapes[i] = Shape(i);
            for (int i = 0; i < Count; i++)
            {
                var t = Models.AddMesh(root, "LowCloud", shapes[i % shapes.Length], _mat, Vector3.zero, Vector3.one).transform; t.GetComponent<MeshRenderer>().receiveShadows = false; t.localRotation = Quaternion.Euler(0f, 90f * (i % 4), 0f);
                _puffs.Add(new Puff { T = t, At = new Vector3(Random.Range(0f, Box), 0f, Random.Range(0f, Box)), Height = Mathf.Lerp(260f, 900f, (i + .5f) / Count), Cell = Vector3.one * 1e9f, Reach = shapes[i % shapes.Length].bounds.extents.magnitude });
            }
        }

        /// <summary>A flat-bottomed heap of 6 m blocks, 60 to 130 m long.</summary>
        private static Mesh Shape(int seed)
        {
            const float b = 6f; var rnd = new System.Random(seed * 37 + 5); int w = 7 + rnd.Next(6), d = 4 + rnd.Next(3); var top = new int[2 * w + 3, 2 * d + 3]; float ox = seed * 13.7f;
            for (int x = -w; x <= w; x++) for (int z = -d; z <= d; z++) { float r = new Vector2(x / (w + .5f), z / (d + .5f)).magnitude, n = Mathf.PerlinNoise(ox + x * .31f, ox + z * .31f); top[x + w + 1, z + d + 1] = Mathf.Max(0, Mathf.RoundToInt((1f - r) * 4.5f + (n - .55f) * 5f)); }
            var v = new List<Vector3>(); var nm = new List<Vector3>(); var t = new List<int>();
            void Quad(Vector3 a, Vector3 c, Vector3 e, Vector3 f, Vector3 n) { int o = v.Count; v.Add(a); v.Add(c); v.Add(e); v.Add(f); for (int i = 0; i < 4; i++) nm.Add(n); t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3); }
            for (int i = 1; i <= 2 * w + 1; i++) for (int j = 1; j <= 2 * d + 1; j++)
            {
                int h = top[i, j]; if (h == 0) continue; float x = (i - w - 1.5f) * b, z = (j - d - 1.5f) * b, x1 = x + b, z1 = z + b, y = h * b; Quad(new(x, y, z), new(x, y, z1), new(x1, y, z1), new(x1, y, z), Vector3.up); Quad(new(x1, 0f, z), new(x1, 0f, z1), new(x, 0f, z1), new(x, 0f, z), Vector3.down);
                void Side(int di, int dj, float px, float pz, float qx, float qz) { float lo = top[i + di, j + dj] * b; if (lo < y) Quad(new(px, lo, pz), new(px, y, pz), new(qx, y, qz), new(qx, lo, qz), new Vector3(di, 0f, dj)); }
                Side(-1, 0, x, z1, x, z); Side(1, 0, x1, z, x1, z1); Side(0, -1, x, z, x1, z); Side(0, 1, x1, z1, x, z1);
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(nm); m.SetTriangles(t, 0); m.RecalculateBounds(); m.UploadMeshData(true); return m;
        }

        private void Update()
        {
            var gm = GameLoopManager.Instance; if (gm == null || gm.Player == null || CameraRig.Instance == null) return; Vector3 eye = CameraRig.Instance.Cam.transform.position; float dt = Time.deltaTime; bool show = gm.State != LoopState.Briefing || GameMenu.JetShot; _whoosh -= dt;
            foreach (var p in _puffs)
            {
                // The field repeats around the camera, so there is always something ahead
                Vector3 at = p.At + new Vector3(9f, 0f, 4f) * Time.time; var cell = new Vector3(Mathf.Round((eye.x - at.x) / Box), 0f, Mathf.Round((eye.z - at.z) / Box)); Vector3 q = at + cell * Box; q.y = p.Height;
                if (cell != p.Cell) { p.Cell = cell; p.Hidden = q.y < Mathf.Max(World.Surface(q), Solids.Top(q, 90f)) + 60f; p.Passed = false; }
                float dist = Vector3.Distance(q, eye), grow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Box * .5f, Box * .36f, new Vector2(q.x - eye.x, q.z - eye.z).magnitude)); bool on = show && !p.Hidden && grow > .02f; if (p.T.gameObject.activeSelf != on) p.T.gameObject.SetActive(on); if (!on) continue; p.T.position = q; p.T.localScale = Vector3.one * grow;
                bool close = dist < p.Reach + 45f; if (close && !p.Passed && _whoosh <= 0f && gm.State == LoopState.Playing && gm.Player.Speed > 90f) { _whoosh = 1.2f; Sfx.Ui(Sfx.Clip.Whoosh, .30f, .8f); gm.Shake(.22f); } p.Passed = close;
            }
            var pl = gm.Player; if (gm.State != LoopState.Playing || dt <= 0f || pl.OnGround) return; Transform j = pl.transform; float fast = Mathf.InverseLerp(60f, pl.MaxSpeed, pl.Speed); Vector3 dir = pl.Velocity.sqrMagnitude > 1f ? pl.Velocity.normalized : j.forward;
            if (!Fx.Rain) for (_streak += dt * Mathf.Lerp(16f, 85f, fast); _streak >= 1f; _streak -= 1f) { var c = Random.insideUnitCircle.normalized * Random.Range(9f, 42f); Vector3 side = Vector3.Cross(Vector3.up, dir).normalized, up = Vector3.Cross(dir, side); Fx.Air(j.position + dir * Random.Range(90f, 240f) + side * c.x + up * c.y, -dir * pl.Speed * .16f, Mathf.Lerp(.10f, .17f, fast), 1.2f, Mathf.Lerp(.35f, .8f, fast)); }
            Wake(j, dir, pl, dt);
        }

        private struct Crest { public Vector3 P, R; public float Power, Side; public int Id; }
        private readonly List<Crest> _wake = new(); private ParticleSystem _blocks; private readonly ParticleSystem.Particle[] _cubes = new ParticleSystem.Particle[4000]; private Vector3 _lastCrest; private int _crestId; private float _roar;
        private const float Gap = 2f, Lead = 27f;
        private static float Hash(int a, int b, int c) { uint h = (uint)(a * 374761393 + b * 668265263 + c * 1274126177); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xffff) / 65535f; }

        /// <summary>Low and fast over water the jet tears two walls of spray off the surface in a V. The blocks stay where they were thrown up, rise, curl outward and fall back, leaving foam behind. Over land it lifts dust.</summary>
        private void Wake(Transform j, Vector3 dir, FlightController pl, float dt)
        {
            Vector3 p = j.position, flat = Vector3.ProjectOnPlane(dir, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, flat); bool heavy = pl.IsHeavy, sea = World.Height(p.x, p.z) < 0f; float high = p.y - World.Surface(p), near = 1f - Mathf.InverseLerp(heavy ? 20f : 12f, heavy ? 80f : 50f, high), power = near * Mathf.InverseLerp(70f, 190f, pl.Speed);
            Vector3 front = p + flat * Lead; if ((front - _lastCrest).sqrMagnitude > 90000f) { _wake.Clear(); _lastCrest = front; }
            if (power > .01f) for (int n = 0; n < 40 && Vector3.ProjectOnPlane(front - _lastCrest, Vector3.up).magnitude >= Gap; n++) { _lastCrest += Vector3.ProjectOnPlane(front - _lastCrest, Vector3.up).normalized * Gap; Vector3 at = _lastCrest; if (World.Height(at.x, at.z) < -.5f) _wake.Add(new Crest { P = new Vector3(at.x, World.Surface(at), at.z), R = right, Power = power, Side = heavy ? 15f : 5.5f, Id = _crestId++ }); } else _lastCrest = front;
            Raise(front, flat, heavy);
            if (power <= .01f) return;
            if (!sea) { for (_spray += dt * 90f * power; _spray >= 1f; _spray -= 1f) { float s = Random.value < .5f ? -1f : 1f; Vector3 at = p + flat * Random.Range(2f, 20f) + right * (s * Random.Range(2f, 7f)); at.y = World.Surface(at) + .4f; Fx.Mist(at, flat * (pl.Speed * .75f) + right * (s * 14f) + Vector3.up * Random.Range(8f, 24f), Random.Range(1f, 2.4f), Random.Range(.7f, 1.2f), new Color(.56f, .48f, .36f, .42f)); } return; }
            for (_spray += dt * 130f * power; _spray >= 1f; _spray -= 1f) { float s = Random.value < .5f ? -1f : 1f; Vector3 at = p + flat * Random.Range(0f, 14f) + right * (s * Random.Range(7f, 11f)); at.y = World.Surface(at) + Random.Range(5f, 11f) * power; Fx.Mist(at, flat * (pl.Speed * .55f) + right * (s * Random.Range(8f, 20f)) + Vector3.up * Random.Range(4f, 14f), Random.Range(.25f, .7f), Random.Range(.5f, 1f), new Color(.92f, .98f, 1f, .8f)); }
            _roar -= dt; if (power > .35f && _roar <= 0f) { _roar = Random.Range(.35f, .6f); Sfx.Ui(Sfx.Clip.Splash, .16f * power, Random.Range(1.2f, 1.6f)); GameLoopManager.Instance.Shake(.18f * power); }
        }

        /// <summary>Places every block of the wake for this frame.</summary>
        private void Raise(Vector3 front, Vector3 flat, bool heavy)
        {
            if (_blocks == null) _blocks = Fx.BlockSystem("Wake", _cubes.Length); _wake.RemoveAll(c => (c.P - front).sqrMagnitude > 62500f); int n = 0; float big = heavy ? 1.7f : 1f;
            void Cube(Vector3 at, float size, Color32 c) { if (n >= _cubes.Length || size < .08f) return; _cubes[n++] = new ParticleSystem.Particle { position = at, startSize = size, startColor = c, startLifetime = 10f, remainingLifetime = 5f }; }
            foreach (var c in _wake)
            {
                float d = Vector3.ProjectOnPlane(front - c.P, Vector3.up).magnitude, rise = 1f - Mathf.Exp(-d / 9f), fall = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(42f, 115f, d)), h = 15f * big * c.Power * rise * fall * Mathf.Lerp(.6f, 1.15f, Mathf.PerlinNoise(c.Id * .23f, 3f)); float cell = .85f * big; int rows = Mathf.CeilToInt(h / cell);
                if (h > .6f) for (int s = -1; s <= 1; s += 2) for (int r = 0; r < rows; r++)
                {
                    float k = (r + .5f) / rows, q = Hash(c.Id, r, s); if (q < k * k * .8f) continue; float side = c.Side + d * .13f + k * k * h * .55f + (Hash(c.Id, r, s + 5) - .5f) * 1.6f;
                    Cube(c.P + c.R * (s * side) + Vector3.up * (r * cell) + flat * ((Hash(c.Id, r, s + 9) - .5f) * 1.4f), cell * Mathf.Lerp(1.25f, .45f, k) * (.7f + .5f * q), Color.Lerp(new Color(.60f, .85f, .93f), new Color(.98f, 1f, 1f), Mathf.Clamp01(k * 1.5f + q * .4f)));
                }
                float fade = c.Power * (1f - Mathf.InverseLerp(70f, 245f, d)); if (d < Lead * .6f) continue; float w = (c.Side * .8f + d * .05f); for (int i = 0; i < 4; i++) { float q = Hash(c.Id, i, 31); if (q > .2f + .6f * fade) continue; Cube(c.P + c.R * ((i - 1.5f) * .6f * w + (Hash(c.Id, i, 53) - .5f) * 4.5f) + Vector3.down * .35f, (.6f + 1.1f * Hash(c.Id, i, 77)) * Mathf.Sqrt(fade) * big, new Color(.90f, .97f, 1f)); }
            }
            if (n > 0 || _blocks.particleCount > 0) _blocks.SetParticles(_cubes, n);
        }
    }
}
