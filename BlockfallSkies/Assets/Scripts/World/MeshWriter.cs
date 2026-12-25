using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockfallSkies
{
    /// <summary>Accumulates building geometry with facade data: uv = metres on the wall, uv1 = (seed, style).</summary>
    public class MeshWriter
    {
        public const float Punched = 0, Curtain = 1, Ribbon = 2, Warehouse = 3, Roof = 4, Light = 5, Plain = 6, Billboard = 7;
        private readonly List<Vector3> _v = new(), _n = new();
        private readonly List<Vector2> _uv = new(), _uv1 = new();
        private readonly List<Color> _c = new();
        private readonly List<int> _t = new();
        public int Count => _v.Count;

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 uc, Color col, float seed, float style)
        {
            Vector3 n = Vector3.Cross(b - a, d - a).normalized; int o = _v.Count;
            _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
            _uv.Add(ua); _uv.Add(new Vector2(ua.x, uc.y)); _uv.Add(uc); _uv.Add(new Vector2(uc.x, ua.y));
            for (int i = 0; i < 4; i++) { _n.Add(n); _c.Add(col); _uv1.Add(new Vector2(seed, style)); }
            _t.Add(o); _t.Add(o + 1); _t.Add(o + 2); _t.Add(o); _t.Add(o + 2); _t.Add(o + 3);
        }

        /// <summary>Extruded footprint (counter-clockwise from above) with a flat roof and parapet.</summary>
        public void Prism(Vector2[] foot, Vector2 centre, float y0, float y1, float topScale, Color wall, Color roof, float seed, float style, float groundY)
        {
            int n = foot.Length; float run = 0f;
            Vector3 B(int i) => new(centre.x + foot[i % n].x, y0, centre.y + foot[i % n].y);
            Vector3 T(int i) => new(centre.x + foot[i % n].x * topScale, y1, centre.y + foot[i % n].y * topScale);
            for (int i = 0; i < n; i++)
            {
                float w = Vector2.Distance(foot[i], foot[(i + 1) % n]);
                Quad(B(i), T(i), T(i + 1), B(i + 1), new Vector2(run, y0 - groundY), new Vector2(run + w, y1 - groundY), wall, seed, style);
                run += w;
            }
            int c = _v.Count;
            _v.Add(new Vector3(centre.x, y1, centre.y)); _n.Add(Vector3.up); _c.Add(roof); _uv.Add(Vector2.zero); _uv1.Add(new Vector2(seed, Roof));
            for (int i = 0; i < n; i++) { _v.Add(T(i)); _n.Add(Vector3.up); _c.Add(roof); _uv.Add(Vector2.zero); _uv1.Add(new Vector2(seed, Roof)); }
            for (int i = 0; i < n; i++) { _t.Add(c); _t.Add(c + 1 + (i + 1) % n); _t.Add(c + 1 + i); }
        }

        public void Box(Vector2 centre, float w, float d, float y0, float y1, Color wall, Color roof, float seed, float style, float groundY, float topScale = 1f) =>
            Prism(new[] { new Vector2(-w, -d) / 2f, new Vector2(w, -d) / 2f, new Vector2(w, d) / 2f, new Vector2(-w, d) / 2f }, centre, y0, y1, topScale, wall, roof, seed, style, groundY);

        public void Gable(Vector2 c, float w, float d, float y0, float rise, Color roof, Color wall, float seed, bool alongX)
        {
            float x0 = c.x - w / 2f - .4f, x1 = c.x + w / 2f + .4f, z0 = c.y - d / 2f - .4f, z1 = c.y + d / 2f + .4f, y1 = y0 + rise;
            if (alongX)
            {
                Vector3 r0 = new(x0, y1, c.y), r1 = new(x1, y1, c.y);
                Quad(new(x0, y0, z0), r0, r1, new(x1, y0, z0), Vector2.zero, Vector2.one, roof, seed, Roof); Quad(new(x1, y0, z1), r1, r0, new(x0, y0, z1), Vector2.zero, Vector2.one, roof, seed, Roof);
                Quad(new(x1, y0, z0), r1, r1, new(x1, y0, z1), Vector2.zero, Vector2.one, wall, seed, Plain); Quad(new(x0, y0, z1), r0, r0, new(x0, y0, z0), Vector2.zero, Vector2.one, wall, seed, Plain);
            }
            else
            {
                Vector3 r0 = new(c.x, y1, z0), r1 = new(c.x, y1, z1);
                Quad(new(x0, y0, z1), r1, r0, new(x0, y0, z0), Vector2.zero, Vector2.one, roof, seed, Roof); Quad(new(x1, y0, z0), r0, r1, new(x1, y0, z1), Vector2.zero, Vector2.one, roof, seed, Roof);
                Quad(new(x0, y0, z0), r0, r0, new(x1, y0, z0), Vector2.zero, Vector2.one, wall, seed, Plain); Quad(new(x1, y0, z1), r1, r1, new(x0, y0, z1), Vector2.zero, Vector2.one, wall, seed, Plain);
            }
        }

        public GameObject Build(string name, Material mat, Transform parent)
        {
            var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            m.SetVertices(_v); m.SetNormals(_n); m.SetColors(_c); m.SetUVs(0, _uv); m.SetUVs(1, _uv1); m.SetTriangles(_t, 0); m.RecalculateBounds(); m.UploadMeshData(true);
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
