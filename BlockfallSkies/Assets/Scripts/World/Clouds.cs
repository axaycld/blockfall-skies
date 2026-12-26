using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockfallSkies
{
    /// <summary>Clouds built from real blocks, high above the play area. A low, solid deck replaces the fair-weather field in storms.</summary>
    public class Clouds : MonoBehaviour
    {
        private const float Cell = 90f, Step = 45f, Radius = 14400f; private const int N = 320, Chunk = 40;
        private static Transform _fair, _storm;

        public static void Build(Transform root) { var mat = new Material(Shader.Find("BlockfallSkies/Cloud")); _fair = Field(root, mat, "Clouds", 1750f, .06f, 900f); _storm = Field(root, mat, "StormDeck", 1150f, -.32f, 520f); _storm.gameObject.SetActive(false); }
        public static void SetStorm(bool on) { if (_fair == null) return; _fair.gameObject.SetActive(!on); _storm.gameObject.SetActive(on); Deck(1150f); }
        /// <summary>Moves the storm deck up or down, for scenes where something comes through it.</summary>
        public static void Deck(float y) { if (_storm != null) { var p = _storm.position; p.y = y; _storm.position = p; } }

        private void Update() { if (_fair != null) { var d = new Vector3(9f, 0f, 4f) * Time.deltaTime; _fair.position += d; _storm.position += d * 2f; } }

        private static float Noise(float x, float z) { float s = 0f, a = .5f; for (int i = 0; i < 4; i++) { s += a * Mathf.PerlinNoise(x + 300f, z + 300f); x = x * 2.1f + 9.3f; z = z * 2.1f + 4.1f; a *= .5f; } return s / .9375f * 2f - 1f; }

        private static Transform Field(Transform root, Material mat, string name, float baseY, float threshold, float thick)
        {
            var parent = new GameObject(name).transform; parent.SetParent(root, false); var top = new float[N + 2, N + 2]; var bot = new float[N + 2, N + 2]; float half = N * Cell * .5f;
            System.Threading.Tasks.Parallel.For(1, N + 1, i =>
            {
                for (int j = 1; j <= N; j++)
                {
                    float x = (i - .5f) * Cell - half, z = (j - .5f) * Cell - half, r = Mathf.Sqrt(x * x + z * z) / Radius; float d = Noise(x * .00030f + baseY, z * .00042f) - threshold - 1.2f * Mathf.Clamp01(r - .8f) * 5f; if (d <= .02f || r > 1f) continue;
                    top[i, j] = Mathf.Max(1f, Mathf.Round(d * thick * (.7f + .6f * Mathf.PerlinNoise(x * .0021f + 50f, z * .0021f + 50f)) / Step)) * Step; bot[i, j] = -Mathf.Round(d * thick * .28f / Step) * Step;
                }
            });
            int k = N / Chunk; var parts = new (List<Vector3> v, List<Vector3> n, List<int> t)[k * k];
            System.Threading.Tasks.Parallel.For(0, parts.Length, c =>
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
                void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Vector3 nm) { int o = v.Count; v.Add(a); v.Add(b); v.Add(d); v.Add(e); for (int q = 0; q < 4; q++) n.Add(nm); t.Add(o); t.Add(o + 1); t.Add(o + 2); t.Add(o); t.Add(o + 2); t.Add(o + 3); }
                for (int i = 1 + c % k * Chunk; i <= (c % k + 1) * Chunk; i++) for (int j = 1 + c / k * Chunk; j <= (c / k + 1) * Chunk; j++)
                {
                    float hi = top[i, j], lo = bot[i, j]; if (hi <= 0f) continue; float x = (i - 1) * Cell - half, z = (j - 1) * Cell - half, x1 = x + Cell, z1 = z + Cell;
                    Quad(new(x, hi, z), new(x, hi, z1), new(x1, hi, z1), new(x1, hi, z), Vector3.up); Quad(new(x1, lo, z), new(x1, lo, z1), new(x, lo, z1), new(x, lo, z), Vector3.down);
                    void Side(int di, int dj, float px, float pz, float qx, float qz)
                    {
                        float nh = top[i + di, j + dj], nl = bot[i + di, j + dj]; var nm = new Vector3(di, 0f, dj); void Wall(float a, float b) { if (b - a > 1f) Quad(new(px, a, pz), new(px, b, pz), new(qx, b, qz), new(qx, a, qz), nm); }
                        if (nh <= 0f) Wall(lo, hi); else { Wall(nh, hi); Wall(lo, nl); }
                    }
                    Side(-1, 0, x, z1, x, z); Side(1, 0, x1, z, x1, z1); Side(0, -1, x, z, x1, z); Side(0, 1, x1, z1, x, z1);
                }
                parts[c] = (v, n, t);
            });
            foreach (var (v, n, t) in parts) { if (v.Count == 0) continue; var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); m.UploadMeshData(true); Models.AddMesh(parent, "Cloud", m, mat, Vector3.zero, Vector3.one).receiveShadows = false; }
            parent.position = new Vector3(World.Centre.x, baseY, World.Centre.z); return parent;
        }
    }
}
