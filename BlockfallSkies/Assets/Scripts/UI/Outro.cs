using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlockfallSkies
{
    /// <summary>The end of the story: the title built block by block in the wake of a passing jet, a slow fade, the last words one at a time on black, then the menu.</summary>
    public class Outro : MonoBehaviour
    {
        public static bool Showing { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Clear() => Showing = false;
        private const float Built = 6.6f, Black = 9.4f, Words = 11.2f;
        private BlockTitle _brick, _wing; private Image _shade; private readonly List<(PixelText text, float at, float until, Color c)> _words = new(); private float _t, _end; private bool _menu; private EventSystem _events; private Transform _jet;

        /// <summary>The jet that flies across; letters appear once it has passed them.</summary>
        public static void Begin(Transform jet, params string[] cards)
        {
            var o = new GameObject("Outro").AddComponent<Outro>(); o._jet = jet; var c = o.gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 29000; var s = o.gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.matchWidthOrHeight = .5f; o.gameObject.AddComponent<GraphicRaycaster>(); Showing = true;
            o._shade = Ui.Place<Image>(o.transform, "Shade", Vector2.zero, Vector2.zero); o._shade.rectTransform.anchorMin = Vector2.zero; o._shade.rectTransform.anchorMax = Vector2.one; o._shade.rectTransform.sizeDelta = Vector2.zero; o._shade.color = Color.clear; o._shade.raycastTarget = true;
            o._brick = BlockTitle.Make(o.transform, "BRICK", new Vector2(0f, 150f), 26f, new Color(1f, .62f, .20f), new Color(1f, .93f, .62f), new Color(.35f, .10f, .06f)); o._wing = BlockTitle.Make(o.transform, "WING", new Vector2(0f, -70f), 26f, new Color(.42f, .72f, .92f), Ui.White, new Color(.08f, .17f, .30f));
            float t = Words; foreach (var card in cards)
            {
                var lines = card.Split('\n'); float size = lines.Length == 1 ? 11f : 7f, from = t; var made = new List<(PixelText, float)>(); for (int i = 0; i < lines.Length; i++)
                {
                    var ws = lines[i].Split(' '); var px = new List<PixelText>(); float wide = -size * 4f, y = ((lines.Length - 1) * .5f - i) * size * 14f; foreach (var w in ws) { var p = Ui.Pixel(o.transform, w, Vector2.zero, size, Color.clear, 0f); p.Shadow = false; px.Add(p); wide += p.Width + size * 4f; }
                    float x = -wide / 2f; for (int k = 0; k < ws.Length; k++) { px[k].rectTransform.anchoredPosition = new Vector2(x, y); x += px[k].Width + size * 4f; made.Add((px[k], t)); t += lines.Length == 1 ? .9f : .42f + (ws[k][^1] is '.' or ',' ? .5f : 0f); } t += .25f;
                }
                float until = t + 3f; foreach (var (p, at) in made) o._words.Add((p, at, until, lines.Length == 1 ? Ui.Gold : Ui.White)); t = until + 2f;
            }
            o._end = t; foreach (var w in o._words) w.text.transform.SetAsLastSibling();
        }

        private void OnDestroy() { Showing = false; if (_events != null) _events.enabled = true; }
        private static float Ease(float a, float b, float t) { t = Mathf.Clamp01((t - a) / (b - a)); return t * t * (3f - 2f * t); }

        private void Update()
        {
            if (_events == null && EventSystem.current != null) { _events = EventSystem.current; _events.enabled = false; } float dt = Mathf.Min(Time.unscaledDeltaTime, .05f); _t += dt;
            if (!_menu && _t > 1.5f && Pressed()) { if (_t < Black) _t = Black; else { float next = _end; foreach (var w in _words) if (w.until > _t) next = Mathf.Min(next, w.until); _t = next; } }
            // Letters come together just behind the jet as it crosses, and are all there soon after
            if (_jet != null && _t < Built) { var cam = CameraRig.Instance.Cam; Vector3 v = cam.WorldToViewportPoint(_jet.position); float w = ((RectTransform)transform).rect.width, edge = v.z > 0f && _t > .4f ? (v.x - .5f) * w - 90f : -9999f; if (_t > 4.6f) edge = 9999f; _brick.Reach(edge); _wing.Reach(edge); }
            else { _brick.Reach(9999f); _wing.Reach(9999f); }
            float gone = Ease(Black - .2f, Black + 1.3f, _t), dark = Ease(Built + .6f, Black, _t); _brick.Step(dt, 1f - gone); _wing.Step(dt, 1f - gone); if (!_menu) _shade.color = new Color(0f, 0f, 0f, dark);
            foreach (var w in _words) { float a = Ease(w.at, w.at + .55f, _t) * (1f - Ease(w.until, w.until + 1.4f, _t)); w.text.color = new Color(w.c.r, w.c.g, w.c.b, a); }
            if (_t < _end) return; if (!_menu) { _menu = true; GameLoopManager.Instance.ShowTitle(); GameMenu.Home = MenuPage.Finished; Score.Auto(); }
            float up = Ease(_end + .3f, _end + 2.2f, _t); _shade.color = new Color(0f, 0f, 0f, 1f - up); if (up < 1f) return; if (_events != null) _events.enabled = true; Showing = false; FindAnyObjectByType<GameMenu>()?.Refocus(); Destroy(gameObject);
        }

        private static bool Pressed()
        {
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame || Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
            var g = Gamepad.current; return g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame);
        }
    }

    /// <summary>A word made of loose blocks that tumble in, lock together and catch the light.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class BlockTitle : MaskableGraphic
    {
        private readonly List<(Vector2 home, Vector2 far, float late, float spin)> _cells = new(); private readonly List<float> _age = new(); private float _px, _edge = -9999f, _alpha = 1f, _clock, _tick; private Color _top, _side;
        public static BlockTitle Make(Transform on, string word, Vector2 at, float px, Color low, Color top, Color side)
        {
            var b = Ui.Place<BlockTitle>(on, "Title " + word, at, new Vector2(10f, 10f)); b._px = px; b.color = low; b._top = top; b._side = side; b.raycastTarget = false; var rng = new System.Random(word.Length * 7); float R(float x, float y) => x + (float)rng.NextDouble() * (y - x);
            foreach (var c in PixelText.Cells(word, out int cols)) { b._cells.Add((new Vector2((c.x - (cols - 1) / 2f) * px, (3f - c.y) * px), new Vector2(R(60f, 420f), R(-260f, 260f)), R(0f, .32f), R(-260f, 260f))); b._age.Add(-1f); } return b;
        }
        /// <summary>Blocks left of this line, in canvas units, may start to come in.</summary>
        public void Reach(float x) => _edge = Mathf.Max(_edge, x);
        public void Step(float dt, float alpha)
        {
            _clock += dt; _alpha = alpha; int landed = 0; for (int i = 0; i < _cells.Count; i++) { if (_age[i] < 0f) { if (_cells[i].home.x + rectTransform.anchoredPosition.x < _edge) _age[i] = 0f; continue; } float was = _age[i]; _age[i] += dt; float end = _cells[i].late + .75f; if (was < end && _age[i] >= end) landed++; }
            _tick -= dt; if (landed > 0 && _tick <= 0f) { _tick = .13f; Sfx.Ui(Sfx.Clip.Hit, .11f, Random.Range(1.25f, 1.6f)); } SetVerticesDirty();
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); void Quad(Vector2 c, float half, float deg, Color k) { int o = vh.currentVertCount; float a = deg * Mathf.Deg2Rad; Vector2 x = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * half, y = new(-x.y, x.x); Color32 q = k; vh.AddVert(c - x - y, q, Vector2.zero); vh.AddVert(c - x + y, q, Vector2.zero); vh.AddVert(c + x + y, q, Vector2.zero); vh.AddVert(c + x - y, q, Vector2.zero); vh.AddTriangle(o, o + 1, o + 2); vh.AddTriangle(o, o + 2, o + 3); }
            float glint = Mathf.Repeat(_clock * 900f, 4200f) - 1500f; for (int pass = 0; pass < 2; pass++) for (int i = 0; i < _cells.Count; i++)
            {
                if (_age[i] < 0f) continue; var (home, far, late, spin) = _cells[i]; float k = Mathf.Clamp01((_age[i] - late) / .75f), e = 1f - Mathf.Pow(1f - k, 3f), a = Mathf.Clamp01(k * 3f) * _alpha; if (a <= 0f) continue; Vector2 p = home + far * (1f - e); float half = _px * .5f * Mathf.Lerp(.6f, 1f, e), deg = spin * (1f - e);
                if (pass == 0) { for (int d = 5; d >= 1; d--) Quad(p + new Vector2(d, -d) * (_px * .055f), half, deg, new Color(_side.r, _side.g, _side.b, a)); continue; }
                Color c = Color.Lerp(color, _top, Mathf.InverseLerp(-3f, 3f, home.y / _px)); float shine = Mathf.Clamp01(1f - Mathf.Abs(home.x + home.y * .5f - glint) / 90f); c = Color.Lerp(c, Color.white, shine * .8f + .5f * Mathf.Clamp01(1f - Mathf.Abs(_age[i] - late - .78f) * 6f)); c.a = a; Quad(p, half - 1f, deg, c);
            }
        }
    }
}
