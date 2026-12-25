using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlockfallSkies
{
    /// <summary>Studio logo at launch: an ink drop lands, bursts, flows into the lettering, and floods the screen before the menu. Any key skips it.</summary>
    public class StudioIntro : MonoBehaviour
    {
        /// <summary>True while the logo covers the screen; the music waits for it.</summary>
        public static bool Showing { get; private set; }
        public static float LoadSeconds { get; private set; }
        private const float Splat = .62f, Leave = 4.05f, Dark = 4.95f, End = 5.5f;
        private Material _mat; private Vector3[] _home; private readonly Vector4[] _blobs = new Vector4[32]; private float _t = -1f; private int _beat; private EventSystem _events; private Texture2D _logo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Clear() => Showing = false;

        public static void Begin(System.Action load)
        {
            var s = new GameObject("StudioIntro").AddComponent<StudioIntro>(); s.Build(); Showing = true; s.StartCoroutine(s.Load(load));
        }

        /// <summary>Drops the logo at once, for tests.</summary>
        public static void Cut() { var s = FindAnyObjectByType<StudioIntro>(); if (s != null) s._t = End; }

        private void Build()
        {
            var data = Resources.Load<TextAsset>("StudioLogo").bytes; int n = System.BitConverter.ToInt32(data, 0); _home = new Vector3[n]; for (int i = 0; i < n; i++) _home[i] = new(System.BitConverter.ToSingle(data, 4 + i * 12), System.BitConverter.ToSingle(data, 8 + i * 12), System.BitConverter.ToSingle(data, 12 + i * 12));
            var px = new byte[800 * 500 * 2]; System.Buffer.BlockCopy(data, 4 + n * 12, px, 0, px.Length); _logo = new Texture2D(800, 500, TextureFormat.R16, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; _logo.LoadRawTextureData(px); _logo.Apply(false, true);
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 30000; gameObject.AddComponent<GraphicRaycaster>();
            var im = new GameObject("Ink").AddComponent<RawImage>(); im.transform.SetParent(transform, false); im.rectTransform.anchorMin = Vector2.zero; im.rectTransform.anchorMax = Vector2.one; im.rectTransform.sizeDelta = Vector2.zero;
            _mat = new Material(Shader.Find("BlockfallSkies/Ink")); _mat.SetTexture("_Logo", _logo); im.material = _mat; Draw(0f, 0f);
        }

        private System.Collections.IEnumerator Load(System.Action load)
        {
            yield return null; yield return null; float from = Time.realtimeSinceStartup; load(); yield return null; LoadSeconds = Time.realtimeSinceStartup - from;
            for (int i = 0, calm = 0; i < 40 && calm < 3; i++) { yield return null; calm = Time.unscaledDeltaTime < .05f ? calm + 1 : 0; }      // let the world settle so the ink never stutters
            _t = 0f;
        }

        private void OnDestroy() { Showing = false; if (_mat != null) Destroy(_mat); if (_logo != null) Destroy(_logo); }

        private void Update()
        {
            if (_events == null && EventSystem.current != null) { _events = EventSystem.current; _events.enabled = false; }      // the menu below must not hear the key that skips
            if (_t < 0f) return; var gm = GameLoopManager.Instance; _t += Mathf.Min(Time.unscaledDeltaTime, .034f);
            if (_t > .3f && _t < Leave && Pressed()) { _t = Leave; _beat = 3; }
            if (_beat == 0 && _t > Splat) { _beat = 1; Sfx.Ui(Sfx.Clip.Splash, .55f, .7f); } if (_beat == 1 && _t > 1.55f) { _beat = 2; Sfx.Ui(Sfx.Clip.Whoosh, .22f, 1.3f); } if (_beat is 2 or 3 && _t > Leave) { _beat = 4; Sfx.Ui(Sfx.Clip.Whoosh, .45f, .55f); }
            if (_t >= End || gm != null && gm.State != LoopState.Briefing) { if (_events != null) _events.enabled = true; Showing = false; FindAnyObjectByType<GameMenu>()?.Refocus(); Destroy(gameObject); return; }
            Draw(Mathf.Clamp01(_t / .35f), Time.unscaledTime);
        }

        private static bool Pressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame || Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            var g = Gamepad.current; return g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame);
        }

        private static float Ease(float a, float b, float t) { t = Mathf.Clamp01((t - a) / (b - a)); return t * t * (3f - 2f * t); }
        /// <summary>Flies out, runs a little past the mark and settles.</summary>
        private static float Spring(float t) => t <= 0f ? 0f : 1f - Mathf.Exp(-5.2f * t) * Mathf.Cos(7.5f * t);

        private void Draw(float paper, float clock)
        {
            float t = Mathf.Max(_t, 0f); int n = 0; Vector2 mid = new(.8f, .5f);
            // The first drop falls, stretched by its speed, and empties itself into the others
            float fall = Mathf.Clamp01(t / Splat), left = 1f - Ease(Splat, Splat + .5f, t); if (_t >= 0f && left > .01f) _blobs[n++] = new Vector4(mid.x, Mathf.Lerp(-.45f, mid.y, fall * fall), .115f * left, t < Splat ? .45f * fall : -.35f * Mathf.Exp(-9f * (t - Splat)));
            if (t > Splat)
            {
                for (int i = 0; i < _home.Length; i++)
                {
                    Vector2 to = new(_home[i].x, _home[i].y); float a = t - Splat - .012f * i, k = Spring(a), grow = Mathf.Clamp01(a * 4f); Vector2 side = new Vector2(mid.y - to.y, to.x - mid.x) * (.35f * (i % 2 == 0 ? 1f : -1f) * Mathf.Sin(Mathf.Clamp01(a * 1.6f) * Mathf.PI));
                    Vector2 p = Vector2.LerpUnclamped(mid, to, k) + side; _blobs[n++] = new Vector4(p.x, p.y, _home[i].z * grow, .22f * Mathf.Exp(-3f * Mathf.Max(a, 0f)) * Mathf.Sin(a * 17f));
                }
                for (int i = 0; i < 9; i++) { float a = t - Splat, ang = i * 2.4f + .5f, far = (.35f + .07f * (i * 5 % 7)) * (1f - Mathf.Exp(-3.4f * a)), r = (.012f + .004f * (i % 3)) * (1f - Ease(.45f, 1f, a)); if (r > .0005f) _blobs[n++] = new Vector4(mid.x + Mathf.Cos(ang) * far * 1.5f, mid.y + Mathf.Sin(ang) * far + .25f * a * a, r, 0f); }
            }
            while (n < 1) _blobs[n++] = new Vector4(-9f, -9f, .001f, 0f);
            float flood = Mathf.Clamp01((t - Leave) / (Dark - Leave)); _mat.SetVectorArray("_Blob", _blobs); _mat.SetFloat("_Count", n); _mat.SetFloat("_Clock", clock); _mat.SetFloat("_Goo", Mathf.Lerp(.10f, .03f, Ease(Splat, 1.7f, t))); _mat.SetFloat("_Morph", Mathf.Clamp01((t - 1.45f) / 1.05f));
            _mat.SetFloat("_Wobble", 1f - Ease(1.7f, 2.9f, t) + .8f * flood); _mat.SetFloat("_Ripple", Mathf.Lerp(-.6f, 2.4f, Mathf.Clamp01((t - 2.75f) / 1.2f))); _mat.SetFloat("_Flood", flood * flood * flood * 1.7f);
            _mat.SetFloat("_Paper", paper * paper); _mat.SetFloat("_Alpha", 1f - Ease(Dark, End, t)); _mat.SetFloat("_Aspect", Screen.width / (float)Mathf.Max(1, Screen.height));
        }
    }
}
