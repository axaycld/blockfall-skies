using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BlockfallSkies
{
    /// <summary>Tracks which voxels of a model have been shot away. The Surface shader hides them, so the mesh itself never changes.</summary>
    public class VoxelBody
    {
        private const int Max = 32;
        private struct Part { public MeshRenderer R; public Matrix4x4 M; }
        private static readonly Dictionary<string, Vector3[]> Surfaces = new();
        private static readonly int HolesId = Shader.PropertyToID("_Holes"), InfoId = Shader.PropertyToID("_HoleInfo"), Info2Id = Shader.PropertyToID("_HoleInfo2");
        private readonly List<Part> _parts = new(); private readonly List<Vector4> _holes = new(); private readonly Transform _root; private readonly Vector3[] _surface; private readonly MaterialPropertyBlock _mpb = new(); private readonly Vector4[] _buf = new Vector4[Max];
        private float _lo = -999f, _hi = 999f, _zMin = -999f; private bool _keepCut;

        public VoxelBody(GameObject model, string key)
        {
            _root = model.transform;
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Patch")) _parts.Add(new Part { R = r, M = r.transform.worldToLocalMatrix * _root.localToWorldMatrix });
            if (!Surfaces.TryGetValue(key, out _surface)) Surfaces[key] = _surface = Sample();
        }

        private VoxelBody(GameObject model, VoxelBody from) { _root = model.transform; _surface = from._surface; _holes.AddRange(from._holes); foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true)) if (r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Patch")) _parts.Add(new Part { R = r, M = r.transform.worldToLocalMatrix * _root.localToWorldMatrix }); }

        /// <summary>Points spread evenly over the model's skin, used to put each hole on the hull rather than in thin air.</summary>
        private Vector3[] Sample()
        {
            var tris = new List<(Vector3 a, Vector3 b, Vector3 c)>(); var sum = new List<float>(); float total = 0f;
            foreach (var p in _parts)
            {
                var mf = p.R.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue; var v = mf.sharedMesh.vertices; var t = mf.sharedMesh.triangles; var inv = p.M.inverse;
                for (int i = 0; i < t.Length; i += 3) { Vector3 a = inv.MultiplyPoint3x4(v[t[i]]), b = inv.MultiplyPoint3x4(v[t[i + 1]]), c = inv.MultiplyPoint3x4(v[t[i + 2]]); total += Vector3.Cross(b - a, c - a).magnitude; tris.Add((a, b, c)); sum.Add(total); }
            }
            if (tris.Count == 0) return new[] { Vector3.zero }; var rng = new System.Random(17); var pts = new Vector3[400];
            for (int i = 0; i < pts.Length; i++) { int k = sum.BinarySearch((float)rng.NextDouble() * total); if (k < 0) k = ~k; var (a, b, c) = tris[Mathf.Min(k, tris.Count - 1)]; float u = (float)rng.NextDouble(), w = (float)rng.NextDouble(); if (u + w > 1f) { u = 1f - u; w = 1f - w; } pts[i] = a + (b - a) * u + (c - a) * w; }
            return pts;
        }

        /// <summary>Blows a hole in the hull near a world point and returns where it opened.</summary>
        public Vector3 Punch(Vector3 world, float radius)
        {
            Vector3 l = _root.InverseTransformPoint(world), at = _surface[0]; float best = float.MaxValue;
            foreach (var s in _surface)
            {
                if ((s.x < _lo || s.x > _hi) && s.z > _zMin) continue; float d = Vector3.Distance(s, l) + Random.value * 1.5f; foreach (var h in _holes) if (Vector3.Distance(s, h) < h.w) { d += 6f; break; }
                if (d < best) { best = d; at = s; }
            }
            if (_holes.Count < Max) _holes.Add(new Vector4(at.x, at.y, at.z, radius)); else { int k = Random.Range(0, Max); var h = _holes[k]; h.w = Mathf.Min(h.w * 1.15f, radius * 2.2f); _holes[k] = h; }
            Apply(); return _root.TransformPoint(at);
        }

        /// <summary>Hides everything outside lo..hi across the span (a lost wing), or with keep, hides everything else (the wing itself).</summary>
        public void Cut(float lo, float hi, float zMin, bool keep = false) { _lo = lo; _hi = hi; _zMin = zMin; _keepCut = keep; Apply(); }

        /// <summary>Closes a share of the holes, newest first, and restores lost wings.</summary>
        public void Heal(float share) { int n = Mathf.CeilToInt(_holes.Count * Mathf.Clamp01(share)); _holes.RemoveRange(_holes.Count - n, n); _lo = -999f; _hi = 999f; _keepCut = false; Apply(); }

        private void Apply()
        {
            foreach (var p in _parts)
            {
                if (p.R == null) continue; Vector3 off = p.M.MultiplyPoint3x4(Vector3.zero); float k = p.M.lossyScale.x; for (int i = 0; i < _holes.Count; i++) { Vector3 q = p.M.MultiplyPoint3x4(_holes[i]); _buf[i] = new Vector4(q.x, q.y, q.z, _holes[i].w * k); }
                _mpb.SetVectorArray(HolesId, _buf); _mpb.SetVector(InfoId, new Vector4(_holes.Count, _lo * k + off.x, _hi * k + off.x, _keepCut ? 2f : 1f)); _mpb.SetVector(Info2Id, new Vector4(_zMin * k + off.z, 0f, 0f, 0f)); p.R.SetPropertyBlock(_mpb);
            }
        }

        /// <summary>Throws off the part of the model outside lo..hi as tumbling, smoking wreckage.</summary>
        public void Shed(float lo, float hi, float zMin, Vector3 velocity)
        {
            float side = lo > -900f ? -1f : 1f, edge = side < 0f ? lo : hi; var pivot = new GameObject("Wreckage"); pivot.transform.SetPositionAndRotation(_root.TransformPoint(edge * 1.5f, 0f, 0f), _root.rotation);
            var c = UnityEngine.Object.Instantiate(_root.gameObject, _root.position, _root.rotation, pivot.transform); c.transform.localScale = _root.lossyScale; foreach (var t in c.GetComponentsInChildren<TrailRenderer>()) UnityEngine.Object.Destroy(t.gameObject); foreach (Transform t in c.GetComponentsInChildren<Transform>()) if (t.name == "Flame") UnityEngine.Object.Destroy(t.gameObject);
            new VoxelBody(c, this).Cut(lo, hi, zMin, true); pivot.AddComponent<Wreckage>().Launch(velocity * .8f + _root.right * (side * Random.Range(10f, 22f)) + Vector3.up * Random.Range(2f, 12f), Mathf.Abs(edge));
        }
    }

    /// <summary>A piece of aircraft falling out of the sky.</summary>
    public class Wreckage : MonoBehaviour
    {
        private static readonly List<Wreckage> All = new(); private Vector3 _v, _spin; private float _life = 7f, _puff, _size;
        public void Launch(Vector3 v, float size) { _v = v; _size = Mathf.Clamp(size, 1.5f, 6f); _spin = Random.onUnitSphere * Random.Range(140f, 320f); All.Add(this); }
        public static void ClearAll() { foreach (var w in All.ToArray()) if (w != null) Destroy(w.gameObject); All.Clear(); }
        private void OnDestroy() => All.Remove(this);
        private void Update()
        {
            float dt = Time.deltaTime; _v += Vector3.down * 14f * dt; _v *= Mathf.Exp(-.35f * dt); transform.position += _v * dt; transform.Rotate(_spin * dt, Space.World); Vector3 p = transform.position;
            if ((_puff -= dt) <= 0f && dt > 0f) { _puff = .05f; Fx.Smoke(p, _v * .15f, _size * .7f, 1.8f, new Color(.1f, .1f, .1f, .6f)); Fx.Fire(p, _v * .6f, _size * .35f, .25f); }
            bool hit = Solids.Hit(p, 2f, out _), ground = p.y < World.Surface(p); if (!hit && !ground && (_life -= dt) > 0f) return;
            if (ground && World.Height(p.x, p.z) < 0f) Fx.Splash(p, 10f); else if (hit || ground) { Fx.Explosion(p, _size); Destruction.Blast(p, _size, 12f); } Destroy(gameObject);
        }
    }

    /// <summary>Breakable city. Buildings share merged meshes, so holes and collapses are drawn by the Facade shader from per-chunk data.</summary>
    public class Destruction : MonoBehaviour
    {
        private const int Max = 32; private const float Cell = 200f;
        private class Chunk { public MeshRenderer R; public readonly List<Vector4> Holes = new(), Falls = new(); }
        private class Building { public Chunk In; public Bounds Base, Shaft; public float Seed, Hp, FullHp; public Color Wall; public bool Down; }
        private class Fall { public Building B; public int Slot; public float T, Time, Puff; public Vector2 Lean; }
        private static readonly Dictionary<Vector2Int, List<Building>> Grid = new(); private static readonly List<Building> All = new(); private static readonly List<Chunk> Chunks = new(); private static readonly List<Fall> Falling = new(); private static readonly List<GameObject> Rubble = new(); private static Chunk _open;
        private static readonly int HolesId = Shader.PropertyToID("_Holes"), InfoId = Shader.PropertyToID("_HoleInfo"), FallsId = Shader.PropertyToID("_Falls"), FallCountId = Shader.PropertyToID("_FallCount");
        public static event Action<Vector3> OnCollapse; public static int Collapsed { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Clear() { Grid.Clear(); All.Clear(); Chunks.Clear(); Falling.Clear(); Rubble.Clear(); _open = null; OnCollapse = null; Collapsed = 0; }

        // -- Called while the city is being built ---------------------------------------------------
        public static void OpenChunk() => _open = new Chunk();
        public static void CloseChunk(GameObject go) { _open.R = go.GetComponent<MeshRenderer>(); Chunks.Add(_open); _open = null; }
        public static void Register(Bounds foot, Bounds shaft, float seed, Color wall)
        {
            float h = Mathf.Max(foot.max.y, shaft.max.y) - World.CityY; if (_open == null) return; var b = new Building { In = _open, Base = foot, Shaft = shaft, Seed = seed, Wall = wall.gamma, FullHp = 22f + h * .8f }; b.Hp = b.FullHp; All.Add(b);
            for (int x = Mathf.FloorToInt(foot.min.x / Cell); x <= Mathf.FloorToInt(foot.max.x / Cell); x++) for (int z = Mathf.FloorToInt(foot.min.z / Cell); z <= Mathf.FloorToInt(foot.max.z / Cell); z++) { var k = new Vector2Int(x, z); if (!Grid.TryGetValue(k, out var l)) Grid[k] = l = new(); l.Add(b); }
        }

        // -- Damage ---------------------------------------------------------------------------------
        /// <summary>Hurts every building within r of a point. Returns true if any was touched.</summary>
        public static bool Blast(Vector3 p, float r, float damage)
        {
            if (p.y > 340f) return false; bool any = false; var seen = new HashSet<Building>();
            for (int x = Mathf.FloorToInt((p.x - r) / Cell); x <= Mathf.FloorToInt((p.x + r) / Cell); x++)
            for (int z = Mathf.FloorToInt((p.z - r) / Cell); z <= Mathf.FloorToInt((p.z + r) / Cell); z++)
            {
                if (!Grid.TryGetValue(new Vector2Int(x, z), out var l)) continue;
                foreach (var b in l)
                {
                    if (b.Down || !seen.Add(b)) continue; Bounds v = b.Base.SqrDistance(p) <= b.Shaft.SqrDistance(p) ? b.Base : b.Shaft; float d = Mathf.Sqrt(v.SqrDistance(p)); if (d > r) continue;
                    any = true; Vector3 at = v.ClosestPoint(p); float k = 1f - .5f * d / r; Open(b, at, Mathf.Max(1.2f, r * .85f * k)); Fx.Blocks(at, r > 4f ? 26 : 3, r > 4f ? Mathf.Min(2.4f, r * .16f) : .5f, Vector3.up * r * .6f, b.Wall, r > 4f ? r * 2.2f : 9f);
                    if (r > 4f) for (int i = 0; i < 5; i++) Fx.Smoke(at + Random.insideUnitSphere * r * .5f, Random.onUnitSphere * 6f, r * .9f, 3f, new Color(.42f, .39f, .35f, .5f));
                    b.Hp -= damage * k; if (b.Hp <= 0f) Collapse(b); else if (r > 4f && b.Hp < b.FullHp * .55f) Fx.Burning(at, Mathf.Min(8f, r * .5f), 18f);
                }
            }
            return any;
        }

        private static void Open(Building b, Vector3 at, float radius)
        {
            var h = b.In.Holes; var hole = new Vector4(at.x, at.y, at.z, radius);
            for (int i = 0; i < h.Count; i++) if (Vector3.Distance(h[i], at) < h[i].w * .6f && radius <= h[i].w) { h[i] = new Vector4(h[i].x, h[i].y, h[i].z, Mathf.Min(h[i].w + radius * .08f, 24f)); Push(b.In); return; }
            if (h.Count < Max) h.Add(hole); else { int k = 0; for (int i = 1; i < h.Count; i++) if (h[i].w < h[k].w) k = i; if (h[k].w < radius) h[k] = hole; } Push(b.In);
        }

        private static readonly Vector4[] Buf = new Vector4[Max], Buf2 = new Vector4[Max]; private static MaterialPropertyBlock _mpb;
        private static void Push(Chunk c)
        {
            _mpb ??= new MaterialPropertyBlock(); for (int i = 0; i < c.Holes.Count; i++) Buf[i] = c.Holes[i]; for (int i = 0; i < c.Falls.Count; i++) Buf2[i] = c.Falls[i];
            _mpb.SetVectorArray(HolesId, Buf); _mpb.SetVector(InfoId, new Vector4(c.Holes.Count, 0f, 0f, 1f)); _mpb.SetVectorArray(FallsId, Buf2); _mpb.SetFloat(FallCountId, c.Falls.Count); c.R.SetPropertyBlock(_mpb);
        }

        private static void Collapse(Building b)
        {
            if (b.In.Falls.Count >= Max) { b.Hp = b.FullHp * .3f; return; } b.Down = true; Collapsed++; Fx.Quench(b.Base); Fx.Quench(b.Shaft); Solids.Remove(b.Base); if (b.Shaft != b.Base) Solids.Remove(b.Shaft); float h = b.Shaft.max.y - World.CityY; b.In.Falls.Add(new Vector4(b.Seed, 0f, 0f, 0f));
            Falling.Add(new Fall { B = b, Slot = b.In.Falls.Count - 1, Time = 2.2f + h / 55f, Lean = Random.insideUnitCircle * .22f }); Sfx.At(Sfx.Clip.Explosion, b.Base.center, 1f, .42f);
            if (Vector3.Distance(b.Base.center, GameLoopManager.Instance.Player.transform.position) < 900f) GameLoopManager.Instance.Shake(.35f); OnCollapse?.Invoke(b.Base.center);
        }

        /// <summary>Brings down the tallest standing building near a point, for scripted moments.</summary>
        public static void Topple(Vector3 p, float r)
        {
            Building best = null; foreach (var b in All) { Vector3 d = b.Base.center - p; d.y = 0f; if (!b.Down && d.magnitude < r && (best == null || b.Shaft.max.y > best.Shaft.max.y)) best = b; }
            if (best == null) return; Vector3 at = best.Shaft.center; Fx.Explosion(at, 26f); Blast(at, 24f, 9999f); if (!best.Down) Collapse(best);
        }

        private void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f) return;
            for (int i = Falling.Count - 1; i >= 0; i--)
            {
                var f = Falling[i]; var b = f.B; f.T += dt; float k = Mathf.Clamp01(f.T / f.Time), e = k * k, h = b.Shaft.max.y - World.CityY + 70f; b.In.Falls[f.Slot] = new Vector4(b.Seed, e * h, f.Lean.x * k, f.Lean.y * k); Push(b.In);
                if ((f.Puff -= dt) <= 0f)
                {
                    f.Puff = .07f; Vector3 c = b.Base.center, s = b.Base.extents; float y = World.CityY; float w = Mathf.Max(s.x, s.z);
                    for (int n = 0; n < 3; n++) { Vector2 o = Random.insideUnitCircle.normalized; var p = new Vector3(c.x + o.x * s.x, y + Random.Range(1f, 8f), c.z + o.y * s.z); Fx.Smoke(p, new Vector3(o.x * 16f, Random.Range(3f, 11f), o.y * 16f), w * .9f, 5.5f, new Color(.40f, .37f, .33f, .7f)); }
                    Fx.Blocks(new Vector3(c.x + Random.Range(-s.x, s.x), y + Mathf.Max(4f, (h - 70f) * (1f - e)), c.z + Random.Range(-s.z, s.z)), 5, 1.8f, Vector3.down * 8f, b.Wall, 16f);
                }
                if (k < 1f) continue; Falling.RemoveAt(i); Pile(b);
            }
        }

        private static void Pile(Building b)
        {
            Vector3 s = b.Base.size; float peak = Mathf.Clamp(b.Shaft.max.y * .1f, 3f, 14f); var boxes = new List<(Vector3, Vector3)>();
            for (int i = 0; i < 130; i++) { float x = Random.Range(-.5f, .5f), z = Random.Range(-.5f, .5f), k = 1f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) * 1.6f; float a = Mathf.Round(Random.Range(3f, 9f)), y = Mathf.Max(1f, Mathf.Round(peak * k * Random.Range(.5f, 1.2f))); boxes.Add((new Vector3(Mathf.Round(x * s.x), y * .5f, Mathf.Round(z * s.z)), new Vector3(a, y, Mathf.Round(Random.Range(3f, 9f))))); }
            var r = Models.AddMesh(null, "Rubble", WorldBuilder.Merge(boxes), Models.Mat("Concrete"), new Vector3(b.Base.center.x, World.CityY, b.Base.center.z), Vector3.one, true); Rubble.Add(r.gameObject); Fx.Burning(r.transform.position + Vector3.up * 3f, 7f, 25f);
        }

        /// <summary>Puts the whole city back up for a new sortie.</summary>
        public static void Restore()
        {
            Falling.Clear(); Collapsed = 0; foreach (var g in Rubble) if (g != null) { Destroy(g.GetComponent<MeshFilter>().sharedMesh); Destroy(g); } Rubble.Clear();
            foreach (var b in All) { b.Hp = b.FullHp; if (!b.Down) continue; b.Down = false; Solids.Add(b.Base); if (b.Shaft != b.Base) Solids.Add(b.Shaft); }
            foreach (var c in Chunks) if (c.Holes.Count + c.Falls.Count > 0) { c.Holes.Clear(); c.Falls.Clear(); c.R.SetPropertyBlock(null); }
        }
    }
}
