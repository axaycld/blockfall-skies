using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>Everything an aircraft can fly into. Big models use their real shape, buildings use boxes, and the path flown each frame is swept so nothing is skipped at speed.</summary>
    public static class Obstacles
    {
        public struct Strike { public Vector3 At, Normal; public string What; }

        private static readonly Dictionary<string, string> Shaped = new()
        {
            { "Siege_Cruiser", "a siege cruiser" }, { "Korrin_Carrier", "a carrier" }, { "Container_Ship", "a ship" }, { "Lattice_Citadel", "a citadel" }, { "Bay_Bridge", "the bridge" }, { "Truss_Bridge", "the gorge bridge" },
            { "Tower_Crane", "a crane" }, { "Harbor_Crane", "a crane" }, { "Stadium", "the stadium" }, { "Lighthouse", "the lighthouse" }, { "Control_Tower", "the control tower" }, { "Hangar", "a hangar" }, { "Fuel_Station", "the fuel station" }, { "Freighter", "a freighter" }
        };

        /// <summary>True for models whose mesh is used for collisions, so their rough box only guides the autopilot.</summary>
        public static bool IsShaped(string model) => Shaped.ContainsKey(model);

        public static void Shape(GameObject go, string model)
        {
            if (!IsShaped(model)) return; foreach (var f in go.GetComponentsInChildren<MeshFilter>()) Solid(f.gameObject);
        }

        public static MeshCollider Solid(GameObject go) { var f = go.GetComponent<MeshFilter>(); if (f == null || f.sharedMesh == null) return null; var c = go.AddComponent<MeshCollider>(); c.sharedMesh = f.sharedMesh; return c; }

        /// <summary>Removes the shape again, for a model that is flown rather than flown into.</summary>
        public static void Clear(GameObject go) { foreach (var c in go.GetComponentsInChildren<MeshCollider>()) { c.enabled = false; Object.Destroy(c); } }

        private static string Name(Transform t) { for (; t != null; t = t.parent) { if (Shaped.TryGetValue(t.name, out var n)) return n; if (t.name.StartsWith("Citadel_")) return "a citadel"; if (t.name == "HollowSun") return "the Hollow Sun"; } return "the bridge"; }

        /// <summary>First thing hit while a point moves from a to b.</summary>
        private static bool Sweep(Vector3 a, Vector3 b, float r, out Strike s)
        {
            s = default; Vector3 d = b - a; float len = d.magnitude; if (len < .001f) return false; d /= len; float best = float.MaxValue;
            if (Physics.SphereCast(a, r, d, out var h, len, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && h.distance > 0f) { best = h.distance; s = new Strike { At = h.point, Normal = h.normal, What = Name(h.collider.transform) }; }
            int n = Mathf.CeilToInt(len / 3f); for (int i = 1; i <= n; i++)
            {
                float t = len * i / n; if (t > best) break; if (!Solids.Struck(a + d * t, r, out var box)) continue; Bounds big = box; big.Expand(r * 2f); if (big.Contains(a)) continue;      // already inside: only what is entered counts
                Vector3 p = box.ClosestPoint(a + d * t), o = a + d * Mathf.Max(0f, big.IntersectRay(new Ray(a, d), out float at) ? at : t) - box.center, e = box.extents; Vector3 q = new(o.x / Mathf.Max(.1f, e.x), o.y / Mathf.Max(.1f, e.y), o.z / Mathf.Max(.1f, e.z));
                Vector3 nrm = Mathf.Abs(q.x) > Mathf.Abs(q.y) && Mathf.Abs(q.x) > Mathf.Abs(q.z) ? Vector3.right * Mathf.Sign(q.x) : Mathf.Abs(q.y) > Mathf.Abs(q.z) ? Vector3.up * Mathf.Sign(q.y) : Vector3.forward * Mathf.Sign(q.z);
                s = new Strike { At = p, Normal = nrm, What = "a building" }; return true;
            }
            return best < float.MaxValue;
        }

        /// <summary>Sweeps nose, body and wing tips of an aircraft over one frame of movement.</summary>
        public static bool Hit(Vector3 from, Transform now, float nose, float span, out Strike s)
        {
            Physics.SyncTransforms(); Vector3 to = now.position, f = now.forward, r = now.right, step = to - from; if (Sweep(from, to + f * nose, 1.3f, out s)) return true;
            foreach (float k in new[] { -1f, 1f }) { Vector3 tip = r * (k * span); if (Sweep(from + tip, to + tip, .5f, out s) || Sweep(to, to + tip, .4f, out s)) return true; }
            return Ground(from, to + f * nose, step, out s);
        }

        /// <summary>What the middle of the aircraft is about to meet, for telling a clipped corner from a head-on hit.</summary>
        public static bool Ahead(Vector3 from, Vector3 dir, float len, out Strike s) => Sweep(from, from + dir * len, .1f, out s);

        /// <summary>The nose or body going into a hillside, a cliff or the sea.</summary>
        private static bool Ground(Vector3 from, Vector3 nose, Vector3 step, out Strike s)
        {
            s = default; Vector3 d = nose - from; int n = Mathf.Max(1, Mathf.CeilToInt(d.magnitude / 5f)); for (int i = 1; i <= n; i++)
            {
                Vector3 p = from + d * ((float)i / n); float y = World.Surface(p); if (p.y >= y) continue; bool sea = World.Height(p.x, p.z) < 0f; Vector3 up = Vector3.up;
                if (!sea && !World.OnRunway(p)) { const float e = 16f; up = new Vector3(World.Raw(p.x - e, p.z, out _) - World.Raw(p.x + e, p.z, out _), e * 2f, World.Raw(p.x, p.z - e, out _) - World.Raw(p.x, p.z + e, out _)).normalized; }
                s = new Strike { At = new Vector3(p.x, y, p.z), Normal = up, What = sea ? "the sea" : up.y < .9f ? "a hillside" : "the ground" }; return true;
            }
            return false;
        }

        // -- Trees ------------------------------------------------------------------------------------
        private const float Cell = 60f; private static readonly Dictionary<Vector2Int, List<(Vector3 p, float r, float top, bool spare)>> Woods = new(); private static readonly Dictionary<string, Bounds> Sizes = new();
        public static bool SpareTrees;
        public static void ClearTrees() { Woods.Clear(); SpareTrees = false; }
        public static void Tree(string kind, Vector3 p, float scale, bool spare)
        {
            if (!Sizes.TryGetValue(kind, out var b)) { var go = Models.Spawn(kind); Sizes[kind] = b = Models.BoundsOf(go); go.SetActive(false); Object.Destroy(go); }
            var k = new Vector2Int(Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell)); if (!Woods.TryGetValue(k, out var l)) Woods[k] = l = new(); l.Add((p, Mathf.Max(b.extents.x, b.extents.z) * scale * .7f, p.y + b.max.y * scale * .92f, spare));
        }
        public static bool InTrees(Vector3 p, out Vector3 at)
        {
            at = p; for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (Woods.TryGetValue(new Vector2Int(Mathf.FloorToInt(p.x / Cell) + x, Mathf.FloorToInt(p.z / Cell) + z), out var l))
                foreach (var (q, r, top, spare) in l) { if (spare && !SpareTrees || p.y > top || p.y < q.y) continue; float dx = q.x - p.x, dz = q.z - p.z; if (dx * dx + dz * dz < (r + 1.5f) * (r + 1.5f)) { at = new Vector3(q.x, p.y, q.z); return true; } }
            return false;
        }
    }
}
