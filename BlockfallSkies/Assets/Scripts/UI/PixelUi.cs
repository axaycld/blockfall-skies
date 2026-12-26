using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlockfallSkies
{
    /// <summary>Colours and builders shared by every screen, so menus and HUD look like one set of blocks.</summary>
    public static class Ui
    {
        public static readonly Color Gold = new(1f, .80f, .34f), White = new(.95f, .97f, 1f), Soft = new(.74f, .81f, .88f), Mute = new(.52f, .60f, .68f), Good = new(.45f, 1f, .72f), Warn = new(1f, .40f, .26f), Shade = new(.035f, .05f, .085f, .93f), Edge = new(.20f, .28f, .37f, 1f);
        private static Material _mat;
        private static Material Outline { get { if (_mat == null) { _mat = new Material(TMP_Settings.defaultFontAsset.material); _mat.EnableKeyword("OUTLINE_ON"); _mat.SetFloat("_OutlineWidth", .26f); _mat.SetFloat("_FaceDilate", .2f); _mat.SetColor("_OutlineColor", new Color(0f, .02f, .03f, .85f)); } return _mat; } }

        public static T Place<T>(Transform parent, string name, Vector2 pos, Vector2 size, Vector2? anchor = null) where T : Graphic
        {
            var g = new GameObject(name, typeof(RectTransform)).AddComponent<T>(); g.transform.SetParent(parent, false); g.raycastTarget = false; var r = g.rectTransform; r.anchorMin = r.anchorMax = r.pivot = anchor ?? new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = size; return g;
        }
        public static GameObject Group(Transform parent, string n) { var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(parent, false); var r = (RectTransform)g.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return g; }

        /// <summary>Readable body text.</summary>
        public static TextMeshProUGUI Text(Transform parent, Vector2 pos, Vector2 size, float fs, TextAlignmentOptions al, Vector2? anchor = null) { var t = Place<TextMeshProUGUI>(parent, "Text", pos, size, anchor); t.fontSharedMaterial = Outline; t.fontSize = fs; t.alignment = al; t.color = White; return t; }

        /// <summary>Block lettering. Size is one block in canvas units; the text is seven blocks tall.</summary>
        public static PixelText Pixel(Transform parent, string s, Vector2 pos, float size, Color c, float align = .5f, Vector2? anchor = null) { var t = Place<PixelText>(parent, "Pixel " + s, pos, new Vector2(10f, size * 7f), anchor); t.Align = align; t.Size = size; t.color = c; t.text = s; return t; }

        public static PixelPanel Panel(Transform parent, string n, Vector2 pos, Vector2 size, Color? fill = null, Color? edge = null, bool blocks = false, Vector2? anchor = null) { var p = Place<PixelPanel>(parent, n, pos, size, anchor); p.color = fill ?? Shade; p.Edge = edge ?? Edge; p.raycastTarget = blocks; return p; }

        public static PixelButton Btn(Transform parent, string label, Vector2 pos, Vector2 size, Action onClick, bool primary = false, float letter = 3f, Vector2? anchor = null)
        {
            var p = Panel(parent, label, pos, size, null, null, true, anchor); var b = p.gameObject.AddComponent<PixelButton>(); b.transition = Selectable.Transition.None; b.targetGraphic = p; b.Primary = primary; p.Framed = true; b.Label = Pixel(p.transform, label, Vector2.zero, letter, White); b.onClick.AddListener(() => { Sfx.Ui(Sfx.Clip.Click); onClick(); }); b.Paint(); return b;
        }
        public static void Focus(GameObject g) { if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(g); }
    }

    /// <summary>Player options outside the story, kept between sessions.</summary>
    public static class Options
    {
        public static bool InvertPitch { get => Story.Number("invert", 0) == 1; set => Story.SetNumber("invert", value ? 1 : 0); }
        /// <summary>0 easy, 1 normal, 2 hard.</summary>
        public static int Difficulty { get => Mathf.Clamp(Story.Number("difficulty", 1), 0, 2); set => Story.SetNumber("difficulty", (value + 3) % 3); }
        public static string DifficultyName => Difficulty == 0 ? "EASY" : Difficulty == 1 ? "NORMAL" : "HARD";
        public static float DamageTaken => Difficulty == 0 ? .4f : Difficulty == 1 ? .65f : 1f;
        public static float EnemySpread => Difficulty == 0 ? 1.9f : Difficulty == 1 ? 1.45f : 1f;
        public static float MissileGap => Difficulty == 0 ? 1.6f : Difficulty == 1 ? 1.25f : 1f;
        public static int Attackers => Difficulty == 2 ? 3 : 2;
        private static int _calm = -1;
        /// <summary>Reduce flashing: no lightning flash or white bursts, dimmer glow, and warnings that stay lit instead of blinking.</summary>
        public static bool Calm { get { if (_calm < 0) _calm = Story.Number("calm", 0); return _calm == 1; } set { _calm = value ? 1 : 0; Story.SetNumber("calm", _calm); } }
        private static int _vibration = -1;
        public static bool Vibration { get { if (_vibration < 0) _vibration = Story.Number("vibration", 1); return _vibration == 1; } set { _vibration = value ? 1 : 0; Story.SetNumber("vibration", _vibration); } }
        public static bool Shake { get => Story.Number("shake", 1) == 1; set => Story.SetNumber("shake", value ? 1 : 0); }
    }

    /// <summary>5x7 block lettering drawn as squares, with a drop shadow and an optional thick side for logos.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PixelText : MaskableGraphic
    {
        // Columns of the usual 5x7 character set, ASCII 32 to 90, lowest bit at the top
        private const string Font = "0000000000 00005F0000 0007000700 147F147F14 242A7F2A12 2313086462 3649552250 0005030000 001C224100 0041221C00 14083E0814 08083E0808 0050300000 0808080808 0060600000 2010080402 3E5149453E 00427F4000 4261514946 2141454B31 1814127F10 2745454539 3C4A494930 0171090503 3649494936 064949291E 0036360000 0056360000 0814224100 1414141414 0041221408 0201510906 324979413E 7E1111117E 7F49494936 3E41414122 7F4141221C 7F49494941 7F09090901 3E4149497A 7F0808087F 00417F4100 2040413F01 7F08142241 7F40404040 7F020C027F 7F0408107F 3E4141413E 7F09090906 3E4151215E 7F09192946 4649494931 01017F0101 3F4040403F 1F2040201F 3F4038403F 6314081463 0708700807 6151494543";
        private static readonly List<byte[]> Glyphs = Load();
        private static List<byte[]> Load()
        {
            var l = new List<byte[]>(); foreach (var h in Font.Split(' ')) { int a = 0, b = 4; var c = new byte[5]; for (int i = 0; i < 5; i++) c[i] = Convert.ToByte(h.Substring(i * 2, 2), 16); while (a < 4 && c[a] == 0) a++; while (b > a && c[b] == 0) b--; l.Add(c[a..(b + 1)]); } l[0] = new byte[3]; return l;
        }
        private string _text = ""; public Vector2 Offset; public bool Shadow = true; public float Size = 4f, Align = .5f, Depth; public Color Side = new(.35f, .10f, .06f), Top;
        public string text { get => _text; set { value = (value ?? "").ToUpperInvariant(); if (value == _text) return; _text = value; SetVerticesDirty(); } }
        private int _col;
        /// <summary>Light on edges facing up and left, shade on edges facing down and right.</summary>
        private void Bevel(VertexHelper vh, byte[] g, int col, int r, float x, float y0)
        {
            bool Has(int c, int y) => c >= 0 && c < g.Length && y is >= 0 and < 7 && (g[c] >> y & 1) == 1; float t = Size * .17f, top = y0 - r * Size, low = top - Size; Color hi = new(1f, 1f, 1f, .42f * color.a), dark = new(.25f, .05f, .05f, .20f * color.a);
            if (!Has(col, r + 1)) PixelPanel.Rect(vh, x, low, x + Size, low + t, dark); if (!Has(col + 1, r)) PixelPanel.Rect(vh, x + Size - t, low, x + Size, top, dark); if (!Has(col - 1, r)) PixelPanel.Rect(vh, x, low, x + t, top, new Color(1f, 1f, 1f, .14f * color.a)); if (!Has(col, r - 1)) PixelPanel.Rect(vh, x, top - t, x + Size, top, hi);
        }
        /// <summary>Every filled square of a word, as column and row from the top left.</summary>
        public static List<Vector2Int> Cells(string word, out int cols) { var l = new List<Vector2Int>(); cols = 0; foreach (char ch in word.ToUpperInvariant()) { var g = Glyph(ch); for (int x = 0; x < g.Length; x++) for (int y = 0; y < 7; y++) if ((g[x] >> y & 1) == 1) l.Add(new Vector2Int(cols + x, y)); cols += g.Length + 1; } cols--; return l; }
        private static byte[] Glyph(char c) => c is >= ' ' and <= 'Z' ? Glyphs[c - ' '] : Glyphs['-' - ' '];
        public float Width { get { int n = 0; foreach (char c in _text) n += Glyph(c).Length + 1; return Mathf.Max(0, n - 1) * Size; } }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); Vector2 mid = rectTransform.rect.center; float x0 = mid.x - Width * Align, y0 = mid.y + Size * 3.5f; int layers = Mathf.RoundToInt(Depth);
            if (layers > 0)
            {
                // Dark rim around the whole logo, side included
                float grow = Size * .34f, drop = Size * .28f * layers, x = x0; Color rim = Color.Lerp(Side, Color.black, .72f); rim.a = color.a;
                foreach (char ch in _text) { foreach (byte col in Glyph(ch)) { for (int r = 0; r < 7; r++) if ((col >> r & 1) == 1) { PixelPanel.Rect(vh, x - grow, y0 - (r + 1) * Size - grow, x + Size + grow, y0 - r * Size + grow, rim); PixelPanel.Rect(vh, x - grow + drop * .55f, y0 - (r + 1) * Size - grow - drop, x + Size + grow + drop * .55f, y0 - r * Size + grow - drop, rim); } x += Size; } x += Size; }
            }
            for (int pass = layers > 0 ? -layers : Shadow ? -1 : 0; pass <= 0; pass++)
            {
                float off = pass * Size * (layers > 0 ? .28f : -.0f), sx = layers > 0 ? -off * .55f : pass * -Size * .7f, sy = layers > 0 ? off : pass * Size * .7f; Color c = pass == 0 ? color : layers > 0 ? Color.Lerp(Side, Side * .45f, -pass / (float)layers) : new Color(0f, .015f, .03f, .8f * color.a); c.a = pass == 0 || layers == 0 ? c.a : 1f; float x = x0;
                foreach (char ch in _text)
                {
                    var g = Glyph(ch); _col = 0; foreach (byte col in g) { for (int r = 0; r < 7; r++) if ((col >> r & 1) == 1) { int end = r; if (pass != 0 || Top.a <= 0f) while (end < 6 && (col >> (end + 1) & 1) == 1) end++; PixelPanel.Rect(vh, x + sx, y0 - (end + 1) * Size + sy, x + sx + Size * 1.02f, y0 - r * Size + sy, pass == 0 && Top.a > 0f ? Color.Lerp(Top, color, r / 6f) : c); if (pass == 0 && layers > 0) Bevel(vh, g, _col, r, x, y0); r = end; } _col++; x += Size; } x += Size;
                }
            }
        }
    }

    /// <summary>A panel with stepped corners, a block border and an optional raised edge.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PixelPanel : MaskableGraphic
    {
        public Color Edge = Ui.Edge; public float Step = 5f, Raise; public bool Framed; public float Thick;
        public static void Rect(VertexHelper vh, float x0, float y0, float x1, float y1, Color c) { int o = vh.currentVertCount; Color32 k = c; vh.AddVert(new Vector3(x0, y0), k, Vector2.zero); vh.AddVert(new Vector3(x0, y1), k, Vector2.zero); vh.AddVert(new Vector3(x1, y1), k, Vector2.zero); vh.AddVert(new Vector3(x1, y0), k, Vector2.zero); vh.AddTriangle(o, o + 1, o + 2); vh.AddTriangle(o, o + 2, o + 3); }
        /// <summary>Heavy picture frame: dark rim, light top and left, shaded bottom and right, notched corners inside and out.</summary>
        private void Frame(VertexHelper vh, float a, float b, float c, float d)
        {
            float s = Step, t = Thick, l = s * .6f; Color rim = new(.03f, .05f, .08f, .92f), hi = Color.Lerp(Edge, Color.white, .30f), low = Color.Lerp(Edge, Color.black, .30f); vh.Clear();
            void Ring(float i, float w, Color top, Color bottom) { float x0 = a + i, y0 = b + i, x1 = c - i, y1 = d - i; Rect(vh, x0 + s, y1 - w, x1 - s, y1, top); Rect(vh, x0, y0 + s, x0 + w, y1 - s, top); Rect(vh, x0 + s, y0, x1 - s, y0 + w, bottom); Rect(vh, x1 - w, y0 + s, x1, y1 - s, bottom); }
            Ring(-l, l + 1f, rim, rim); Rect(vh, a + s, b, c - s, d, Edge); Rect(vh, a, b + s, a + s, d - s, Edge); Rect(vh, c - s, b + s, c, d - s, Edge); Ring(0f, l, hi, low); Rect(vh, a + t, b + t, c - t, d - t, color); Ring(t - l, l, low, hi);
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect; float s = Step, a = r.xMin, b = r.yMin, c = r.xMax, d = r.yMax; Rect(vh, a + s, b + s, c - s, d - s, color);
            if (Thick > 0f) { Frame(vh, a, b, c, d); return; }
            if (Framed)
            {
                // Dark rim outside, then a second border inside with notched corners
                Color rim = new(.03f, .05f, .08f, .9f), line = Color.Lerp(color, Edge, .62f), low = Color.Lerp(color, new Color(0f, 0f, 0f, color.a), .30f); float i = s * 2.2f, w = s * .6f, n = s * 1.6f;
                Rect(vh, a + s, d, c - s, d + w, rim); Rect(vh, a + s, b - w, c - s, b, rim); Rect(vh, a - w, b + s, a, d - s, rim); Rect(vh, c, b + s, c + w, d - s, rim); Rect(vh, a + s, b + s, c - s, b + s * 1.8f, low);
                Rect(vh, a + i + n, d - i - w, c - i - n, d - i, line); Rect(vh, a + i + n, b + i, c - i - n, b + i + w, line); Rect(vh, a + i, b + i + n, a + i + w, d - i - n, line); Rect(vh, c - i - w, b + i + n, c - i, d - i - n, line);
                foreach (bool right in new[] { false, true }) foreach (bool up in new[] { false, true }) { float x = right ? c - i - n : a + i + n - w, y = up ? d - i - n : b + i + n - w; Rect(vh, right ? x : a + i, y, right ? c - i : x + w, y + w, line); Rect(vh, x, up ? y : b + i, x + w, up ? d - i : y + w, line); }
            }
            else if (Raise > 0f) { Rect(vh, a + s, d - s * 2f, c - s, d - s, Color.Lerp(color, new Color(1f, 1f, 1f, color.a), .28f * Raise)); Rect(vh, a + s, b + s, c - s, b + s * 2.4f, Color.Lerp(color, new Color(0f, 0f, 0f, color.a), .45f * Raise)); }
            Rect(vh, a + s, d - s, c - s, d, Edge); Rect(vh, a + s, b, c - s, b + s, Edge); Rect(vh, a, b + s, a + s, d - s, Edge); Rect(vh, c - s, b + s, c, d - s, Edge); foreach (float x in new[] { a + s, c - 2f * s }) foreach (float y in new[] { b + s, d - 2f * s }) Rect(vh, x, y, x + s, y + s, Edge);
        }
    }

    /// <summary>Raised block button. Pointing at it selects it, so mouse, keys and gamepad share one highlight.</summary>
    public class PixelButton : Button, IPointerMoveHandler
    {
        public PixelText Label, Sub; public bool Primary; public Color? Tint; private static float _quiet;
        protected override void DoStateTransition(SelectionState state, bool instant) { base.DoStateTransition(state, instant); Paint(); }
        // A mouse that just lies there must not steal the cursor from a keyboard or gamepad when a page opens under it
        public override void OnPointerEnter(PointerEventData e) { if (e.IsPointerMoving()) { base.OnPointerEnter(e); if (IsInteractable()) Select(); } }
        public void OnPointerMove(PointerEventData e) { if (IsInteractable() && currentSelectionState is SelectionState.Normal) { base.OnPointerEnter(e); Select(); } }
        public override void OnSelect(BaseEventData e) { base.OnSelect(e); if (Time.unscaledTime > _quiet && e != null) { _quiet = Time.unscaledTime + .05f; Sfx.Ui(Sfx.Clip.Click, .22f, 1.7f); } }
        public void Paint()
        {
            if (targetGraphic is not PixelPanel p) return; var s = currentSelectionState; bool on = s is SelectionState.Selected or SelectionState.Highlighted, down = s == SelectionState.Pressed, off = s == SelectionState.Disabled; Color rest = Tint ?? (Primary ? new Color(.20f, .40f, .47f, 1f) : new Color(.195f, .27f, .35f, .98f));
            if (p.Thick > 0f) { p.Edge = down ? new Color(.80f, .48f, .12f) : on ? new Color(1f, .68f, .16f) : new Color(.33f, .43f, .53f); p.color = on || down ? new Color(.26f, .16f, .06f) : new Color(.055f, .08f, .12f); p.SetVerticesDirty(); return; }
            p.color = off ? new Color(.07f, .09f, .11f, .85f) : down ? new Color(.75f, .45f, .12f) : on ? new Color(.95f, .61f, .17f) : rest; p.Edge = off ? new Color(.12f, .15f, .18f) : on || down ? new Color(1f, .86f, .47f) : Color.Lerp(rest, new Color(.72f, .86f, .95f), .42f); p.Raise = off || down ? 0f : 1f; p.SetVerticesDirty();
            if (Label != null) { Label.color = off ? new Color(.38f, .43f, .48f) : on || down ? new Color(.13f, .06f, .02f) : Ui.White; Label.rectTransform.anchoredPosition = Label.Offset + (down ? new Vector2(0f, -3f) : Vector2.zero); Label.Shadow = !(on || down); Label.SetVerticesDirty(); }
            if (Sub != null) { Sub.color = on || down ? new Color(.30f, .14f, .03f) : Ui.Soft; Sub.Shadow = !(on || down); Sub.SetVerticesDirty(); }
        }
    }

    /// <summary>Ten blocks to fill. Left and right change it, or click a block.</summary>
    public class PixelSlider : Selectable, IPointerClickHandler, IDragHandler, IPointerMoveHandler
    {
        public Func<float> Get; public Action<float> Set; public HudLines Bar; public PixelText Label;
        public override void OnMove(AxisEventData e) { if (e.moveDir is MoveDirection.Left or MoveDirection.Right) Put(Get() + (e.moveDir == MoveDirection.Left ? -.1f : .1f)); else base.OnMove(e); }
        public override void OnPointerEnter(PointerEventData e) { if (e.IsPointerMoving()) { base.OnPointerEnter(e); Select(); } }
        public void OnPointerMove(PointerEventData e) { if (currentSelectionState is SelectionState.Normal) { base.OnPointerEnter(e); Select(); } }
        public void OnPointerClick(PointerEventData e) => Point(e); public void OnDrag(PointerEventData e) => Point(e);
        private void Point(PointerEventData e) { if (RectTransformUtility.ScreenPointToLocalPointInRectangle(Bar.rectTransform, e.position, e.pressEventCamera, out var p) && p.x > -190f) Put(Mathf.Ceil((p.x + 160f) / 32f) / 10f); }
        private void Put(float v) { v = Mathf.Clamp01(Mathf.Round(v * 10f) / 10f); if (Mathf.Approximately(v, Get())) return; Set(v); Sfx.Ui(Sfx.Clip.Click, .6f, .8f + v * .6f); Paint(); }
        protected override void DoStateTransition(SelectionState state, bool instant) => Paint();
        public void Paint()
        {
            if (Bar == null || Get == null) return; bool on = currentSelectionState is SelectionState.Selected or SelectionState.Highlighted or SelectionState.Pressed; Label.color = on ? Ui.Gold : Ui.White; Label.SetVerticesDirty(); int n = Mathf.RoundToInt(Get() * 10f);
            Bar.Begin(); for (int i = 0; i < 10; i++) { Vector2 c = new(-144f + i * 32f, 0f); Bar.Rect(c, new Vector2(26f, 30f), i < n ? on ? Ui.Gold : new Color(.36f, .72f, .72f) : new Color(.12f, .17f, .22f)); if (i < n) Bar.Rect(c + new Vector2(0f, 12f), new Vector2(26f, 6f), new Color(1f, 1f, 1f, .35f)); } Bar.End();
        }
    }

    /// <summary>Small pictures drawn as squares: radio portraits.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class PixelArt : MaskableGraphic
    {
        private Color[,] _px;
        /// <summary>Chapter picture, 1 to 10, or 11 for the Salvage Run. Made by Tools/build_badges.js.</summary>
        public static Texture2D Badge(int n) => Resources.Load<Texture2D>($"Badges/badge{n:00}");
        public void Show(Color[,] px) { if (_px == px) return; _px = px; SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (_px == null) return; var r = rectTransform.rect; int w = _px.GetLength(0), h = _px.GetLength(1); float sx = r.width / w, sy = r.height / h; for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) { var c = _px[x, y] * color; if (c.a > 0f) PixelPanel.Rect(vh, r.xMin + x * sx, r.yMax - (y + 1) * sy, r.xMin + (x + 1) * sx + .3f, r.yMax - y * sy + .3f, c); }
        }

        private static Color C(string hex) => Palette.Hex(hex);
        private static readonly Dictionary<SpeakerId, Color[,]> Faces = new();
        /// <summary>Radio portrait, matching how each person looks in the cutscenes.</summary>
        public static Color[,] Face(SpeakerId who)
        {
            if (Faces.TryGetValue(who, out var p)) return p; p = new Color[12, 12]; var (skin, hair, coat, back) = who switch { SpeakerId.Varga => ("#C49A7C", "#B9B4AA", "#39424E", "#1D4A5C"), SpeakerId.Anvil => ("#5C3A26", "#1C1614", "#6A4B2C", "#6B3E18"), SpeakerId.Teo => ("#5C3A26", "#1C1614", "#B0552B", "#4A3A2A"), SpeakerId.Pip => ("#D9A98A", "#7A3B1C", "#4C6B8A", "#6E5A1C"), SpeakerId.Drenn => ("#E2B79A", "#C8B27A", "#E6E9EC", "#5C1E1A"), SpeakerId.Noor => ("#8A5A3C", "#1C1614", "#D9A32B", "#2B4468"), SpeakerId.Vale => ("#D2AE94", "#E8E6E0", "#4E5B52", "#34424C"), SpeakerId.Child => ("#C08A64", "#3A2418", "#5E8A5A", "#2B4468"), SpeakerId.Driver => ("#B98662", "#2B4A6B", "#4A5A3A", "#3A4438"), SpeakerId.Valkyrie => ("#77828C", "#4A545E", "#8B949C", "#2A3038"), _ => ("#C49A7C", "#2A2E36", "#3C5570", "#22384E") };
            void Box(int x0, int y0, int x1, int y1, string c) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) p[x, y] = C(c); }
            Box(0, 0, 11, 11, back); if (who == SpeakerId.Lattice) { Box(0, 0, 11, 11, "#150608"); Box(3, 3, 8, 8, "#5A120C"); Box(4, 4, 7, 7, "#FF3B28"); Box(5, 5, 6, 6, "#FFE0C8"); foreach (int i in new[] { 1, 10 }) { Box(i, 1, i, 10, "#3A1210"); Box(1, i, 10, i, "#3A1210"); } return Faces[who] = p; }
            Box(1, 10, 10, 11, coat); Box(4, 9, 7, 9, skin); Box(3, 3, 8, 8, skin); Box(3, 1, 8, 2, hair); Box(2, 2, 2, 5, hair); Box(9, 2, 9, 5, hair); Box(4, 5, 4, 5, "#120E0C"); Box(7, 5, 7, 5, "#120E0C"); Box(5, 8, 6, 8, "#6A3428");
            switch (who)
            {
                case SpeakerId.Anvil: Box(3, 7, 8, 8, "#1C1614"); Box(5, 7, 6, 7, "#8A4A38"); break; case SpeakerId.Pip: Box(2, 2, 9, 2, "#3A3F46"); Box(3, 2, 4, 3, "#5FD6FF"); Box(7, 2, 8, 3, "#5FD6FF"); break; case SpeakerId.Noor: Box(2, 0, 9, 1, "#D9A32B"); Box(1, 1, 1, 9, "#D9A32B"); Box(10, 1, 10, 9, "#D9A32B"); Box(2, 1, 9, 2, "#1C1614"); break;
                case SpeakerId.Drenn: Box(4, 10, 4, 11, "#B02A20"); Box(7, 10, 7, 11, "#B02A20"); Box(9, 3, 9, 7, hair); break; case SpeakerId.Vale: Box(3, 5, 5, 5, "#A8C4D0"); Box(6, 5, 8, 5, "#A8C4D0"); Box(4, 5, 4, 5, "#120E0C"); Box(7, 5, 7, 5, "#120E0C"); Box(3, 7, 8, 7, "#E8E6E0"); break; case SpeakerId.Varga: Box(4, 10, 7, 10, "#D8D2C4"); Box(2, 1, 9, 1, "#39424E"); Box(5, 1, 6, 1, "#FFD75E"); break;
                case SpeakerId.Tower: Box(1, 4, 1, 6, "#14181E"); Box(2, 7, 3, 7, "#14181E"); break; case SpeakerId.Driver: Box(2, 1, 10, 2, "#2B4A6B"); break; case SpeakerId.Valkyrie: Box(3, 4, 8, 6, "#14181E"); Box(4, 5, 4, 5, "#FF3B28"); Box(7, 5, 7, 5, "#FF3B28"); break;
            }
            return Faces[who] = p;
        }
    }
}
