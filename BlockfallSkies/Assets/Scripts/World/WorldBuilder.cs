using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockfallSkies
{
    /// <summary>Builds Valmora Bay at real size: terrain, sea, city, airbase, harbour, bridges and the Lattice citadels.</summary>
    public static class WorldBuilder
    {
        private const float PitchX = 130f, PitchZ = 100f;      // must match RoadDist in Ground.shader
        public static readonly GameObject[] Citadels = new GameObject[6];
        private static readonly Vector3[] CitadelSpots =
        {
            new(660, 720, 2300), new(-1150, 800, 2700), new(-150, 690, 3900), new(2350, 760, 2900), new(1700, 780, 4700), new(-2300, 790, 4500)
        };
        private static System.Random _rng;
        private static Material _facade;
        private static float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);
        private static bool Chance(float p) => _rng.NextDouble() < p;

        public static void Build()
        {
            _rng = new System.Random(417);
            Solids.Clear(); Obstacles.ClearTrees(); Physics.simulationMode = SimulationMode.Script;
            var root = new GameObject("World").transform;
            _facade = new Material(Shader.Find("BlockfallSkies/Facade"));
            Terrain(root); FarIsles(root); Clouds.Build(root); Sea(root); Structures(root); City(root); Airbase(root); CoastRoad(root); Trees(root); Grid(); Lattice(root);
        }

        private static readonly List<(MeshRenderer r, Material[] lit, Material[] dead)> Lit = new(); private static readonly List<Light> Bulbs = new(); private static int _off;
        /// <summary>Everything that glows by itself: the stadium, cranes, ships, runway and lighthouse.</summary>
        private static void Grid()
        {
            Lit.Clear(); Bulbs.Clear(); _off = 0; foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            { var m = r.sharedMaterials; bool em = false; var d = (Material[])m.Clone(); for (int i = 0; i < m.Length; i++) if (m[i] != null && m[i].name.StartsWith("Em")) { em = true; d[i] = Models.Mat("Dark"); } if (em) Lit.Add((r, m, d)); }
            Lit.Sort((a, b) => b.r.bounds.center.z.CompareTo(a.r.bounds.center.z)); foreach (var l in Object.FindObjectsByType<Light>()) if (l.name == "Lamp") Bulbs.Add(l);
        }
        /// <summary>Puts out this share of the city's own lights, from the hills down to the airfield. 0 brings them all back.</summary>
        public static void PutOut(float share)
        {
            int off = Mathf.RoundToInt(Mathf.Clamp01(share) * Lit.Count); if (off == _off) return; _off = off; for (int i = 0; i < Lit.Count; i++) if (Lit[i].r != null) Lit[i].r.sharedMaterials = i < off ? Lit[i].dead : Lit[i].lit; foreach (var l in Bulbs) if (l != null) l.enabled = share < .5f;
        }

        // -- Ground ---------------------------------------------------------------------------------
        private static void Terrain(Transform root)
        {
            var mat = new Material(Shader.Find("BlockfallSkies/Ground"));
            const float step = World.BlockSize, x0 = -374f * step, z0 = -187f * step; const int nx = 748, nz = 660, chunk = 44;
            var corner = new float[nx + 1, nz + 1]; var top = new float[nx + 2, nz + 2]; var flat = new bool[nx + 2, nz + 2]; var urban = new float[nx + 1, nz + 1];
            _ = World.RoadLength;                                                                  // build the road before going parallel
            System.Threading.Tasks.Parallel.For(0, nx + 2, i =>
            {
                for (int j = 0; j < nz + 2; j++)
                {
                    float x = x0 + i * step, z = z0 + j * step;
                    if (i <= nx && j <= nz) { corner[i, j] = World.Raw(x, z, out _); urban[i, j] = World.Urban(x, z); }
                    flat[i, j] = World.Block(x - step * .5f, z - step * .5f, out top[i, j]);        // index is shifted by one: cell (i-1, j-1)
                }
            });
            float H(int i, int j, int ci, int cj) => flat[i + 1, j + 1] ? top[i + 1, j + 1] : corner[ci, cj];
            var chunks = new (List<Vector3> v, List<Vector3> n, List<Color> c, List<int> t)[(nx / chunk) * (nz / chunk)];
            System.Threading.Tasks.Parallel.For(0, chunks.Length, k =>
            {
                int bi = k % (nx / chunk) * chunk, bj = k / (nx / chunk) * chunk; var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
                void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 nm, Color c0, Color c1, Color c2, Color c3)
                { int o = v.Count; v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3); for (int q = 0; q < 4; q++) n.Add(nm); c.Add(c0); c.Add(c1); c.Add(c2); c.Add(c3); t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3); }
                for (int i = bi; i < bi + chunk; i++)
                for (int j = bj; j < bj + chunk; j++)
                {
                    float a = H(i, j, i, j), b = H(i, j, i, j + 1), d = H(i, j, i + 1, j + 1), e = H(i, j, i + 1, j); if (Mathf.Max(Mathf.Max(a, b), Mathf.Max(d, e)) < -44f) continue;
                    float x = x0 + i * step, z = z0 + j * step, x1 = x + step, z1 = z + step; Vector3 raw = new Vector3(corner[i, j] - corner[i + 1, j], step, corner[i, j] - corner[i, j + 1]).normalized; float sl = 1f - raw.y;
                    Color C(int ci, int cj) => new(urban[ci, cj], 0f, sl);
                    Quad(new(x, a, z), new(x, b, z1), new(x1, d, z1), new(x1, e, z), flat[i + 1, j + 1] ? Vector3.up : raw, C(i, j), C(i, j + 1), C(i + 1, j + 1), C(i + 1, j));
                    // Side walls wherever this cell stands above its neighbour
                    void Side(int di, int dj, Vector3 p, float hp, Vector3 q, float hq, int pi, int pj, int qi, int qj)
                    {
                        if (i + di < 0 || j + dj < 0 || i + di >= nx || j + dj >= nz) return; float lp = Mathf.Min(hp, H(i + di, j + dj, pi, pj)), lq = Mathf.Min(hq, H(i + di, j + dj, qi, qj)); if (hp - lp < .01f && hq - lq < .01f) return;
                        var w = new Color(0f, 0f, sl); Quad(new(p.x, lp, p.z), new(p.x, hp, p.z), new(q.x, hq, q.z), new(q.x, lq, q.z), new Vector3(di, 0f, dj), w, w, w, w);
                    }
                    Side(-1, 0, new(x, 0, z1), b, new(x, 0, z), a, i, j + 1, i, j); Side(1, 0, new(x1, 0, z), e, new(x1, 0, z1), d, i + 1, j, i + 1, j + 1); Side(0, -1, new(x, 0, z), a, new(x1, 0, z), e, i, j, i + 1, j); Side(0, 1, new(x1, 0, z1), d, new(x, 0, z1), b, i + 1, j + 1, i, j + 1);
                }
                chunks[k] = (v, n, c, t);
            });
            foreach (var (v, n, c, t) in chunks)
            {
                if (v.Count == 0) continue; var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); m.UploadMeshData(true);
                Models.AddMesh(root, "Terrain", m, mat, Vector3.zero, Vector3.one, true);
            }
            // Airfield paving sits just above the grass
            Slab(root, mat, 0f, (World.RunwayZ0 + World.RunwayZ1) / 2f, 68f, World.RunwayZ1 - World.RunwayZ0 + 120f, 6.03f);
            Slab(root, mat, 270f, -960f, 300f, 1080f, 6.03f); Slab(root, mat, 77f, -1350f, 90f, 30f, 6.03f); Slab(root, mat, 77f, -560f, 90f, 30f, 6.03f);
        }

        /// <summary>Blocky mountain islands on the horizon in every direction, beyond the airspace.</summary>
        private static void FarIsles(Transform root)
        {
            const float cell = 240f; const int half = 108; float H(int i, int j)
            {
                float x = i * cell, z = j * cell + 3200f, r = Mathf.Sqrt(x * x + (z - 3200f) * (z - 3200f)), ring = Mathf.SmoothStep(0f, 1f, (r - 11500f) / 3500f) * Mathf.SmoothStep(0f, 1f, (25500f - r) / 3000f); if (ring <= 0f) return -40f;
                float a = Mathf.PerlinNoise(x * .00016f + 40f, z * .00016f + 70f) - .47f, b = 1f - Mathf.Abs(Mathf.PerlinNoise(x * .0005f + 9f, z * .0005f + 3f) * 2f - 1f), c = Mathf.PerlinNoise(x * .0017f + 1f, z * .0017f + 8f); float h = a * ring * 3.2f * (300f + 1100f * b * b + 260f * c); return h < 12f ? -40f : Mathf.Round(h / 48f) * 48f + 6f;
            }
            var w = new List<Vector3>(); var n = new List<Vector3>(); var cl = new List<Color>(); var t = new List<int>(); var g = new float[half * 2 + 3, half * 2 + 3]; for (int i = 0; i < half * 2 + 3; i++) for (int j = 0; j < half * 2 + 3; j++) g[i, j] = H(i - half - 1, j - half - 1);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 nm, float slope) { int o = w.Count; w.Add(a); w.Add(b); w.Add(c); w.Add(d); for (int q = 0; q < 4; q++) { n.Add(nm); cl.Add(new Color(0f, 0f, slope)); } t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3); }
            for (int i = 1; i < half * 2 + 2; i++) for (int j = 1; j < half * 2 + 2; j++)
            {
                float h = g[i, j]; if (h < 0f) continue; float x = (i - half - 1.5f) * cell, z = (j - half - 1.5f) * cell + 3200f, x1 = x + cell, z1 = z + cell; Quad(new(x, h, z), new(x, h, z1), new(x1, h, z1), new(x1, h, z), Vector3.up, 0f);
                void Side(int di, int dj, float px, float pz, float qx, float qz) { float l = g[i + di, j + dj]; if (l < h) Quad(new(px, l, pz), new(px, h, pz), new(qx, h, qz), new(qx, l, qz), new Vector3(di, 0f, dj), .3f); }
                Side(-1, 0, x, z1, x, z); Side(1, 0, x1, z, x1, z1); Side(0, -1, x, z, x1, z); Side(0, 1, x1, z1, x, z1);
            }
            var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(w); m.SetNormals(n); m.SetColors(cl); m.SetTriangles(t, 0); m.RecalculateBounds(); m.UploadMeshData(true); Models.AddMesh(root, "FarIsles", m, new Material(Shader.Find("BlockfallSkies/Ground")), Vector3.zero, Vector3.one);
        }

        private static void Slab(Transform root, Material mat, float x, float z, float w, float d, float y)
        {
            var m = new Mesh();
            m.vertices = new[] { new Vector3(-w / 2, 0, -d / 2), new Vector3(-w / 2, 0, d / 2), new Vector3(w / 2, 0, d / 2), new Vector3(w / 2, 0, -d / 2) };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }; m.colors = new[] { Color.green, Color.green, Color.green, Color.green };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 }; m.RecalculateBounds();
            Models.AddMesh(root, "Paving", m, mat, new Vector3(x, y, z), Vector3.one);
        }

        private static void Sea(Transform root)
        {
            const int seg = 72; var v = new Vector3[seg + 1]; var nm = new Vector3[seg + 1]; var t = new int[seg * 3]; nm[seg] = Vector3.up;
            for (int i = 0; i < seg; i++) { float a = i * Mathf.PI * 2f / seg; v[i] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 36000f; nm[i] = Vector3.up; t[i * 3] = seg; t[i * 3 + 1] = i; t[i * 3 + 2] = (i + 1) % seg; }
            var m = new Mesh { vertices = v, normals = nm, triangles = t }; m.RecalculateBounds();
            Models.AddMesh(root, "Sea", m, new Material(Shader.Find("BlockfallSkies/Water")), Vector3.zero, Vector3.one).receiveShadows = false;
        }

        // -- City -----------------------------------------------------------------------------------
        private static readonly string[] Walls = { "#8E8577", "#A39A8A", "#7A5747", "#6A6E72", "#9C8F7A", "#5C5650", "#B0A898", "#844F3C", "#74797C" };
        private static readonly string[] Glass = { "#33434F", "#3D4A50", "#2B3A46", "#4A4F52", "#36464A" };
        private static readonly string[] Tiles = { "#6B3A2A", "#5A3226", "#4B4744", "#74432F" };
        private static readonly List<Rect> Reserved = new();
        private static Color Pick(string[] set) => Palette.Hex(set[_rng.Next(set.Length)]).linear * R(.85f, 1.15f);

        private static void City(Transform root)
        {
            for (int ci = -24; ci < 24; ci += 6)
            for (int cj = 5; cj < 53; cj += 6)
            {
                var w = new MeshWriter(); Destruction.OpenChunk();
                for (int i = ci; i < ci + 6; i++)
                for (int j = cj; j < cj + 6; j++) Block(w, i, j);
                if (w.Count > 0) Destruction.CloseChunk(w.Build("CityBlocks", _facade, root));
            }
        }

        private static void Block(MeshWriter w, int i, int j)
        {
            float l = i * PitchX + (i % 4 == 0 ? 13f : 7.5f) + 5f, r = (i + 1) * PitchX - ((i + 1) % 4 == 0 ? 13f : 7.5f) - 5f;
            float b = j * PitchZ + (j % 4 == 0 ? 13f : 7.5f) + 5f, t = (j + 1) * PitchZ - ((j + 1) % 4 == 0 ? 13f : 7.5f) - 5f;
            if (World.Urban(l, b) < .95f || World.Urban(r, b) < .95f || World.Urban(l, t) < .95f || World.Urban(r, t) < .95f) return;
            var rect = Rect.MinMaxRect(l, b, r, t);
            foreach (var q in Reserved) if (q.Overlaps(rect)) return;
            float cx = (l + r) / 2f, cz = (b + t) / 2f, W = r - l, D = t - b;
            float core = Mathf.Min(Vector2.Distance(new(cx, cz), new(350f, 1950f)), Vector2.Distance(new(cx, cz), new(-900f, 2350f)) * 1.35f);
            // Street lamps along the avenues
            if (i % 4 == 0) for (int k = 0; k < 3; k++) StreetLamp(w, new(l - 3f, b + (k + .5f) * D / 3f), new(-3f, 0f)); if (j % 4 == 0) for (int k = 0; k < 4; k++) StreetLamp(w, new(l + (k + .5f) * W / 4f, b - 3f), new(0f, -3f));
            if (Chance(.06f)) return;                                                             // open square or park
            bool harbour = cx > 1250f && cz < 2300f, old = cx < -1500f;
            if (core < 800f)
            {
                float peak = Mathf.Lerp(255f, 95f, core / 800f);
                if (Chance(.35f)) Tower(w, new(cx, cz), Mathf.Min(W, 62f), Mathf.Min(D, 56f), R(.65f, 1f) * peak);
                else for (int k = 0; k < 2; k++) Tower(w, new(cx + (k == 0 ? -1 : 1) * W * .255f, cz), W * .44f, D * R(.6f, .95f), R(.4f, .85f) * peak);
            }
            else if (harbour)
            {
                for (int k = 0; k < 2; k++) if (Chance(.85f)) { float h = R(9f, 16f); var c = new Vector2(cx, cz + (k == 0 ? -1 : 1) * D * .26f); Simple(w, c, W * .92f, D * .42f, h, MeshWriter.Warehouse, Pick(Walls) * .8f, false); }
            }
            else
            {
                int nx = core < 1500f ? 2 : 3; float lotW = W / nx, lotD = D / 2f;
                for (int a = 0; a < nx; a++)
                for (int c = 0; c < 2; c++)
                {
                    if (Chance(.08f)) continue;
                    float h = core < 1500f ? R(18f, 62f) : old ? R(9f, 19f) : R(8f, 30f);
                    float bw = lotW * R(.82f, .98f), bd = lotD * R(.62f, .92f); var p = new Vector2(l + lotW * (a + .5f), b + lotD * (c + .5f) + (c == 0 ? -1 : 1) * (lotD - bd) * .5f);
                    Simple(w, p, bw, bd, Mathf.Round(h / 3.3f) * 3.3f, h > 34f && Chance(.4f) ? MeshWriter.Ribbon : MeshWriter.Punched, Pick(Walls), h < 15f && Chance(old ? .95f : .6f));
                }
            }
        }

        private static void StreetLamp(MeshWriter w, Vector2 p, Vector2 arm)
        {
            float y = World.CityY; var grey = new Color(.12f, .13f, .14f); w.Box(p, .5f, .5f, y, y + 8f, grey, grey, .3f, MeshWriter.Plain, y); w.Box(p + arm * .5f, Mathf.Abs(arm.x) + .5f, Mathf.Abs(arm.y) + .5f, y + 8f, y + 8.5f, grey, grey, .3f, MeshWriter.Plain, y);
            w.Box(p + arm, 1.2f, 1.2f, y + 7.4f, y + 8f, new Color(1f, .68f, .3f), grey, R(0f, 1f), MeshWriter.Light, y);
        }

        private static readonly Color RoofGrey = new(.13f, .13f, .13f);
        private static Bounds Vol(Vector2 c, float w, float d, float top) => new(new Vector3(c.x, top / 2f, c.y), new Vector3(w, top, d));

        private static float Snap(float v) => Mathf.Max(1f, Mathf.Round(v));

        /// <summary>Raised rim around a flat roof.</summary>
        private static void Parapet(MeshWriter w, Vector2 c, float bw, float bd, float y, Color col, float seed)
        {
            foreach (float s in new[] { -1f, 1f }) { w.Box(c + new Vector2(0f, s * (bd / 2f - .25f)), bw + .5f, 1f, y, y + 1f, col, col * .8f, seed, MeshWriter.Plain, y); w.Box(c + new Vector2(s * (bw / 2f - .25f), 0f), 1f, bd - 1f, y, y + 1f, col, col * .8f, seed, MeshWriter.Plain, y); }
        }

        private static void Billboard(MeshWriter w, Vector2 c, float width, float height, float y, bool alongX, float seed)
        {
            Color col = Color.HSVToRGB(new[] { .13f, .5f, .92f, .02f, .55f }[_rng.Next(5)], .7f, 1f); R(0f, 1f); foreach (float s in new[] { -.35f, .35f }) w.Box(c + (alongX ? new Vector2(s * width, 0f) : new Vector2(0f, s * width)), .5f, .5f, y, y + 2f, RoofGrey, RoofGrey, seed, MeshWriter.Plain, y);
            w.Box(c, alongX ? width : 1f, alongX ? 1f : width, y + 2f, y + 2f + height, col, RoofGrey, seed, MeshWriter.Billboard, y + 2f);
        }

        private static void Simple(MeshWriter w, Vector2 c, float bw, float bd, float h, float style, Color wall, bool pitched)
        {
            float seed = R(0f, 1f), g = World.CityY - .5f; bw = Snap(bw); bd = Snap(bd); h = Snap(h); float top = World.CityY + h; c = new Vector2(Mathf.Round(c.x * 2f) / 2f, Mathf.Round(c.y * 2f) / 2f);
            w.Box(c, bw, bd, g, top, wall, RoofGrey, seed, style, World.CityY);
            if (pitched) { Color tile = Pick(Tiles); int n = Mathf.Min(5, (int)(Mathf.Min(bw, bd) / 4f)); for (int k = 0; k < n; k++) { bool x = bw > bd; float i = k * 4f - 1f; w.Box(c, bw - (x ? 0f : i), bd - (x ? i : 0f), top + k, top + k + 1f, tile, tile, seed, MeshWriter.Plain, top); } }
            else
            {
                Parapet(w, c, bw, bd, top, wall * 1.15f, seed);
                if (style != MeshWriter.Warehouse && bw > 26f && bd > 22f && Chance(.4f)) { float h2 = Snap(R(6f, 14f)); w.Box(c, Snap(bw * .6f), Snap(bd * .6f), top, top + h2, wall, RoofGrey, seed, style, World.CityY); Parapet(w, c, Snap(bw * .6f), Snap(bd * .6f), top + h2, wall * 1.15f, seed); }
                else if (Chance(.12f)) Billboard(w, c + new Vector2(0f, -bd * .4f), Snap(Mathf.Min(bw * .7f, 14f)), 6f, top, true, seed);
                for (int k = 0; k < 4; k++) { var p = c + new Vector2(Mathf.Round(R(-.34f, .34f) * bw), Mathf.Round(R(-.34f, .34f) * bd)); w.Box(p, Snap(R(2f, 6f)), Snap(R(2f, 5f)), top, top + Snap(R(1f, 3.4f)), new Color(.22f, .23f, .24f), new Color(.17f, .17f, .18f), seed, MeshWriter.Plain, top); }
                if (Chance(.1f)) w.Box(c + new Vector2(bw * .5f + .5f, 0f), 1f, 2f, World.CityY + 5f, top - 1f, Color.HSVToRGB(R(.45f, .95f), .75f, 1f), RoofGrey, seed, MeshWriter.Light, top);
            }
            var vol = Vol(c, bw, bd, top); Solids.Add(vol); Destruction.Register(vol, vol, seed, wall);
        }

        private static void Tower(MeshWriter w, Vector2 c, float bw, float bd, float h)
        {
            float seed = R(0f, 1f), g = World.CityY - .5f, y = World.CityY; bool glass = Chance(.45f); bw = Snap(bw); bd = Snap(bd); h = Snap(h); c = new Vector2(Mathf.Round(c.x), Mathf.Round(c.y));
            Color wall = glass ? Pick(Glass) * 1.5f : Pick(Walls), trim = glass ? new Color(.30f, .34f, .38f) : wall * 1.3f; float style = glass ? MeshWriter.Curtain : Chance(.4f) ? MeshWriter.Ribbon : MeshWriter.Punched;
            float pod = Snap(R(9f, 22f)); w.Box(c, bw, bd, g, y + pod, wall * .9f, RoofGrey, seed, MeshWriter.Ribbon, y); Parapet(w, c, bw, bd, y + pod, trim, seed);
            Solids.Add(Vol(c, bw, bd, y + pod));
            float tw = Snap(bw * R(.68f, .86f)), td = Snap(bd * R(.68f, .86f)), top = y + h; int form = _rng.Next(5);
            void Shaft(Vector2 o, float sx, float sz, float a, float b) { w.Box(o, sx, sz, a, b, wall, RoofGrey, seed, style, y); w.Box(o, sx + 1f, sz + 1f, b - 1f, b + .5f, trim, RoofGrey, seed, MeshWriter.Plain, y); }
            if (form is 0 or 2)                                                                   // art-deco tiers
            {
                int n = form == 0 ? 3 : 6; float a = y + pod, sx = tw, sz = td; for (int k = 0; k < n; k++) { float b = Snap(y + pod + (h - pod) * Mathf.Pow((k + 1f) / n, .62f)); Shaft(c, sx, sz, a, b); a = b; if (k < n - 1) { sx = Snap(sx - tw * .62f / n - 1f); sz = Snap(sz - td * .62f / n - 1f); } } tw = sx; td = sz; top = a;
            }
            else if (form == 1) { Shaft(c, tw, Snap(td * .62f), y + pod, top - 8f); Shaft(c, Snap(tw * .62f), td, y + pod, top); }        // cross plan
            else if (form == 3) { Shaft(c, tw, td, y + pod, top); foreach (float s in new[] { -1f, 1f }) w.Box(c + new Vector2(s * tw * .5f, 0f), 2f, Snap(td * .3f), y + pod, top + 4f, trim, RoofGrey, seed, MeshWriter.Plain, y); }   // pilasters
            else { Shaft(c - new Vector2(Snap(tw * .15f), 0f), Snap(tw * .7f), td, y + pod, top); Shaft(c + new Vector2(Snap(tw * .3f), 0f), Snap(tw * .42f), Snap(td * .8f), y + pod, Snap(y + h * .78f)); }
            var shaft = Vol(c, bw * .8f, bd * .8f, top); Solids.Add(shaft); Destruction.Register(Vol(c, bw, bd, y + pod), shaft, seed, wall);
            for (int k = 0; k < 3; k++) { float q = .5f - k * .13f; w.Box(c, Snap(tw * q), Snap(td * q), top + k * 3f, top + k * 3f + 3f, k == 1 ? trim : new Color(.18f, .18f, .2f), RoofGrey, seed, MeshWriter.Plain, top); } top += 9f;
            if (h > 100f) { if (Chance(.65f)) { float m = Snap(R(12f, 36f)); w.Box(c, 3f, 3f, top, top + m * .4f, trim, RoofGrey, seed, MeshWriter.Plain, top); w.Box(c, 1f, 1f, top, top + m, trim, RoofGrey, seed, MeshWriter.Plain, top); top += m; } }
            w.Box(c, 2f, 2f, top, top + 2f, new Color(1f, .06f, .03f), new Color(1f, .06f, .03f), seed, MeshWriter.Light, top);
            if (Chance(.4f)) { bool cyan = Chance(.6f); w.Box(c + new Vector2(0f, -td * .5f - .5f), 2f, 1f, y + pod + 4f, y + h * .7f, cyan ? new Color(.15f, .75f, 1f) : Color.HSVToRGB(R(.8f, 1f), .8f, 1f), RoofGrey, seed, MeshWriter.Light, y); }
            if (Chance(.45f)) Billboard(w, c + new Vector2(0f, -bd * .46f), Snap(Mathf.Min(bw * .6f, 18f)), 8f, y + pod, true, seed);
        }

        // -- Airbase --------------------------------------------------------------------------------
        public static Mesh Merge(List<(Vector3 pos, Vector3 size)> boxes)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); var src = cube.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(cube);
            var ci = new CombineInstance[boxes.Count]; for (int i = 0; i < ci.Length; i++) ci[i] = new CombineInstance { mesh = src, transform = Matrix4x4.TRS(boxes[i].pos, Quaternion.identity, boxes[i].size) };
            var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.CombineMeshes(ci); var c = new Color[m.vertexCount]; System.Array.Fill(c, Color.white); m.colors = c; return m;
        }

        private static void Airbase(Transform root)
        {
            float y = World.RunwayY, len = World.RunwayZ1 - World.RunwayZ0, mid = (World.RunwayZ0 + World.RunwayZ1) / 2f;
            Models.AddMesh(root, "Runway", Merge(new() { (new(0f, y - .04f, mid), new(48f, .1f, len)) }), Models.Mat("Road"), Vector3.zero, Vector3.one);
            var paint = new List<(Vector3, Vector3)>(); var warm = new List<(Vector3, Vector3)>(); var red = new List<(Vector3, Vector3)>(); var green = new List<(Vector3, Vector3)>(); var blue = new List<(Vector3, Vector3)>();
            for (float z = World.RunwayZ0 + 90f; z < World.RunwayZ1 - 90f; z += 60f) paint.Add((new(0f, y + .03f, z), new(.9f, .02f, 32f)));
            foreach (float s in new[] { -1f, 1f })
            {
                paint.Add((new(s * 22.6f, y + .03f, mid), new(.9f, .02f, len - 20f)));
                for (int k = 0; k < 6; k++) foreach (float z in new[] { World.RunwayZ0 + 30f, World.RunwayZ1 - 30f }) paint.Add((new(s * (3f + k * 3.4f), y + .03f, z), new(1.8f, .02f, 30f)));
                foreach (float z in new[] { World.RunwayZ0 + 400f, World.RunwayZ1 - 400f }) paint.Add((new(s * 9f, y + .03f, z), new(6f, .02f, 45f)));
                for (float z = World.RunwayZ0; z <= World.RunwayZ1; z += 60f) warm.Add((new(s * 25.5f, y + .35f, z), new(.35f, .5f, .35f)));
                for (float z = -1500f; z <= -420f; z += 40f) blue.Add((new(s > 0 ? 121f : 419f, y + .3f, z), new(.3f, .5f, .3f)));
            }
            for (float x = -22f; x <= 22f; x += 3f) { green.Add((new(x, y + .3f, World.RunwayZ0 - 3f), new(.4f, .5f, .4f))); red.Add((new(x, y + .3f, World.RunwayZ1 + 3f), new(.4f, .5f, .4f))); }
            for (float z = World.RunwayZ0 - 60f; z > World.RunwayZ0 - 260f; z -= 30f) for (float x = -6f; x <= 6f; x += 3f) warm.Add((new(x, y + 1f, z), new(.4f, .4f, .4f)));
            Models.AddMesh(root, "RunwayPaint", Merge(paint), Models.Mat("White"), Vector3.zero, Vector3.one);
            Models.AddMesh(root, "EdgeLights", Merge(warm), Models.Mat("EmWhite"), Vector3.zero, Vector3.one);
            Models.AddMesh(root, "ThresholdLights", Merge(green), Models.Mat("EmGreen"), Vector3.zero, Vector3.one);
            Models.AddMesh(root, "EndLights", Merge(red), Models.Mat("EmRed"), Vector3.zero, Vector3.one);
            Models.AddMesh(root, "TaxiLights", Merge(blue), Models.Mat("EmCyan"), Vector3.zero, Vector3.one);

            for (int i = 0; i < 4; i++) { Models.Place("Hangar", new(455f, 6f, -1380f + i * 95f), -90f); Lamp(new(405f, 22f, -1380f + i * 95f), Palette.Hex("#FFC680"), 90f, 900f); }
            Models.Place("Control_Tower", new(440f, 6f, -900f), -90f);
            foreach (float z in new[] { -1300f, -1240f }) { var parked = Models.Place("Freighter", new(330f, 9.1f, z), -90f).transform; LandingGear.Fit(parked, parked, true, Livery.Freighter, false, true); }
            for (int i = 0; i < 3; i++) Models.Place("Fuel_Truck", new(240f, 6.05f, -1120f + i * 9f), 90f);
            var tanks = new MeshWriter();
            for (int i = 0; i < 6; i++) { var p = new Vector2(-180f - (i % 2) * 48f, -1300f + (i / 2) * 48f); foreach (var (sx, sz) in new[] { (30f, 12f), (26f, 20f), (20f, 26f), (12f, 30f) }) tanks.Box(p, sx, sz, 5f, 20f + sx * .02f, new Color(.55f, .55f, .53f), new Color(.4f, .4f, .4f), .3f, MeshWriter.Plain, 6f); Solids.Add(Vol(p, 30f, 30f, 20f)); }
            for (int i = 0; i < 5; i++) { var p = new Vector2(500f, -760f + i * 55f); tanks.Box(p, 34f, 44f, 5f, 6f + 9f + i % 2 * 3.3f, new Color(.42f, .4f, .36f), RoofGrey, .1f * i, MeshWriter.Punched, 6f); Solids.Add(Vol(p, 34f, 44f, 16f)); }
            tanks.Build("AirbaseBuildings", _facade, root);
        }

        private static void Lamp(Vector3 p, Color c, float range, float intensity)
        {
            var l = new GameObject("Lamp").AddComponent<Light>(); l.transform.position = p; l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
        }

        // -- Landmarks ------------------------------------------------------------------------------
        private static void Structures(Transform root)
        {
            Reserved.Clear();
            // Suspension bridge from the airbase to downtown, with approach ramps
            const float bx = 520f;
            Models.Place("Bay_Bridge", new(bx, 0f, 480f), 0f, false);
            Solids.Outline(new Bounds(new(bx, 44f, 480f), new(30f, 6f, 1200f)));
            foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { 140f, 820f }) Solids.Outline(new Bounds(new(bx + s * 17f, 80f, z), new(8f, 172f, 11f)));
            foreach (float z in new[] { 140f, 820f }) Solids.Outline(new Bounds(new(bx, 144f, z), new(34f, 40f, 6f)));
            Ramp(root, new(bx, 44.5f, 1078f), new(bx, 6.4f, 1560f)); Ramp(root, new(bx, 44.5f, -118f), new(bx, 6.4f, -420f));
            Reserved.Add(Rect.MinMaxRect(bx - 20f, 900f, bx + 20f, 1575f));

            Models.Place("Stadium", new(1300f, 6f, 2850f), 0f); Reserved.Add(Rect.MinMaxRect(1165f, 2740f, 1435f, 2960f));
            foreach (var p in new[] { new Vector3(845f, 6f, 2150f), new Vector3(-455f, 6f, 1850f), new Vector3(-1235f, 6f, 2650f) })
            {
                Models.Place("Tower_Crane", p, 40f, false, 1.25f); Reserved.Add(Rect.MinMaxRect(p.x - 25f, p.z - 25f, p.x + 25f, p.z + 25f));
                var w = new MeshWriter(); for (int k = 0; k < 11; k++) { w.Box(new(p.x + 20f, p.z), 26f, 34f, 6f + k * 4f, 6.5f + k * 4f, new Color(.4f, .39f, .37f), new Color(.35f, .34f, .33f), .2f, MeshWriter.Plain, 6f); foreach (float x in new[] { 9f, 20f, 31f }) foreach (float z in new[] { -15f, 0f, 15f }) w.Box(new(p.x + x, p.z + z), .8f, .8f, 6f + k * 4f, 10f + k * 4f, new Color(.4f, .39f, .37f), RoofGrey, .2f, MeshWriter.Plain, 6f); }
                w.Build("BuildingFrame", _facade, root); Solids.Add(Vol(new(p.x + 20f, p.z), 26f, 34f, 50f)); Solids.Outline(Vol(new(p.x, p.z), 4f, 4f, 118f));
            }
            Models.Place("Lighthouse", new(-1900f, World.Height(-1900f, -500f) - .5f, -500f)); Lamp(new(-1900f, World.Height(-1900f, -500f) + 36f, -500f), Palette.Hex("#FFE2A8"), 400f, 9000f);
            foreach (var (p, yaw) in new[] { (new Vector3(-700f, 0f, 260f), 90f), (new Vector3(1660f, 0f, 1250f), 0f), (new Vector3(1700f, 0f, 250f), 90f), (new Vector3(-2300f, 0f, -1300f), 90f) }) Models.Place("Container_Ship", p, yaw);
            for (int i = 0; i < 4; i++)
            {
                float z = 980f + i * 110f, x = 1960f; while (x < 2300f && World.Height(x, z) < 1.5f) x += 6f;
                Models.Place("Harbor_Crane", new(x + 16f, Mathf.Max(3f, World.Height(x + 16f, z)) - 1f, z), -90f, false); Solids.Outline(new Bounds(new(x + 16f, 25f, z), new(30f, 56f, 22f)));
            }
        }

        private static void Ramp(Transform root, Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; var go = Models.AddMesh(root, "BridgeRamp", Merge(new() { (Vector3.zero, Vector3.one) }), Models.Mat("Road"), (a + b) / 2f, new Vector3(28f, 1.4f, d.magnitude), true);
            go.transform.rotation = Quaternion.LookRotation(d); Obstacles.Solid(go.gameObject);
            var piers = new List<(Vector3, Vector3)>(); for (float t = 0f; t < .85f; t += .12f) { var p = Vector3.Lerp(a, b, t); piers.Add((new(p.x, (p.y + 1f) / 2f, p.z), new(16f, p.y - 1.5f, 3f))); }
            Obstacles.Solid(Models.AddMesh(root, "RampPiers", Merge(piers), Models.Mat("Concrete"), Vector3.zero, Vector3.one, true).gameObject);
        }

        private static void CoastRoad(Transform root)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var dash = new MeshWriter();
            int k = 0;
            for (float d = 0f; d <= World.RoadLength; d += 8f, k++)
            {
                Vector3 p = World.RoadAt(d, out var f), r = Vector3.Cross(Vector3.up, f).normalized; bool bridge = Mathf.Abs(p.z - World.Gorge.z) < 126f && p.x < -3950f && p.x > -4150f;
                p.y += bridge ? -.4f : .35f;
                v.Add(p - r * 5.5f); v.Add(p + r * 5.5f); n.Add(Vector3.up); n.Add(Vector3.up); c.Add(Color.white); c.Add(Color.white);
                if (k > 0) { int o = k * 2 - 2; t.AddRange(new[] { o, o + 2, o + 1, o + 1, o + 2, o + 3 }); }
                if (k % 2 == 0 && !bridge) { Vector3 u = p + Vector3.up * .05f, e = u + f * 4f; dash.Quad(u - r * .12f, e - r * .12f, e + r * .12f, u + r * .12f, Vector2.zero, Vector2.one, new Color(.6f, .6f, .55f), .1f, MeshWriter.Plain); }
            }
            var m = new Mesh(); m.SetVertices(v); m.SetNormals(n); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds();
            Models.AddMesh(root, "CoastRoad", m, Models.Mat("Road"), Vector3.zero, Vector3.one); dash.Build("RoadMarkings", _facade, root);
            Models.Place("Truss_Bridge", World.Gorge, 0f, false); Solids.Outline(new Bounds(World.Gorge, new(18f, 4f, 250f)));

            // St. Orsa's hospital
            var h = new MeshWriter(); float y = World.Hospital.y; var white = new Color(.62f, .62f, .58f);
            void B(float x, float z, float w, float d, float ht, float style) { var ctr = new Vector2(World.Hospital.x + x, World.Hospital.z + z); h.Box(ctr, w, d, y - 6f, y + ht, white, RoofGrey, .42f, style, y); Solids.Add(new Bounds(new(ctr.x, y + ht / 2f, ctr.y), new(w, ht, d))); }
            B(0, 40, 96, 22, 30, 0); B(-37, 8, 22, 46, 23, 0); B(37, 8, 22, 46, 23, 0); B(0, 24, 34, 14, 9, 2); B(0, 40, 24, 16, 41, 2);
            foreach (var (w0, h0) in new[] { (9f, 2.6f), (2.6f, 9f) }) h.Box(new(World.Hospital.x, World.Hospital.z + 31.8f), w0, .5f, y + 36f - h0 / 2f, y + 36f + h0 / 2f, new Color(1f, .05f, .03f), RoofGrey, .42f, MeshWriter.Light, y);
            Grounds(h, y); h.Build("Hospital", _facade, root);
        }

        /// <summary>Everything that makes St. Orsa's a place: more wards, a chapel, a walled forecourt with ambulances, tents and a helipad, and the village along the ridge.</summary>
        private static void Grounds(MeshWriter h, float y)
        {
            Vector2 At(float x, float z) => new(World.Hospital.x + x, World.Hospital.z + z); Color stone = new(.44f, .42f, .38f), cream = new(.58f, .55f, .47f), brick = new(.36f, .2f, .15f), white = new(.66f, .66f, .63f), slate = new(.13f, .14f, .17f), tile = new(.3f, .12f, .08f), red = new(.62f, .05f, .04f), tar = new(.07f, .072f, .078f), lamp = new(1f, .78f, .45f);
            void Part(float x, float z, float w, float d, float lo, float hi, Color c, float style = MeshWriter.Plain, bool solid = false, Color? roof = null) { h.Box(At(x, z), w, d, y + lo, y + hi, c, roof ?? c, .37f + x * .013f, style, y); if (solid || hi > 2.5f) { var p = At(x, z); Solids.Add(new Bounds(new(p.x, y + hi / 2f, p.y), new(w, hi, d))); } }
            // Wards, laundry, generator house and a chapel with a bell tower
            Part(-84, 38, 28, 44, -6, 15, cream, 0, true, RoofGrey); Part(84, 34, 28, 52, -6, 18, brick, 0, true, RoofGrey); Part(0, 82, 70, 20, -6, 13, cream, 0, true, RoofGrey); Part(-60, 40, 22, 6, 5, 9, white, 2); Part(60, 40, 22, 6, 5, 9, white, 2); Part(88, -26, 22, 16, -6, 8, stone, MeshWriter.Warehouse, true, RoofGrey); foreach (float x in new[] { 82f, 88f, 94f }) Part(x, -26, 2.2f, 2.2f, 8, 13.5f, slate);
            Part(-88, -22, 15, 28, -6, 9, stone, MeshWriter.Punched, true); h.Gable(At(-88, -22), 15, 28, y + 9, 7, tile, stone, .3f, false); Part(-88, -40, 8, 8, -6, 21, stone, MeshWriter.Punched, true); for (int i = 0; i < 4; i++) Part(-88, -40, 8 - i * 2, 8 - i * 2, 21 + i * 2.2f, 23.2f + i * 2.2f, tile);
            foreach (var (x, z) in new[] { (-20f, 40f), (22f, 40f), (-37f, 0f), (37f, 14f) }) { float top = x is -20f or 22f ? 30f : 23f; Part(x, z, 7, 5, top, top + 2.6f, slate); Part(x + 6, z, 3, 3, top, top + 1.8f, stone); } Part(8, 40, .5f, .5f, 41, 52, slate); Part(8, 40, .9f, .9f, 52, 52.9f, red, MeshWriter.Light);
            // Forecourt, drive, steps and the lit entrance
            Part(2, -47, 116, 60, -2, .12f, tar); Part(0, 14.5f, 38, 5, -1, .5f, stone); Part(0, 11.5f, 38, 3, -1, .28f, stone); foreach (float x in new[] { -13f, 13f }) Part(x, 13, 1.2f, 1.2f, 0, 8, white); Part(0, 13, 32, 7, 8, 9, white); Part(0, 9.4f, 18, .3f, 8.15f, 8.85f, red, MeshWriter.Light); for (int i = -6; i <= 6; i++) Part(i * 8f, -31, .3f, 5, .12f, .17f, white);
            // Wall and gate, open where the coast road comes in
            void Wall(float x, float z, float w, float d) => Part(x, z, w, d, -8, 2.6f, stone, MeshWriter.Plain, true); Wall(-68, -92, 78, 1.6f); Wall(66, -92, 82, 1.6f); Wall(-107, 0, 1.6f, 186); Wall(107, 0, 1.6f, 186); foreach (float x in new[] { -28f, 24f }) { Part(x, -92, 4, 4, -8, 5.4f, stone, MeshWriter.Plain, true); Part(x, -92, 1.8f, 1.8f, 5.4f, 7, lamp, MeshWriter.Light); }
            // Helipad
            Part(74, -66, 30, 30, -3, .5f, new(.2f, .21f, .22f)); foreach (float x in new[] { -4f, 4f }) Part(74 + x, -66, 1.6f, 12, .5f, .58f, white); Part(74, -66, 8, 1.6f, .5f, .58f, white); foreach (float a in new[] { -14f, 14f }) foreach (float b in new[] { -14f, 14f }) Part(74 + a, -66 + b, .8f, .8f, .5f, 1.1f, lamp, MeshWriter.Light);
            // Ambulances and the overflow tents
            foreach (var (x, z) in new[] { (-46f, -33f), (-38f, -33f), (-30f, -33f), (42f, -33f), (50f, -33f) }) { Part(x, z, 2.5f, 4.6f, .75f, 3.1f, white); Part(x, z - 3.2f, 2.4f, 1.9f, .75f, 2.3f, white); Part(x, z - 3.55f, 2.2f, 1.3f, 1.5f, 2.2f, slate); Part(x, z, 2.56f, 4.62f, 1.5f, 1.85f, red); Part(x, z - 1.6f, 1.6f, .5f, 3.1f, 3.4f, red, MeshWriter.Light); foreach (float s in new[] { -1.05f, 1.05f }) foreach (float e in new[] { -2.9f, 1.4f }) Part(x + s, z + e, .5f, 1f, .12f, 1.05f, slate); }
            for (int i = 0; i < 4; i++) { float x = -78 + i * 13f; Part(x, -72, 9, 14, -1, 2.6f, white, MeshWriter.Plain, true); h.Gable(At(x, -72), 9, 14, y + 2.6f, 2.6f, white, white, .5f, false); Part(x, -79.2f, 3, .3f, .1f, 2.2f, lamp, MeshWriter.Light); Part(x, -64.8f, 1.8f, .2f, 1.7f, 2.2f, red); Part(x, -64.8f, .5f, .2f, 1.05f, 2.85f, red); }
            // Lamps, hedges and benches
            foreach (var (x, z) in new[] { (-54f, -20f), (-54f, -56f), (-20f, -20f), (20f, -20f), (54f, -20f), (54f, -50f), (-14f, -76f), (30f, -76f), (-70f, 4f), (70f, 2f) }) { Part(x, z, .35f, .35f, 0, 6.4f, slate); Part(x, z, 1.1f, 1.1f, 6.4f, 7.1f, lamp, MeshWriter.Light); } foreach (float x in new[] { -44f, -29f, 29f, 44f }) { Part(x, -16.4f, 11, 1.8f, -1, 1.3f, new(.07f, .13f, .05f)); Part(x, -18.6f, 4, .9f, .4f, .7f, new(.24f, .15f, .08f)); }
            // The village: houses along the last bends of the road and down the shoulder of the ridge
            var rng = new System.Random(41); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a); Color[] walls = { cream, stone, brick, new(.5f, .47f, .42f), new(.38f, .42f, .44f) };
            for (float d = World.RoadLength - 980f; d < World.RoadLength - 170f; d += 34f) foreach (float s in new[] { -1f, 1f })
            {
                if (rng.NextDouble() < .2) continue; Vector3 p = World.RoadAt(d + R(-7f, 7f), out var f) + Vector3.Cross(Vector3.up, f) * (s * R(21f, 33f)); if (new Vector2(p.x - World.Hospital.x, p.z - World.Hospital.z).magnitude < 128f || World.Block(p.x, p.z, out _)) continue; float w = R(9f, 14f), l = R(9f, 15f), g = World.Height(p.x, p.z), t = R(4.5f, 8.5f); bool wide = rng.Next(2) == 0; Color c = walls[rng.Next(walls.Length)]; var at = new Vector2(p.x, p.z); h.Box(at, w, l, g - 9f, g + t, c, tile, R(0f, 1f), MeshWriter.Punched, g); h.Gable(at, w, l, g + t, R(3f, 4.6f), rng.Next(3) == 0 ? slate : tile, c, .4f, wide); h.Box(at + new Vector2(w * .28f, l * .22f), 1.3f, 1.3f, g + t, g + t + 5.6f, brick, brick, .4f, MeshWriter.Plain, g); Solids.Add(new Bounds(new(p.x, g + t * .5f + 1.5f, p.z), new(w, t + 3f, l)));
            }
        }

        private static void Trees(Transform root)
        {
            var kinds = new[] { "Tree_Pine", "Tree_Broad" }; var chunks = new Dictionary<(int, int, int), List<Matrix4x4>>();
            int planted = 0; void Add(int kind, float x, float z, float h)
            {
                var key = (kind + (planted++ % 3 == 0 ? 0 : 2), Mathf.FloorToInt(x / 1200f), Mathf.FloorToInt(z / 1200f)); if (!chunks.TryGetValue(key, out var l)) chunks[key] = l = new();
                var q = Quaternion.Euler(0f, 90f * _rng.Next(4), 0f); float size = R(.8f, 1.7f); l.Add(Matrix4x4.TRS(new(x, h - .3f, z), q, Vector3.one * size)); Obstacles.Tree(kinds[kind], new(x, h - .3f, z), size, key.Item1 >= 2);
            }
            for (int i = 0; i < 9000; i++)
            {
                float x = R(-6200f, 4200f), z = R(-3000f, 6500f), h = World.Height(x, z);
                if (h < 5f || h > 420f || World.Urban(x, z) > .02f || (x > -90f && x < 560f && z < 0f && z > -2900f)) continue;
                if (Mathf.PerlinNoise(x * .0022f + 50f, z * .0022f + 50f) < .47f) continue;
                bool nearRoad = false; for (int k = 0; k < World.Road.Count && !nearRoad; k += 2) { var q = World.Road[k]; nearRoad = (q.x - x) * (q.x - x) + (q.z - z) * (q.z - z) < 900f; }
                if (nearRoad || (new Vector2(x, z) - new Vector2(World.Hospital.x, World.Hospital.z)).sqrMagnitude < 14000f) continue;
                int kind = h > 60f || Chance(.3f) ? 0 : 1; for (int g = 0; g < 3; g++) { float gx = x + R(-16f, 16f), gz = z + R(-16f, 16f), gh = World.Height(gx, gz); if (gh > 4f) Add(kind, gx, gz, gh); }
            }
            foreach (var (x, z) in new[] { (-98f, -84f), (-98f, 8f), (-98f, 70f), (-70f, 74f), (-52f, 78f), (52f, 78f), (70f, 74f), (98f, 72f), (98f, 4f), (98f, -46f), (98f, -84f), (48f, -84f), (36f, -84f), (-64f, -8f), (-72f, -48f), (62f, -8f), (-34f, -86f), (52f, -66f), (-20f, 104f), (24f, 106f), (-60f, 104f), (62f, 102f) }) Add(1, World.Hospital.x + x, World.Hospital.z + z, World.Height(World.Hospital.x + x, World.Hospital.z + z));
            for (int i = -21; i < 21; i++) for (int j = 6; j < 45; j++) for (int k = 0; k < 2; k++) { float x = i * PitchX + (i % 4 == 0 ? 15f : 9.5f), z = (j + R(.2f, .8f)) * PitchZ; if (World.Urban(x, z) > .95f) Add(1, x, z, World.CityY); }
            _groves = root; _spare = new(); foreach (var (key, list) in chunks) if (key.Item1 < 2) Plant(root, kinds[key.Item1], list); else _spare.Add((kinds[key.Item1 - 2], list)); _more.Clear();
        }

        private static Transform _groves; private static List<(string kind, List<Matrix4x4> at)> _spare = new(); private static readonly List<GameObject> _more = new();
        /// <summary>Two thirds of the trees are optional: they are only built when the graphics level asks for them, and given back when it drops.</summary>
        public static void MoreTrees(bool on)
        {
            if (_groves == null || on == _more.Count > 0) return; Obstacles.SpareTrees = on; if (on) { foreach (var (kind, at) in _spare) _more.Add(Plant(_groves, kind, at)); return; }
            foreach (var g in _more) if (g != null) { Object.Destroy(g.GetComponent<MeshFilter>().sharedMesh); Object.Destroy(g); } _more.Clear();
        }

        private static GameObject Plant(Transform root, string kind, List<Matrix4x4> list)
        {
            {
                var src = Models.Spawn(kind); var mf = src.GetComponentInChildren<MeshFilter>(); var rend = mf.GetComponent<MeshRenderer>(); var local = mf.transform.localToWorldMatrix;
                var parts = new CombineInstance[mf.sharedMesh.subMeshCount];
                for (int s = 0; s < parts.Length; s++) { var ci = new CombineInstance[list.Count]; for (int i = 0; i < ci.Length; i++) ci[i] = new CombineInstance { mesh = mf.sharedMesh, subMeshIndex = s, transform = list[i] * local }; var part = new Mesh { indexFormat = IndexFormat.UInt32 }; part.CombineMeshes(ci); parts[s] = new CombineInstance { mesh = part }; }
                var mesh = new Mesh { indexFormat = IndexFormat.UInt32 }; mesh.CombineMeshes(parts, false, false); mesh.UploadMeshData(true);
                foreach (var p in parts) Object.Destroy(p.mesh);
                var made = Models.AddMesh(root, kind, mesh, null, Vector3.zero, Vector3.one, false); made.sharedMaterials = rend.sharedMaterials; Object.Destroy(src); return made.gameObject;
            }
        }

        private static void Lattice(Transform root)
        {
            for (int i = 0; i < Citadels.Length; i++)
            {
                var p = CitadelSpots[i]; var go = Citadels[i] = Models.Place("Lattice_Citadel", p, i * 47f, false); go.name = $"Citadel_{i}"; go.transform.SetParent(root);
                Solids.Outline(new Bounds(p, new(440f, 40f, 440f))); Solids.Outline(new Bounds(p + Vector3.up * 70f, new(110f, 110f, 110f)));
                go.AddComponent<Citadel>().Index = i; Atmosphere.RegisterCitadel(i, p);
            }
        }
    }

    /// <summary>Energy column under a citadel, tinted by its alert level.</summary>
    public class Citadel : MonoBehaviour
    {
        public int Index; public float Alert; private float _power = 1f; private Vector3 _home;
        private MaterialPropertyBlock _mpb; private MeshRenderer _outer, _inner; private readonly MeshRenderer[] _side = new MeshRenderer[4];

        private void Start()
        {
            _home = transform.position; _mpb = new MaterialPropertyBlock(); float h = transform.position.y - 40f;
            _outer = Models.AddMesh(null, "Beam", Models.Tube(true, 46f, 40f), Models.FxMat(3, true, Color.white), new(transform.position.x, 0f, transform.position.z), new(1f, h, 1f));
            _inner = Models.AddMesh(null, "BeamCore", Models.Tube(true, 20f, 18f), Models.FxMat(3, true, Color.white), new(transform.position.x, 0f, transform.position.z), new(1f, h, 1f));
            for (int k = 0; k < 4; k++) { Vector3 p = transform.TransformPoint(Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(204f, -50f, 0f)); _side[k] = Models.AddMesh(null, "SideBeam", Models.Tube(true, 9f, 9f), Models.FxMat(5, true, Color.white), p + Vector3.down * 260f, new(1f, 260f, 1f)); }
            Apply(); Dress();
        }

        // -- Life: hover, breathing beams, block rings climbing the beam, and tenders circling the platform ------
        private const int Rings = 5, Tenders = 5; private readonly MeshRenderer[] _ring = new MeshRenderer[Rings], _tender = new MeshRenderer[Tenders], _lamp = new MeshRenderer[Tenders]; private Quaternion _level; private float _sink; private int _look = -1; private static Mesh _ringMesh, _hullMesh, _lampMesh;
        private const float Period = 120f; private readonly MeshRenderer[] _flow = new MeshRenderer[3], _pulse = new MeshRenderer[2]; private float _foot, _kick; private bool _wet;

        /// <summary>A column of loose blocks that repeats every Period metres, so sliding it upward never shows a seam.</summary>
        private static void Column(List<(Vector3, Vector3, Quaternion)> into, Vector3 at, float height, float r0, float r1, float size, int per, int seed)
        {
            var rng = new System.Random(seed); float R() => (float)rng.NextDouble(); var one = new List<(Vector3 p, Vector3 s, Quaternion q)>(); for (int i = 0; i < per; i++) { float a = i * 2.4f + R(), r = Mathf.Lerp(r0, r1, R()), s = size * Mathf.Lerp(.45f, 1.2f, R()); one.Add((new Vector3(Mathf.Sin(a) * r, (i + R()) / per * Period, Mathf.Cos(a) * r), new Vector3(s, s * Mathf.Lerp(1f, 3.2f, R()), s), Quaternion.Euler(0f, R() * 90f, 0f))); }
            for (float y = -Period; y < height - Period * .5f; y += Period) foreach (var b in one) if (y + b.p.y < height - Period) into.Add((at + b.p + Vector3.up * y, b.s, b.q));
        }

        private static readonly Material[] Soft = new Material[2];
        /// <summary>Glow for the moving blocks, kept low so that a sky full of them stays easy on the eyes.</summary>
        private static Material Dim(bool red) { int i = red ? 1 : 0; if (Soft[i] == null) { Soft[i] = new Material(Models.Mat(red ? "EmRed" : "EmRing")); Soft[i].SetColor("_BaseColor", red ? new Color(.5f, .12f, .07f) : new Color(.16f, .42f, .55f)); Soft[i].SetColor("_Emission", (red ? new Color(1f, .22f, .1f) : new Color(.3f, .75f, .95f)).linear * .85f); } return Soft[i]; }

        private void Dress()
        {
            _level = transform.rotation; if (_ringMesh == null)
            {
                var l = new List<(Vector3, Vector3, Quaternion)>(); for (int k = 0; k < 12; k++) { var q = Quaternion.Euler(0f, k * 30f, 0f); l.Add((q * new Vector3(0f, 0f, 72f), new Vector3(k % 3 == 0 ? 24f : 14f, k % 3 == 0 ? 10f : 6f, 8f), q)); } _ringMesh = BoxMesh.Build(l);
                _hullMesh = BoxMesh.Build(new() { (Vector3.zero, new(8f, 5f, 20f), Quaternion.identity), (new(0f, 4f, -4f), new(6f, 3f, 9f), Quaternion.identity), (new(11f, 0f, -3f), new(7f, 3f, 9f), Quaternion.identity), (new(-11f, 0f, -3f), new(7f, 3f, 9f), Quaternion.identity) }); _lampMesh = BoxMesh.Build(new() { (new(0f, 0f, 11f), new(4f, 2.5f, 2f), Quaternion.identity), (new(11f, 0f, -8.5f), new(5f, 2f, 2f), Quaternion.identity), (new(-11f, 0f, -8.5f), new(5f, 2f, 2f), Quaternion.identity) });
            }
            _foot = Mathf.Max(World.Surface(_home), Solids.Top(new Vector3(_home.x, 0f, _home.z), 20f)); if (_foot > _home.y - 100f) _foot = World.Surface(_home); _wet = World.Height(_home.x, _home.z) < 0f; float tall = _home.y - 30f;
            for (int i = 0; i < 2; i++) { var l = new List<(Vector3, Vector3, Quaternion)>(); Column(l, Vector3.zero, tall, i == 0 ? 20f : 44f, i == 0 ? 40f : 58f, i == 0 ? 6f : 4f, 16, Index * 7 + i); _flow[i] = Models.AddMesh(null, "BeamBlocks", BoxMesh.Build(l), Models.Mat("EmRing"), new(_home.x, 0f, _home.z), Vector3.one); }
            { var l = new List<(Vector3, Vector3, Quaternion)>(); for (int k = 0; k < 4; k++) { Vector3 o = _level * Quaternion.Euler(0f, k * 90f, 0f) * new Vector3(204f, 0f, 0f); Column(l, o, 500f, 9f, 16f, 2.6f, 9, k); } _flow[2] = Models.AddMesh(null, "SideBlocks", BoxMesh.Build(l), Models.Mat("EmRing"), new(_home.x, _home.y - 560f, _home.z), Vector3.one); }
            for (int i = 0; i < 2; i++) _pulse[i] = Models.AddMesh(null, "FootRing", _ringMesh, Models.Mat("EmRing"), _home, Vector3.one);
            for (int i = 0; i < Rings; i++) _ring[i] = Models.AddMesh(null, "BeamRing", _ringMesh, Models.Mat("EmRing"), _home, Vector3.one);
            for (int i = 0; i < Tenders; i++) { _tender[i] = Models.AddMesh(null, "Tender", _hullMesh, Models.Mat("Paint2"), _home, Vector3.one); _lamp[i] = Models.AddMesh(_tender[i].transform, "Lamps", _lampMesh, Models.Mat("EmWarm"), Vector3.zero, Vector3.one); }
        }

        private void Update()
        {
            float dt = Time.deltaTime, t = Time.time + Index * 7.3f; if (_ring[0] == null || dt <= 0f) return; bool on = _power > .01f; float sag = (1f - _power) * 60f; _sink = on ? sag : Mathf.MoveTowards(_sink, sag, 16f * dt);
            transform.SetPositionAndRotation(_home + Vector3.down * _sink + Vector3.up * (4.5f * Mathf.Sin(t * .42f) * _power), Quaternion.Euler(.7f * Mathf.Sin(t * .31f) * _power, 0f, .7f * Mathf.Cos(t * .27f) * _power) * _level);
            int look = !on ? 0 : Alert > .5f ? 2 : 1; if (look != _look) { _look = look; foreach (var set in new[] { _ring, _flow, _pulse }) foreach (var r in set) { r.enabled = on; r.sharedMaterial = Dim(look == 2); } for (int i = 0; i < Tenders; i++) { _tender[i].enabled = _lamp[i].enabled = on; _lamp[i].sharedMaterial = Models.Mat(look == 2 ? "EmRed" : "EmWarm"); } }
            if (!on) return; float top = transform.position.y - 60f, breath = 1f + .07f * Mathf.Sin(t * .9f); Apply(breath); _outer.transform.localScale = new Vector3(.96f + .04f * breath, _outer.transform.localScale.y, .96f + .04f * breath);
            for (int i = 0; i < Rings; i++) { float k = Mathf.Repeat(t * .035f + i / (float)Rings, 1f), s = Mathf.SmoothStep(0f, 1f, Mathf.Min(k * 7f, (1f - k) * 9f)) * Mathf.Lerp(1.15f, .8f, k); _ring[i].transform.SetPositionAndRotation(new Vector3(_home.x, k * top, _home.z), Quaternion.Euler(0f, t * (i % 2 == 0 ? 12f : -16f), 0f)); _ring[i].transform.localScale = new Vector3(s, Mathf.Max(.01f, s), s); }
            for (int i = 0; i < 2; i++) _flow[i].transform.SetPositionAndRotation(new Vector3(_home.x, Mathf.Repeat(t * (i == 0 ? 52f : 34f), Period), _home.z), Quaternion.Euler(0f, t * (i == 0 ? 14f : -20f), 0f)); _flow[2].transform.position = new Vector3(_home.x, _home.y - 560f + Mathf.Repeat(t * 40f, Period), _home.z);
            // Where the beam lands: rings of blocks run outward, and it tears up spray or dust
            for (int i = 0; i < 2; i++) { float k = Mathf.Repeat(t * .16f + i * .5f, 1f), s = Mathf.Lerp(.75f, 2.7f, k); _pulse[i].transform.SetPositionAndRotation(new Vector3(_home.x, _foot + 2f, _home.z), Quaternion.Euler(0f, i * 15f + t * 6f, 0f)); _pulse[i].transform.localScale = new Vector3(s, (1f - k) * .9f + .02f, s); }
            Vector3 foot = new(_home.x, _foot, _home.z); if (CameraRig.Instance != null && (CameraRig.Instance.Cam.transform.position - foot).sqrMagnitude < 1.2e7f) for (_kick += dt * 34f; _kick >= 1f; _kick -= 1f)
            {
                float a = Random.value * Mathf.PI * 2f; Vector3 o = new(Mathf.Sin(a), 0f, Mathf.Cos(a)); Fx.Mist(foot + o * Random.Range(40f, 58f) + Vector3.up * 2f, o * Random.Range(10f, 30f) + Vector3.up * Random.Range(22f, 48f), Random.Range(4f, 10f), Random.Range(1.1f, 2f), _wet ? Color.Lerp(new Color(.6f, .85f, .95f, .8f), new Color(.97f, 1f, 1f, .9f), Random.value) : new Color(.56f, .5f, .42f, .5f));
            }
            for (int i = 0; i < Tenders; i++)
            {
                float r = 285f + i * 24f, w = (i % 2 == 0 ? 1f : -1f) * (34f + i * 5f) / r, a = t * w + i * 2.1f; Vector3 off = new(Mathf.Sin(a) * r, -30f + i * 26f + 14f * Mathf.Sin(t * .37f + i), Mathf.Cos(a) * r), ahead = new Vector3(Mathf.Cos(a), 0f, -Mathf.Sin(a)) * Mathf.Sign(w);
                _tender[i].transform.SetPositionAndRotation(_home + off, Quaternion.LookRotation(ahead) * Quaternion.Euler(0f, 0f, w > 0f ? -14f : 14f));
            }
        }

        public void SetAlert(float a) { Alert = a; Atmosphere.SetCitadelAlert(Index, a); if (_outer != null) Apply(); }

        /// <summary>Beam strength. At zero the platform is dead and has begun to settle toward the ground.</summary>
        private Dictionary<MeshRenderer, Material[]> _lit;
        /// <summary>Swaps every glowing block for a dead one, and back.</summary>
        private void Glow(bool on)
        {
            if (_lit == null) { if (on) return; _lit = new(); foreach (var r in GetComponentsInChildren<MeshRenderer>()) { bool em = false; foreach (var m in r.sharedMaterials) em |= m != null && m.name.StartsWith("Em"); if (em) _lit[r] = r.sharedMaterials; } }
            foreach (var kv in _lit) { if (kv.Key == null) continue; var a = (Material[])kv.Value.Clone(); if (!on) for (int i = 0; i < a.Length; i++) if (a[i] != null && a[i].name.StartsWith("Em")) a[i] = Models.Mat("Dark"); kv.Key.sharedMaterials = a; }
        }

        public void SetPower(float p) { _power = p; if (_outer == null) return; Glow(p > .01f); foreach (var r in new[] { _outer, _inner }) r.enabled = p > .01f; foreach (var r in _side) r.enabled = p > .01f; Atmosphere.SetCitadelAlert(Index, Alert, p); if (p > .01f) Apply(); }

        private void Apply(float breath = 1f)
        {
            Color c = Color.Lerp(new Color(.22f, .62f, 1f), new Color(1f, .12f, .04f), Alert) * (_power * breath);
            _mpb.SetColor("_Color", (c * .5f)); _outer.SetPropertyBlock(_mpb); _mpb.SetColor("_Color", (c + Color.white * (.12f * _power)) * (Options.Calm ? .5f : .8f)); _inner.SetPropertyBlock(_mpb); foreach (var s in _side) s.SetPropertyBlock(_mpb);
        }
    }
}
