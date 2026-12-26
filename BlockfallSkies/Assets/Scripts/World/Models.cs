using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BlockfallSkies
{
    public enum Livery { Civil, Freighter, Valmora, Korrin, Patchwork }

    /// <summary>Loads the Blender-built models and binds their named material slots to shared materials.</summary>
    public static class Models
    {
        private static readonly Dictionary<string, Material> Mats = new();
        private static readonly Dictionary<string, Mesh> Meshes = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { Mats.Clear(); Meshes.Clear(); }

        private static Color C(string hex) => Palette.Hex(hex).linear.gamma;

        public static Material Mat(string slot, Livery livery = Livery.Civil)
        {
            string key = slot + livery;
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Shader.Find("BlockfallSkies/Surface")) { name = key };
            void Set(string hex, float metal, float smooth, float panel, float wear)
            {
                m.SetColor("_BaseColor", C(hex)); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Panel", panel); m.SetFloat("_Wear", wear);
            }
            void Camo(string hex, float freq) { var c = C(hex); c.a = freq; m.SetColor("_Color2", c); m.SetFloat("_Camo", 1f); }
            void Glow(Color c, float k) { Set("#101010", 0f, .5f, 0f, 0f); m.SetColor("_BaseColor", c * .3f); m.SetColor("_Emission", c.linear * k); }
            if (livery == Livery.Patchwork && slot is "Paint" or "Paint2" or "RedPaint") { Set("#8B949C", .1f, .42f, 1f, .35f); m.SetFloat("_Patch", 1f); return Mats[key] = m; }
            switch (slot)
            {
                case "Paint":
                    if (livery == Livery.Freighter) { Set("#5F6650", .05f, .25f, 1f, .35f); Camo("#363D2B", .30f); }
                    else if (livery == Livery.Valmora) { Set("#8B949C", .25f, .45f, 1.1f, .35f); Camo("#69737E", .28f); }
                    else if (livery == Livery.Korrin) { Set("#3A3E44", .3f, .42f, 1.4f, .4f); Camo("#2A2D33", .2f); }
                    else Set("#6B737B", .15f, .35f, 6f, .45f);
                    break;
                case "Paint2":
                    if (livery == Livery.Korrin) Set("#6E1F1B", .2f, .42f, 1.4f, .4f);
                    else if (livery == Livery.Freighter) Set("#77684A", .1f, .35f, 1.2f, .4f);
                    else if (livery == Livery.Valmora) Set("#A8632F", .15f, .38f, .9f, .5f);
                    else Set("#5A5F63", .2f, .35f, 5f, .5f);
                    break;
                case "Metal": Set("#8E9194", .85f, .55f, livery == Livery.Civil ? 3f : .8f, .4f); break;
                case "Dark": Set("#17191C", .2f, .35f, 0f, .2f); break;
                case "Rubber": Set("#0C0C0D", 0f, .2f, 0f, .3f); break;
                case "Glass": Set("#0A1016", .5f, .94f, 0f, 0f); break;
                case "White": Set("#C9CAC6", .05f, .45f, livery == Livery.Civil ? 4f : 0f, .35f); break;
                case "RedPaint": Set("#8C1F18", .05f, .42f, livery == Livery.Civil ? 4f : 1f, .4f); break;
                case "Yellow": Set("#C48A1C", .05f, .4f, 0f, .4f); break;
                case "Blue": Set("#1F4670", .05f, .4f, 4f, .4f); break;
                case "Concrete": Set("#77756F", 0f, .15f, 4f, .5f); break;
                case "Grass": Set("#2F6A25", 0f, .1f, 0f, .2f); break;
                case "Leaf": Set("#47672A", 0f, .12f, 0f, 0f); m.SetFloat("_Leafy", 1f); break;
                case "Bark": Set("#3D3126", 0f, .1f, 0f, .5f); break;
                case "Road": Set("#303235", 0f, .12f, 0f, .4f); break;
                case "EmRed": Glow(new Color(1f, .10f, .05f), 3.2f); break;
                case "EmGreen": Glow(new Color(.1f, 1f, .35f), 6f); break;
                case "EmCyan": Glow(new Color(.25f, .75f, 1f), 7f); break;
                case "EmWhite": Glow(new Color(1f, .97f, .9f), 6f); break;
                case "EmRing": Glow(new Color(.3f, .85f, 1f), 3.5f); break;
                default: Glow(new Color(1f, .74f, .30f), 2.6f); break;
            }
            return Mats[key] = m;
        }

        public static GameObject Spawn(string model, Transform parent = null, Livery livery = Livery.Civil)
        {
            var prefab = Resources.Load<GameObject>("Models/" + model);
            if (prefab == null) { Debug.LogError($"Model '{model}' is missing. Run Tools/build_models.py."); return new GameObject(model); }
            var go = Object.Instantiate(prefab, parent, false);
            go.name = model; if (model is "Siege_Cruiser" or "Korrin_Carrier") Clouds.Reveal(go.transform);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                var src = r.sharedMaterials;
                for (int i = 0; i < src.Length; i++) src[i] = Mat(src[i] != null ? src[i].name.Split('.', ' ')[0] : "Paint", livery);
                r.sharedMaterials = src;
            }
            Obstacles.Shape(go, model); return go;
        }

        public static GameObject Place(string model, Vector3 pos, float yaw = 0f, bool solid = true, float scale = 1f)
        {
            var go = Spawn(model);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale *= scale;
            if (solid) { if (Obstacles.IsShaped(model)) Solids.Outline(BoundsOf(go)); else Solids.Add(BoundsOf(go)); }
            return go;
        }

        public static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            var b = rs.Length > 0 ? rs[0].bounds : new Bounds(go.transform.position, Vector3.one);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        public static Material FxMat(int shape, bool additive, Color colour, bool lit = false)
        {
            string key = $"fx{shape}{additive}{colour}{lit}";
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Shader.Find("BlockfallSkies/Fx"));
            m.SetFloat("_Shape", shape); m.SetFloat("_Lit", lit ? 1f : 0f); m.SetColor("_Color", colour);
            m.SetFloat("_Dst", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            return Mats[key] = m;
        }

        /// <summary>Open cone along -z (exhaust) or cylinder along +y (energy column), with uv.y running along it.</summary>
        public static Mesh Tube(bool alongY, float r0, float r1)
        {
            string key = $"tube{alongY}{r0}{r1}";
            if (Meshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            const int n = 28;
            var v = new List<Vector3>(); var nn = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            for (int i = 0; i <= n; i++)
            for (int k = 0; k < 2; k++)
            {
                float a = i * Mathf.PI * 2f / n, r = k == 0 ? r0 : r1; var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(alongY ? d * r + Vector3.up * k : new Vector3(d.x * r, d.z * r, -k)); nn.Add(alongY ? d : new Vector3(d.x, d.z, 0f)); uv.Add(new Vector2((float)i / n, k)); c.Add(Color.white);
                if (i < n && k == 0) { int o = i * 2; t.AddRange(new[] { o, o + 1, o + 2, o + 2, o + 1, o + 3 }); }
            }
            mesh = new Mesh { name = key }; mesh.SetVertices(v); mesh.SetNormals(nn); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
            return Meshes[key] = mesh;
        }

        public static Mesh Ring(float R, float r)
        {
            string key = $"ring{R}{r}";
            if (Meshes.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.PI * R / r), 16, 96); var l = new List<(Vector3, Vector3, Quaternion)>();
            for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; l.Add((new Vector3(Mathf.Round(Mathf.Cos(a) * R / r) * r, Mathf.Round(Mathf.Sin(a) * R / r) * r, 0f), Vector3.one * (2f * r), Quaternion.identity)); }
            mesh = BoxMesh.Build(l); mesh.name = key;
            return Meshes[key] = mesh;
        }

        public static MeshRenderer AddMesh(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, bool shadows = false)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = pos; go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return r;
        }

        /// <summary>Six square blocks along -z, each smaller than the last, with the block's place along the flame in uv.y.</summary>
        private static Mesh BlockFlame()
        {
            if (Meshes.TryGetValue("flame", out var mesh) && mesh != null) return mesh;
            var l = new List<(Vector3, Vector3, Quaternion)>(); for (int k = 0; k < 6; k++) { float w = 1.7f * (1f - .15f * k); l.Add((new Vector3(0f, 0f, -(k + .5f) / 6f), new Vector3(w, w, .135f), Quaternion.identity)); }
            mesh = BoxMesh.Build(l); var uv = new Vector2[mesh.vertexCount]; int per = uv.Length / 6; for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(.5f, (i / per + .5f) / 6f); mesh.uv = uv; mesh.name = "flame"; return Meshes["flame"] = mesh;
        }

        /// <summary>Afterburner flame. Scale its z to change length.</summary>
        public static Transform AddFlame(Transform parent, Vector3 pos, float radius, float length, Color colour) =>
            AddMesh(parent, "Flame", BlockFlame(), FxMat(4, false, colour * 2.6f), pos, new Vector3(radius, radius, length)).transform;

        /// <summary>Vapour left behind a point on an aircraft, as small blocks that stay exactly where it flew. Position is in the parent's space, whatever its scale.</summary>
        public static BlockTrail AddTrail(Transform parent, Vector3 pos, float time, float w0, float w1, Color c0, Color c1, bool additive = false)
        {
            var go = new GameObject("Trail"); go.transform.SetParent(parent, false); go.transform.localPosition = pos; var t = go.AddComponent<BlockTrail>(); t.Life = time; t.Size = w1; t.Tint = c0; return t;
        }
    }

    /// <summary>Drops blocks of vapour evenly along the path of its transform, so the line bends with the turn and never twists toward the camera.</summary>
    [DefaultExecutionOrder(200)]
    public class BlockTrail : MonoBehaviour
    {
        public float Life = .8f, Size = .5f, widthMultiplier = 1f; public Color Tint = Color.white; public bool emitting = true; private Vector3 _last; private float _left; private bool _has;
        private void OnEnable() => _has = false;
        private void LateUpdate()
        {
            Vector3 p = transform.position; float dt = Time.deltaTime; if (dt <= 0f) return; float move = (p - _last).magnitude; if (!_has || !emitting || move > 90f) { _last = p; _has = true; _left = 0f; return; } if (move < .001f) return;
            float far = CameraRig.Instance != null ? Vector3.Distance(CameraRig.Instance.Cam.transform.position, p) : 0f, size = Size * widthMultiplier, step = Mathf.Max(size * .55f, far * .004f); if (far > 3500f) { _last = p; return; } Vector3 dir = (p - _last) / move; float at = step - _left;
            for (; at <= move; at += step) Fx.Vapour(_last + dir * at + Random.insideUnitSphere * size * .12f, size * Random.Range(.8f, 1.15f), Life, dt * (1f - at / move), Tint);
            _left = move - (at - step); _last = p;
        }
    }
}
