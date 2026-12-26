using UnityEngine;
using UnityEngine.Rendering;

namespace BlockfallSkies
{
    /// <summary>
    /// Rain around the camera, drawn on the graphics card in three depths: single drops up close, a dense field behind them and
    /// pale curtains far off. The wind shifts, and showers thicken and thin.
    /// </summary>
    public class Rainfall : MonoBehaviour
    {
        private class Depth { public Mesh Drops; public float Box, Near; public Vector4 Drop; }
        private Depth[] _depths; private Material _mat; private MaterialPropertyBlock _set; private Vector3 _fallen, _was, _camSpeed; private float _amount;
        private static readonly int FallenId = Shader.PropertyToID("_Fallen"), FallId = Shader.PropertyToID("_FallSpeed"), CamId = Shader.PropertyToID("_CamSpeed"), DropId = Shader.PropertyToID("_Drop"), BoxId = Shader.PropertyToID("_Box"), AmountId = Shader.PropertyToID("_Amount"), NearId = Shader.PropertyToID("_Near"), ShutterId = Shader.PropertyToID("_Shutter");

        private void Awake()
        {
            _mat = new Material(Shader.Find("BlockfallSkies/Rain")); _set = new MaterialPropertyBlock();
            _depths = new[]
            {
                new Depth { Drops = Field(4500, 1), Box = 34f, Near = .9f, Drop = new Vector4(.009f, .8f, 1f, 1f) },
                new Depth { Drops = Field(16000, 2), Box = 110f, Near = 6f, Drop = new Vector4(.022f, .75f, 1f, 1.3f) },
                new Depth { Drops = Field(5000, 3), Box = 560f, Near = 50f, Drop = new Vector4(.5f, .07f, 1f, 9f) }
            };
        }

        private void OnDestroy() { Destroy(_mat); foreach (var d in _depths) Destroy(d.Drops); }

        private static Mesh Field(int count, int seed)
        {
            var rng = new System.Random(seed); float R() => (float)rng.NextDouble(); var p = new Vector3[count * 4]; var uv = new Vector4[count * 4]; var t = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                Vector3 at = new(R(), R(), R()); float a = R(), b = R(); for (int k = 0; k < 4; k++) { p[i * 4 + k] = at; uv[i * 4 + k] = new Vector4(k % 2 == 0 ? -1f : 1f, k < 2 ? 0f : 1f, a, b); }
                int v = i * 4, q = i * 6; t[q] = v; t[q + 1] = v + 2; t[q + 2] = v + 1; t[q + 3] = v + 1; t[q + 4] = v + 2; t[q + 5] = v + 3;
            }
            var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = p }; m.SetUVs(0, uv); m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f); m.UploadMeshData(true); return m;
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime; if (CameraRig.Instance == null) return; Transform c = CameraRig.Instance.Cam.transform;
            if (dt > 0f)
            {
                Vector3 v = (c.position - _was) / dt; _was = c.position; if (v.sqrMagnitude < 400f * 400f) _camSpeed = Vector3.Lerp(_camSpeed, v, 1f - Mathf.Exp(-14f * dt));      // a cut to another shot is not speed
                _amount = Mathf.MoveTowards(_amount, Fx.Rain ? 1f : 0f, dt * .8f); if (_amount <= 0f) return; float t = Time.time; Vector3 fall = new(7f * (Mathf.PerlinNoise(t * .11f, 2f) - .15f) + 5f * (Mathf.PerlinNoise(t * .7f, 6f) - .5f), -17f, 6f * (Mathf.PerlinNoise(5f, t * .09f) - .3f)); _fallen += fall * dt;
                float shower = .7f + .5f * Mathf.PerlinNoise(t * .16f, 9f); Shader.SetGlobalVector(FallenId, _fallen); Shader.SetGlobalVector(FallId, fall); Shader.SetGlobalVector(CamId, _camSpeed); Shader.SetGlobalFloat(AmountId, _amount * shower * Mathf.Lerp(1f, .85f, _camSpeed.magnitude / 150f)); Shader.SetGlobalFloat(ShutterId, 1f / 45f);
            }
            if (_amount <= 0f) return; var rp = new RenderParams(_mat) { matProps = _set, worldBounds = new Bounds(c.position, Vector3.one * 2000f), shadowCastingMode = ShadowCastingMode.Off };
            foreach (var d in _depths) { _set.SetFloat(BoxId, d.Box); _set.SetFloat(NearId, d.Near); _set.SetVector(DropId, d.Drop); Graphics.RenderMesh(rp, d.Drops, 0, Matrix4x4.identity); }
        }
    }
}
