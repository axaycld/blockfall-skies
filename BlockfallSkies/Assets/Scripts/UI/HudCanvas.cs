using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlockfallSkies
{
    /// <summary>Immediate-mode line and shape drawing on a uGUI canvas, in canvas units from the centre.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class HudLines : MaskableGraphic
    {
        private struct Quad { public Vector2 A, B, C, D; public Color32 Col; }
        private readonly List<Quad> _quads = new();

        public void Begin() => _quads.Clear();
        public void End() => SetVerticesDirty();
        public void Fill(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col) => _quads.Add(new Quad { A = a, B = b, C = c, D = d, Col = col });
        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col) => Fill(a, b, c, c, col);
        public void Rect(Vector2 centre, Vector2 size, Color col) { Vector2 h = size / 2f, k = new(h.x, -h.y); Fill(centre - h, centre - k, centre + h, centre + k, col); }

        public void Line(Vector2 a, Vector2 b, Color col, float width = 2f)
        {
            Vector2 d = b - a; if (d.sqrMagnitude < .01f) return;
            Vector2 n = new Vector2(-d.y, d.x).normalized * (width / 2f); Vector2 o = n + n.normalized * 1.4f, e = d.normalized * 1.4f; Fill(a - o - e, a + o - e, b + o + e, b - o + e, new Color(0f, .03f, .04f, col.a * .45f)); Fill(a - n, a + n, b + n, b - n, col);
        }

        public void Arc(Vector2 c, float r, float from, float to, Color col, float width = 2f)
        {
            int n = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(to - from) / 12f)); Vector2 P(float deg) => c + new Vector2(Mathf.Sin(deg * Mathf.Deg2Rad), Mathf.Cos(deg * Mathf.Deg2Rad)) * r;
            for (int i = 0; i < n; i++) Line(P(Mathf.Lerp(from, to, i / (float)n)), P(Mathf.Lerp(from, to, (i + 1f) / n)), col, width);
        }

        public void Circle(Vector2 c, float r, Color col, float width = 2f) => Arc(c, r, 0f, 360f, col, width);

        public void Brackets(Vector2 c, float half, Color col, float width = 2f)
        {
            float k = half * .45f;
            for (int x = -1; x <= 1; x += 2) for (int y = -1; y <= 1; y += 2) { var p = c + new Vector2(x, y) * half; Line(p, p - new Vector2(x * k, 0f), col, width); Line(p, p - new Vector2(0f, y * k), col, width); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            for (int i = 0; i < _quads.Count && i < 16000; i++)
            {
                var q = _quads[i]; int o = i * 4;
                vh.AddVert(q.A, q.Col, Vector2.zero); vh.AddVert(q.B, q.Col, Vector2.zero); vh.AddVert(q.C, q.Col, Vector2.zero); vh.AddVert(q.D, q.Col, Vector2.zero);
                vh.AddTriangle(o, o + 1, o + 2); vh.AddTriangle(o, o + 2, o + 3);
            }
        }
    }

    /// <summary>On-screen stick or vertical throttle that recentres when released.</summary>
    public class TouchPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform Knob; public bool VerticalOnly; public System.Action<Vector2> Moved;
        public void OnPointerDown(PointerEventData e) => OnDrag(e);
        public void OnDrag(PointerEventData e)
        {
            var rt = (RectTransform)transform; RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out var p);
            Vector2 half = rt.rect.size / 2f; p = new Vector2(VerticalOnly ? 0f : p.x / half.x, p.y / half.y); p = VerticalOnly ? new Vector2(0f, Mathf.Clamp(p.y, -1f, 1f)) : Vector2.ClampMagnitude(p, 1f);
            Knob.anchoredPosition = Vector2.Scale(p, half * .7f); Moved?.Invoke(p);
        }
        public void OnPointerUp(PointerEventData e) => Release();
        private void OnDisable() => Release();
        private void Release() { if (Knob != null) Knob.anchoredPosition = Vector2.zero; Moved?.Invoke(Vector2.zero); }
    }

    /// <summary>Touch button that reports both press and release.</summary>
    public class HoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public System.Action<bool> Changed;
        public void OnPointerDown(PointerEventData e) => Changed?.Invoke(true);
        public void OnPointerUp(PointerEventData e) => Changed?.Invoke(false);
        private void OnDisable() => Changed?.Invoke(false);
    }
}
