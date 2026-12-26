using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    /// <summary>World layout in real metres: terrain height, roads, the runway and solid obstacles.</summary>
    public static class World
    {
        /// <summary>Mission coordinates are authored at one third of real size.</summary>
        public const float Scale = 3f;
        public const float SeaLevel = 0f, CityY = 6f, RunwayY = 6.1f, RunwayHalfWidth = 24f, RunwayZ0 = -2750f, RunwayZ1 = -250f;
        public const float RadarCeiling = 180f, AirspaceRadius = 6200f;
        public static readonly Vector3 Centre = new(-200f, 0f, 1600f);
        public static readonly Vector3 Hospital = new(-4000f, 235f, 3640f);
        public static readonly Vector3 Gorge = new(-4050f, 95f, 1870f);

        public static Vector3 P(float x, float y, float z) => new Vector3(x, y, z) * Scale;

        // -- Coastal road to St. Orsa's ----------------------------------------------------------
        private static readonly Vector3[] RoadPoints =
        {
            new(-2700, 8, 780), new(-3000, 12, 900), new(-3400, 26, 960), new(-3800, 58, 1130), new(-4020, 86, 1380), new(-4050, 95, 1560),
            new(-4050, 95, 1720), new(-4050, 95, 2020), new(-4050, 95, 2190), new(-3900, 112, 2400), new(-3560, 134, 2520), new(-3480, 150, 2760),
            new(-3720, 170, 2930), new(-4100, 190, 2930), new(-4380, 208, 3110), new(-4260, 226, 3400), new(-4040, 235, 3520), new(-3980, 235, 3570)
        };
        private static List<Vector3> _road;
        private static float[] _roadDist;
        public static IReadOnlyList<Vector3> Road { get { BuildRoad(); return _road; } }
        public static float RoadLength { get { BuildRoad(); return _roadDist[^1]; } }

        private static void BuildRoad()
        {
            if (_road != null) return;
            _road = new List<Vector3>();
            var p = RoadPoints;
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 a = p[Mathf.Max(0, i - 1)], b = p[i], c = p[i + 1], d = p[Mathf.Min(p.Length - 1, i + 2)];
                for (int k = 0; k < 10; k++)
                {
                    float t = k / 10f;
                    _road.Add(.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t)));
                }
            }
            _road.Add(p[^1]);
            _roadDist = new float[_road.Count];
            for (int i = 1; i < _road.Count; i++) _roadDist[i] = _roadDist[i - 1] + Vector3.Distance(_road[i - 1], _road[i]);
        }

        /// <summary>Position and heading a given distance (m) along the coastal road.</summary>
        public static Vector3 RoadAt(float dist, out Vector3 forward)
        {
            BuildRoad();
            dist = Mathf.Clamp(dist, 0f, RoadLength - .1f);
            int i = System.Array.BinarySearch(_roadDist, dist);
            if (i < 0) i = ~i - 1;
            i = Mathf.Clamp(i, 0, _road.Count - 2);
            forward = (_road[i + 1] - _road[i]).normalized;
            return Vector3.Lerp(_road[i], _road[i + 1], Mathf.InverseLerp(_roadDist[i], _roadDist[i + 1], dist));
        }

        /// <summary>Distance along the road at which the gorge bridge begins.</summary>
        public static float BridgeStart
        {
            get { BuildRoad(); for (int i = 0; i < _road.Count; i++) if (_road[i].z > Gorge.z - 125f) return _roadDist[i]; return 0f; }
        }

        // -- Terrain ------------------------------------------------------------------------------
        private static float Fbm(float x, float z, int oct)
        {
            float s = 0f, a = .5f, n = 0f;
            for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x + 100f, z + 100f); n += a; x = x * 2.03f + 13.7f; z = z * 2.03f + 7.9f; a *= .5f; }
            return s / n * 2f - 1f;
        }

        private static float Smooth(float a, float b, float v) { v = Mathf.Clamp01((v - a) / (b - a)); return v * v * (3f - 2f * v); }

        /// <summary>Roughly the distance (m) inland from the shore; negative at sea.</summary>
        private static float Land(float x, float z, float n, float n2)
        {
            float main = z - (560f + n * 330f + n2 * 45f - 260f * Smooth(2600f, 3400f, -x));
            main -= 1100f * Smooth(2700f, 5600f, x) + 1000f * Smooth(4600f, 6800f, -x) + 260f * n * Smooth(2700f, 3600f, x);      // the south shore curves away at both ends
            main = Mathf.Min(main, Rim(x, z, n) + n2 * 120f);
            float inlet = Mathf.Max(Mathf.Abs(x - 1750f - n * 120f) - 210f, z - 1500f - n2 * 60f);      // container harbour
            main = Mathf.Min(main, inlet);
            float ax = Mathf.Max(Mathf.Abs(x - 120f) - 560f, 0f), az = Mathf.Max(Mathf.Abs(z + 1520f) - 1470f, 0f);
            float air = 130f - Mathf.Sqrt(ax * ax + az * az) + n2 * 35f;
            air += 340f * Mathf.Max(0f, Fbm(x * .0016f + 5f, z * .0016f + 3f, 2) + .15f);
            float isle = Mathf.Max(420f - Dist(x, z, -1900f, -500f), Mathf.Max(520f - Dist(x, z, 2500f, -900f), 380f - Dist(x, z, -1700f, -2100f))) + n * 160f + n2 * 40f;
            return Mathf.Max(main, Mathf.Max(air, isle));
        }

        /// <summary>Distance (m) inside the ragged outer coast, so the mainland is a natural island rather than a square of terrain.</summary>
        private static float Rim(float x, float z, float n) => 6900f + n * 1400f - Dist(x, z, -100f, 3200f);

        private static float Dist(float x, float z, float cx, float cz) => Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));

        private static float Hills(float x, float z, float n)
        {
            float north = Smooth(4300f, 8200f, z + n * 700f);
            float side = Smooth(3050f, 5400f, Mathf.Abs(x) + n * 350f) * Smooth(300f, 1700f, z) * .55f;
            return Mathf.Max(north, side);
        }

        public const float BlockSize = 24f, BlockStep = 8f;

        /// <summary>True where the terrain is built from flat blocks. Shores, streets, roads and the hospital plateau stay smooth.</summary>
        public static bool Block(float x, float z, out float top)
        {
            float cx = (Mathf.Floor(x / BlockSize) + .5f) * BlockSize, cz = (Mathf.Floor(z / BlockSize) + .5f) * BlockSize;
            float h = Raw(cx, cz, out bool shaped); top = Mathf.Round(h / BlockStep) * BlockStep; return !shaped && h > 12f;
        }

        /// <summary>Ground height in metres. Negative values are sea bed.</summary>
        public static float Height(float x, float z) { float h = Raw(x, z, out _); return h > 2f && Block(x, z, out float top) ? top : h; }

        /// <summary>Smooth terrain before it is cut into blocks.</summary>
        public static float Raw(float x, float z, out bool shaped)
        {
            shaped = false;
            float n = Fbm(x * .00055f, z * .00055f, 4), n2 = Fbm(x * .0045f, z * .0045f, 3);
            float land = Land(x, z, n, n2);
            float h = land < 0f ? Mathf.Max(land * .07f, -45f) : Mathf.Min(land * .06f, CityY);
            if (land > 0f)
            {
                float m = Hills(x, z, n);
                if (m > 0f)
                {
                    float ridge = 1f - Mathf.Abs(Fbm(x * .0007f + 31f, z * .0007f + 11f, 5));
                    h += m * Smooth(0f, 500f, land) * Smooth(0f, 1500f, Rim(x, z, n)) * (60f + 760f * ridge * ridge + 60f * n2);
                }
                float isl = Mathf.Max(420f - Dist(x, z, -1900f, -500f), Mathf.Max(520f - Dist(x, z, 2500f, -900f), 380f - Dist(x, z, -1700f, -2100f)));
                if (isl > 60f) h += (isl - 60f) * .16f * (1f + .5f * n2);
            }
            if (x < -2500f && x > -5600f && z > 500f && z < 4200f)
            {
                float cut = Smooth(170f, 70f, Mathf.Abs(z - Gorge.z)) * Smooth(-3420f, -3700f, x);
                h = Mathf.Lerp(h, -9f, cut);
                float hd = Dist(x, z, Hospital.x, Hospital.z); shaped = hd < 340f;
                h = Mathf.Lerp(h, Hospital.y - .4f, Smooth(330f, 150f, hd));
                if (cut < .02f || Mathf.Abs(z - Gorge.z) > 118f)
                {
                    BuildRoad();
                    float best = float.MaxValue, ry = 0f;
                    for (int i = 0; i < _road.Count - 1; i++)
                    {
                        Vector3 a = _road[i], b = _road[i + 1];
                        float dx = b.x - a.x, dz = b.z - a.z, t = Mathf.Clamp01(((x - a.x) * dx + (z - a.z) * dz) / (dx * dx + dz * dz));
                        float ex = a.x + dx * t - x, ez = a.z + dz * t - z, d2 = ex * ex + ez * ez;
                        if (d2 < best) { best = d2; ry = a.y + (b.y - a.y) * t; }
                    }
                    best = Mathf.Sqrt(best); shaped |= best < 60f; h = Mathf.Lerp(h, ry - .5f, Smooth(150f, 34f, best));
                }
            }
            return h;
        }

        /// <summary>How built-up a point is, 0..1. The street grid is only used where this is high.</summary>
        public static float Urban(float x, float z)
        {
            if (z < 400f || z > 5200f || Mathf.Abs(x) > 3300f) return 0f;
            float n = Fbm(x * .00055f, z * .00055f, 4), n2 = Fbm(x * .0045f, z * .0045f, 3);
            float land = Land(x, z, n, n2);
            return Smooth(70f, 120f, land) * (1f - Smooth(.004f, .02f, Hills(x, z, n))) * (1f - Smooth(2700f, 2950f, Mathf.Abs(x))) * (z < 1300f && x < -2350f ? 0f : 1f);
        }

        public static float Airfield(float x, float z) => (Mathf.Abs(x) < 34f && z > RunwayZ0 - 60f && z < RunwayZ1 + 60f) || (x > 120f && x < 420f && z > -1500f && z < -420f) || (x >= 34f && x <= 120f && (Mathf.Abs(z + 1350f) < 16f || Mathf.Abs(z + 560f) < 16f)) ? 1f : 0f;

        public static bool OnRunway(Vector3 p) => Mathf.Abs(p.x) < RunwayHalfWidth + 12f && p.z > RunwayZ0 - 20f && p.z < RunwayZ1 + 60f;

        /// <summary>Lowest solid surface below a point: ground, runway or sea.</summary>
        public static float Surface(Vector3 p) => OnRunway(p) ? RunwayY : Mathf.Max(SeaLevel, Height(p.x, p.z));
    }

    /// <summary>Axis-aligned solid volumes in a spatial hash, so thousands of buildings need no physics objects.</summary>
    public static class Solids
    {
        private const float Cell = 200f;
        private static readonly Dictionary<Vector2Int, List<Bounds>> Grid = new();

        public static void Clear() { Grid.Clear(); Rough.Clear(); }
        private static readonly HashSet<Bounds> Rough = new();
        /// <summary>A rough outline that steers the autopilot and stops shots, for a model whose real shape does the colliding.</summary>
        public static void Outline(Bounds b) { Rough.Add(b); Add(b); }
        /// <summary>The first solid box within r of a point, leaving out rough outlines.</summary>
        public static bool Struck(Vector3 p, float r, out Bounds box)
        {
            box = default; for (int x = Mathf.FloorToInt((p.x - r) / Cell); x <= Mathf.FloorToInt((p.x + r) / Cell); x++) for (int z = Mathf.FloorToInt((p.z - r) / Cell); z <= Mathf.FloorToInt((p.z + r) / Cell); z++)
                if (Grid.TryGetValue(new Vector2Int(x, z), out var l)) foreach (var b in l) if (b.SqrDistance(p) <= r * r && !Rough.Contains(b)) { box = b; return true; }
            return false;
        }

        public static void Add(Bounds b)
        {
            for (int x = Mathf.FloorToInt(b.min.x / Cell); x <= Mathf.FloorToInt(b.max.x / Cell); x++)
            for (int z = Mathf.FloorToInt(b.min.z / Cell); z <= Mathf.FloorToInt(b.max.z / Cell); z++)
            {
                var k = new Vector2Int(x, z);
                if (!Grid.TryGetValue(k, out var l)) Grid[k] = l = new List<Bounds>();
                l.Add(b);
            }
        }

        public static void Remove(Bounds b) { for (int x = Mathf.FloorToInt(b.min.x / Cell); x <= Mathf.FloorToInt(b.max.x / Cell); x++) for (int z = Mathf.FloorToInt(b.min.z / Cell); z <= Mathf.FloorToInt(b.max.z / Cell); z++) if (Grid.TryGetValue(new Vector2Int(x, z), out var l)) l.Remove(b); }

        public static bool Hit(Vector3 p, float r, out Vector3 closest)
        {
            closest = p;
            for (int x = Mathf.FloorToInt((p.x - r) / Cell); x <= Mathf.FloorToInt((p.x + r) / Cell); x++)
            for (int z = Mathf.FloorToInt((p.z - r) / Cell); z <= Mathf.FloorToInt((p.z + r) / Cell); z++)
            {
                if (!Grid.TryGetValue(new Vector2Int(x, z), out var l)) continue;
                foreach (var b in l)
                    if (b.SqrDistance(p) <= r * r) { closest = b.ClosestPoint(p); return true; }
            }
            return false;
        }

        /// <summary>Highest roof within r of a point, or 0. Structures floating well above the point are ignored.</summary>
        public static float Top(Vector3 p, float r)
        {
            float top = 0f;
            for (int x = Mathf.FloorToInt((p.x - r) / Cell); x <= Mathf.FloorToInt((p.x + r) / Cell); x++)
            for (int z = Mathf.FloorToInt((p.z - r) / Cell); z <= Mathf.FloorToInt((p.z + r) / Cell); z++)
                if (Grid.TryGetValue(new Vector2Int(x, z), out var l))
                    foreach (var b in l)
                        if (b.max.y > top && b.min.y < p.y + 40f && b.SqrDistance(new Vector3(p.x, b.center.y, p.z)) <= r * r) top = b.max.y;
            return top;
        }
    }
}
