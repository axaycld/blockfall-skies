using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlockfallSkies
{
    /// <summary>Flight HUD, radar, radio subtitles, touch controls, and the pause, part-choice and result screens.</summary>
    public class GameHUD : MonoBehaviour
    {
        private const float RadarRange = 3000f, RadarRadius = 112f;
        private static readonly Color Ink = new(.55f, 1f, .78f, .92f), Dim = new(.6f, 1f, .82f, .85f), Back = new(0f, .04f, .05f, .42f), Warn = new(1f, .33f, .2f, 1f), Gold = new(1f, .86f, .42f, 1f), Panel = new(.03f, .05f, .08f, .92f);

        private Canvas _canvas; private RectTransform _root; private Camera _cam; private HudLines _g; private Material _textMat;
        private readonly List<TextMeshProUGUI> _tags = new(); private int _tagCount;
        private readonly List<Marker> _markers = new();
        private TextMeshProUGUI _heading, _objective, _target, _weapons, _alert, _toast, _line, _endBody; private PixelText _speaker, _endTitle, _speed, _alt; private PixelArt _face;
        private float _bars; private TextMeshProUGUI _card;
        private GameObject _flight, _radio, _barTop, _barBot, _pause, _end, _touch, _retry, _next, _pauseButton, _resume, _restart;
        private HudLines _wave; private GameObject _openPanel;

        private static GameLoopManager Gm => GameLoopManager.Instance;

        private void Start() { _cam = CameraRig.Instance.Cam; Build(); }

        // -- Construction ---------------------------------------------------------------------------
        private void Build()
        {
            if (FindAnyObjectByType<EventSystem>() == null) new GameObject("EventSystem").AddComponent<EventSystem>().gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            var go = new GameObject("HUD"); _canvas = go.AddComponent<Canvas>(); _canvas.renderMode = RenderMode.ScreenSpaceOverlay; _root = (RectTransform)go.transform;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920f, 1080f); sc.matchWidthOrHeight = .5f; go.AddComponent<GraphicRaycaster>();
            _textMat = new Material(TMP_Settings.defaultFontAsset.material); _textMat.EnableKeyword("OUTLINE_ON"); _textMat.SetFloat("_OutlineWidth", .26f); _textMat.SetFloat("_FaceDilate", .2f); _textMat.SetColor("_OutlineColor", new Color(0f, .02f, .03f, .85f));

            _flight = Group("Flight");
            var lines = new GameObject("Lines", typeof(RectTransform)); lines.transform.SetParent(_flight.transform, false); _g = lines.AddComponent<HudLines>(); _g.raycastTarget = false; Stretch(_g.rectTransform);
            _speed = Ui.Pixel(_flight.transform, "", new(-300, 0), 4f, Ink, 1f); _alt = Ui.Pixel(_flight.transform, "", new(300, 0), 4f, Ink, 0f);
            _heading = Text(_flight.transform, new(0, 398), new(120, 34), 24, TextAlignmentOptions.Center);
            _objective = Text(_flight.transform, new(0, 492), new(1150, 64), 27, TextAlignmentOptions.Center); _objective.color = Color.white;
            _target = Text(_flight.transform, new(-44, -44), new(420, 110), 25, TextAlignmentOptions.TopRight, new(1, 1));
            _weapons = Text(_flight.transform, new(-44, 44), new(300, 150), 24, TextAlignmentOptions.BottomRight, new(1, 0));
            _alert = Text(_flight.transform, new(0, 235), new(900, 60), 36, TextAlignmentOptions.Center); _alert.color = Warn;
            _toast = Text(_root, new(0, 320), new(600, 50), 32, TextAlignmentOptions.Center); _toast.color = Gold;
            _card = Text(_root, new(0, 300), new(1500, 260), 40, TextAlignmentOptions.Center);
            _barTop = Bar(1f); _barBot = Bar(0f);

            var radio = Ui.Panel(_root, "Radio", new(0, 46), new(1100, 124), new Color(.02f, .05f, .07f, .88f), new Color(.24f, .62f, .50f), false, new(.5f, 0)); _radio = radio.gameObject;
            _face = Ui.Place<PixelArt>(radio.transform, "Face", new(12, 0), new(100, 100), new(0, .5f)); _speaker = Ui.Pixel(radio.transform, "", new(130, -14), 3f, Color.white, 0f, new(0, 1)); _line = Text(radio.transform, new(130, -44), new(946, 72), 25, TextAlignmentOptions.TopLeft, new(0, 1)); _line.color = Color.white;
            var wave = new GameObject("Waveform", typeof(RectTransform)); wave.transform.SetParent(radio.transform, false); _wave = wave.AddComponent<HudLines>(); _wave.raycastTarget = false; Stretch(_wave.rectTransform);

            BuildTouch(); BuildPause(); BuildEnd(); BuildOffer(); _menu = gameObject.AddComponent<GameMenu>(); _menu.Build(_root); EventSystem.current.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().deselectOnBackgroundClick = false;
        }

        private GameObject Group(string n) { var g = new GameObject(n, typeof(RectTransform)); g.transform.SetParent(_root, false); Stretch((RectTransform)g.transform); return g; }
        private static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        private static Image Box(Transform parent, string n, Vector2 pos, Vector2 size, Color c, Vector2? anchor = null, bool blocks = false)
        {
            var im = new GameObject(n).AddComponent<Image>(); im.transform.SetParent(parent, false); im.color = c; im.raycastTarget = blocks;
            var r = im.rectTransform; r.anchorMin = r.anchorMax = r.pivot = anchor ?? new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = size; return im;
        }

        private TextMeshProUGUI Text(Transform parent, Vector2 pos, Vector2 size, float fs, TextAlignmentOptions al, Vector2? anchor = null)
        {
            var t = new GameObject("Text").AddComponent<TextMeshProUGUI>(); t.transform.SetParent(parent, false); t.fontSharedMaterial = _textMat; t.fontSize = fs; t.alignment = al; t.color = Ink; t.raycastTarget = false;
            var r = t.rectTransform; r.anchorMin = r.anchorMax = r.pivot = anchor ?? new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = size; return t;
        }

        private GameObject Bar(float y)
        {
            var im = Box(_root, "Letterbox", Vector2.zero, new Vector2(0f, 96f), Color.black, new Vector2(.5f, y)); im.rectTransform.anchorMin = new Vector2(0f, y); im.rectTransform.anchorMax = new Vector2(1f, y); return im.gameObject;
        }

        private void BuildTouch()
        {
            _touch = Group("Touch");
            RectTransform Pad(Vector2 pos, Vector2 size, bool vertical, System.Action<Vector2> moved)
            {
                var im = Box(_touch.transform, "Pad", pos, size, new Color(.5f, 1f, .8f, .13f), Vector2.zero, true); var knob = Box(im.transform, "Knob", Vector2.zero, new Vector2(84f, vertical ? 48f : 84f), new Color(.5f, 1f, .8f, .5f));
                var p = im.gameObject.AddComponent<TouchPad>(); p.Knob = knob.rectTransform; p.VerticalOnly = vertical; p.Moved = moved; return im.rectTransform;
            }
            Pad(new(190, 60), new(300, 300), false, v => { if (Gm.Player != null) Gm.Player.SetTouchStick(v); }); Pad(new(50, 60), new(96, 300), true, v => { if (Gm.Player != null) Gm.Player.SetTouchThrottle(v.y); });
            void Hold(string label, Vector2 pos, Vector2 size, System.Action<bool> f) { var im = Box(_touch.transform, label, pos, size, new Color(.5f, 1f, .8f, .22f), new(1, 0), true); im.gameObject.AddComponent<HoldButton>().Changed = f; Text(im.transform, Vector2.zero, size, 24, TextAlignmentOptions.Center).text = label; }
            Hold("GUNS", new(-60, 60), new(180, 180), on => { if (Gm.Player != null) Gm.Player.SetTouchFire(on); }); Hold("MISSILE", new(-260, 60), new(160, 100), on => { if (on) Gm.Player.TriggerMissile(); }); Hold("FLARE", new(-260, 180), new(160, 100), on => { if (on) Gm.Player.TriggerFlare(); }); Hold("HIGH-G", new(-260, 300), new(160, 100), on => { if (Gm.Player != null) Gm.Player.SetTouchHighG(on); }); Hold("TARGET", new(-60, 260), new(180, 90), on => { if (on) Gm.Player.TriggerTarget(); });
            _pauseButton = Ui.Btn(_root, "II", new(0, 0), new(74, 64), () => Gm.SetPaused(true)).gameObject; var r = (RectTransform)_pauseButton.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(28f, -28f);
        }

        private void BuildPause()
        {
            var shade = Box(_root, "Pause", Vector2.zero, Vector2.zero, new Color(0f, .01f, .02f, .6f), null, true); Stretch(shade.rectTransform); _pause = Ui.Group(shade.transform, "Buttons"); _pauseShade = shade.gameObject; var t = Ui.Panel(_pause.transform, "Card", Vector2.zero, new(620, 800), null, null, true).transform; Ui.Pixel(t, "PAUSED", new(0, 320), 8f, Ui.Gold);
            float y = 215f; PixelButton Row(string s, System.Action go, bool main = false) { var b = Ui.Btn(t, s, new(0, y), new(500, 66), go, main); y -= 78f; return b; }
            _resume = Row("RESUME", () => Gm.SetPaused(false), true).gameObject; _pauseRetry = Row("LAST CHECKPOINT", () => Gm.RetryFromCheckpoint()).gameObject; _pauseRestart = Row("RESTART", () => Gm.RestartMission()).Label; Row("SETTINGS", () => _menu.Go(MenuPage.Settings)); Row("CONTROLS", () => _menu.Go(MenuPage.Controls)); Row("MAIN MENU", () => Gm.ShowTitle()); Row("QUIT GAME", Application.Quit);
        }
        private GameObject _pauseShade, _pauseRetry; private PixelText _pauseRestart; private GameMenu _menu;

        private void BuildEnd()
        {
            _end = Ui.Panel(_root, "End", new(0, 20), new(1000, 540), null, null, true).gameObject; var t = _end.transform; _endTitle = Ui.Pixel(t, "", new(0, 195), 7f, Gold); _rank = Ui.Pixel(t, "", new(0, 105), 13f, Gold); _rank.Depth = 4f; _endBody = Text(t, new(0, 0), new(900, 150), 25, TextAlignmentOptions.Center); _endBody.color = Color.white;
            _next = Ui.Btn(t, "CONTINUE", new(0, -130), new(480, 72), () => Gm.NextChapter(), true, 4f).gameObject; _retry = Ui.Btn(t, "LAST CHECKPOINT", new(0, -130), new(480, 72), () => Gm.RetryFromCheckpoint(), true, 4f).gameObject; var r = Ui.Btn(t, "RESTART", new(-235, -210), new(450, 60), () => Gm.RestartMission()); _restart = r.gameObject; _restartLabel = r.Label; Ui.Btn(t, "MAIN MENU", new(235, -210), new(450, 60), () => Gm.ShowTitle());
        }
        private PixelText _rank, _restartLabel;

        private GameObject _offer; private readonly TextMeshProUGUI[] _cards = new TextMeshProUGUI[3]; private PixelText _offerHead;

        /// <summary>Three salvaged parts to choose from, below the jet so it stays in view.</summary>
        private void BuildOffer()
        {
            _offer = Group("Offer"); Ui.Panel(_offer.transform, "HeadBack", new(0, -146), new(1390, 54)); _offerHead = Ui.Pixel(_offer.transform, "", new(0, -146), 3f, Gold);
            for (int i = 0; i < 3; i++) { int n = i; var b = Ui.Btn(_offer.transform, "", new((i - 1) * 470f, -266), new(450, 176), () => Gm.Run.Pick(n)); _cardName[i] = b.Label; b.Label.Offset = new Vector2(0f, 54f); var back = Ui.Panel(b.transform, "Back", new(0, -26), new(426, 100), new Color(.03f, .045f, .07f, .95f), new Color(.03f, .045f, .07f, .95f)); _cards[i] = Text(back.transform, Vector2.zero, new(410, 96), 20, TextAlignmentOptions.Center); _cards[i].color = Color.white; }
        }
        private readonly PixelText[] _cardName = new PixelText[3];

        private void Offer(GameLoopManager gm)
        {
            var run = gm.Run; bool open = gm.State == LoopState.Choosing && !run.Picked.HasValue; if (_offer.activeSelf != open) _offer.SetActive(open); if (!open) return; bool pad = gm.Player.ActiveInput == InputDeviceType.Gamepad, keys = gm.Player.ActiveInput == InputDeviceType.KeyboardMouse;
            _offerHead.text = $"PICK ONE PART     HULL {gm.PlayerPlane.IntegrityRatio * 100f:0}%, repairs 35% when you pick"; for (int i = 0; i < 3; i++)
            {
                bool on = i < run.Offer.Count; _cardName[i].transform.parent.gameObject.SetActive(on); if (!on) continue; ((RectTransform)_cardName[i].transform.parent).anchoredPosition = new Vector2((i - (run.Offer.Count - 1) * .5f) * 470f, -266f);
                var (name, from, good, bad) = Loadout.About(run.Offer[i]); _cardName[i].text = $"{(keys ? $"{i + 1}. " : "")}{name}"; _cards[i].text = $"<size=16><color=#93A3AC>{from}</color></size>\n<color=#7DFFB8>{good}</color>\n<color=#FF8A70>{bad}</color>";
            }
            var kb = Keyboard.current; if (kb == null) return; if (kb.digit1Key.wasPressedThisFrame) run.Pick(0); else if (kb.digit2Key.wasPressedThisFrame) run.Pick(1); else if (kb.digit3Key.wasPressedThisFrame) run.Pick(2);
        }

        // -- Per-frame ------------------------------------------------------------------------------
        private void Update()
        {
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame)) { if (!_menu.Press(true)) Gm.SetPaused(!Gm.IsPaused); } else if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame) { if (!_menu.Press(true) && Gm.IsPaused) Gm.SetPaused(false); }
        }

        private void LateUpdate()
        {
            var gm = Gm; var pl = gm.Player; bool playing = gm.State == LoopState.Playing, cut = gm.InCutscene, fly = playing && !cut && !gm.IsPaused, touch = pl.ActiveInput == InputDeviceType.Touch;
            _flight.SetActive(fly); _bars = Mathf.MoveTowards(_bars, playing && cut ? 1f : 0f, Time.unscaledDeltaTime / .7f); foreach (var bar in new[] { _barTop, _barBot }) { bar.SetActive(_bars > 0f); ((RectTransform)bar.transform).sizeDelta = new Vector2(0f, 96f * Mathf.SmoothStep(0f, 1f, _bars)); } _touch.SetActive(fly && touch); _pauseButton.SetActive(playing && !gm.IsPaused && touch); _pauseShade.SetActive(gm.IsPaused); _pause.SetActive(gm.IsPaused && !_menu.Overlay); if (gm.IsPaused) { _pauseRetry.GetComponent<PixelButton>().interactable = gm.IsCampaignMode && gm.Sequencer.Checkpoint.Valid; _pauseRestart.text = gm.IsRun ? "NEW RUN" : "RESTART"; } _end.SetActive(gm.State is LoopState.Won or LoopState.Lost);
            var ds = DialogueSystem.Instance; bool talk = ds.HasActiveLine && gm.State != LoopState.Briefing && !gm.IsPaused; _radio.SetActive(talk); if (talk) { var rr = (RectTransform)_radio.transform; bool narrow = _touch.activeSelf; rr.sizeDelta = new Vector2(narrow ? 960f : 1100f, 124f); rr.anchoredPosition = new Vector2(narrow ? 30f : 0f, 46f); _line.rectTransform.sizeDelta = new Vector2(narrow ? 806f : 946f, 72f); }
            if (talk) { _speaker.text = ds.CurrentLine.Speaker.ToString().ToUpper(); _speaker.color = DialogueSystem.GetSpeakerColor(ds.CurrentLine.Speaker); _line.text = ds.CurrentLine.Text; _line.maxVisibleCharacters = ds.Shown; _face.Show(PixelArt.Face(ds.CurrentLine.Speaker)); Waveform(); }
            float ct = gm.Sequencer.BeatElapsed; string title = playing && cut ? gm.Sequencer.ObjectiveText : ""; bool roll = title.Length > 90; _card.text = title; _card.fontSize = roll ? 25 : 40; _card.color = new Color(1f, .95f, .85f, Mathf.Clamp01(ct - .8f) * Mathf.Clamp01((roll ? 24f : 6f) - ct)); _card.gameObject.SetActive(title != "" && ct < 25f);
            _toast.gameObject.SetActive(playing && gm.CheckpointToastTimer > 0f); _toast.text = gm.ToastText;
            Area(fly && pl.OutOfArea, pl); Offer(gm); Panels(gm); if (fly) Flight(gm, pl, touch);
        }

        private GameObject _area; private PixelPanel _areaPanel; private PixelText _areaHead, _areaTime, _areaTurn; private HudLines _areaEdge;
        /// <summary>Warning and countdown while the player is outside the map.</summary>
        private void Area(bool on, FlightController pl)
        {
            if (_area == null)
            {
                if (!on) return; _area = Ui.Group(_root, "OutOfArea"); _area.transform.SetSiblingIndex(_radio.transform.GetSiblingIndex()); _areaEdge = Ui.Group(_area.transform, "Edge").AddComponent<HudLines>(); _areaEdge.raycastTarget = false; _areaPanel = Ui.Panel(_area.transform, "Card", new(0, 262), new(820, 250), new Color(.16f, .03f, .03f, .86f), Ui.Warn);
                _areaHead = Ui.Pixel(_areaPanel.transform, "OUT OF AREA", new(0, 84), 6f, Ui.Warn); _areaTime = Ui.Pixel(_areaPanel.transform, "", new(0, 6), 12f, Ui.White); _areaTurn = Ui.Pixel(_areaPanel.transform, "", new(0, -84), 3f, Ui.Gold);
            }
            _area.SetActive(on); if (!on) return; bool late = pl.AreaTimer < 10f, lit = Mathf.Repeat(Time.time, late ? .4f : 1f) < (late ? .2f : .6f); Vector3 to = World.Centre - pl.transform.position; float a = Vector3.SignedAngle(Vector3.ProjectOnPlane(pl.transform.forward, Vector3.up), Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);
            _areaHead.color = lit ? Ui.Warn : new Color(1f, .75f, .6f); _areaHead.SetVerticesDirty(); _areaPanel.Edge = lit ? Ui.Warn : new Color(.45f, .12f, .08f); _areaPanel.SetVerticesDirty(); _areaTime.text = $"{Mathf.CeilToInt(pl.AreaTimer)}"; _areaTime.color = late ? Ui.Warn : Ui.White; _areaTime.SetVerticesDirty();
            _areaTurn.text = Mathf.Abs(a) < 25f ? $"KEEP GOING   {pl.OutBy / 1000f:0.0} KM TO THE MAP" : a < 0f ? "<<<  TURN LEFT TO THE MAP" : "TURN RIGHT TO THE MAP  >>>";
            _areaEdge.Begin(); Vector2 h = _root.rect.size / 2f; const float b = 40f; var c = new Color(1f, .16f, .08f, lit ? .34f : .18f); for (float x = -h.x + b / 2f; x < h.x + b; x += b) foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 1 + (int)(Mathf.PerlinNoise(x * .021f + 40f, s * 3f + 9f) * 3f); i++) _areaEdge.Rect(new(x, s * (h.y - b * (i + .5f))), new(b, b), c * new Color(1f, 1f, 1f, 1f - i * .3f));
            for (float y = -h.y + b * 1.5f; y < h.y - b; y += b) foreach (float s in new[] { -1f, 1f }) for (int i = 0; i < 1 + (int)(Mathf.PerlinNoise(s * 5f + 20f, y * .021f + 40f) * 3f); i++) _areaEdge.Rect(new(s * (h.x - b * (i + .5f)), y), new(b, b), c * new Color(1f, 1f, 1f, 1f - i * .3f)); _areaEdge.End();
        }

        /// <summary>Radio frame and voice bars.</summary>
        private void Waveform()
        {
            _wave.Begin(); Color c = new(.35f, .9f, .66f, .75f);
            for (int i = 0; i < 24; i++) { float a = Mathf.PerlinNoise(i * .55f, Time.time * 9f), env = Mathf.Sin((i + .5f) / 24f * Mathf.PI); _wave.Rect(new(330f + i * 8f, 40f), new(5f, 5f + 5f * Mathf.Round(4f * a * env)), c); }
            _wave.End();
        }

        private void Panels(GameLoopManager gm)
        {
            if (_end.activeSelf)
            {
                bool won = gm.State == LoopState.Won; _restartLabel.text = gm.IsRun ? "NEW RUN" : "RESTART"; _endTitle.text = gm.IsRun ? won ? "RUN COMPLETE" : "RUN OVER" : won ? "MISSION CLEAR" : "MISSION FAILED"; _rank.text = won ? gm.ComputeMissionRank() : ""; _endBody.rectTransform.anchoredPosition = new Vector2(0f, won ? -8f : 45f); _endTitle.color = won ? Gold : Warn; _endBody.text = gm.EndSummaryText + $"\n<size=85%>TIME {Clock(gm.MissionTimer)}   SALVAGE {gm.SalvageBlocks}</size>" + (!won && Options.Difficulty > 0 && !gm.EndSummaryText.StartsWith("OUT OF AREA") ? "\n<size=21><color=#FFD36B>Too hard? Change DIFFICULTY in SETTINGS on the main menu.</color></size>" : "");
                bool cp = !won && gm.IsCampaignMode && gm.Sequencer.Checkpoint.Valid; _next.SetActive(won); _retry.SetActive(cp);
            }
            // Give keyboard and gamepad users a focused button whenever a new panel opens
            var open = _pause.activeSelf ? _pause : _end.activeSelf ? _end : _offer.activeSelf ? _offer : null; if (open == _openPanel) return; _openPanel = open; if (open == null) return;
            EventSystem.current?.SetSelectedGameObject(open == _pause ? _resume : open == _offer && open != null ? _cardName[0].transform.parent.gameObject : open == _end && open != null ? (_next.activeSelf ? _next : _retry.activeSelf ? _retry : _restart) : null);
        }

        private static string Clock(float s) => $"{(int)s / 60}:{(int)s % 60:00}";

        /// <summary>Canvas position of a world point. Returns false when behind the camera or off screen.</summary>
        private bool Project(Vector3 w, out Vector2 p)
        {
            Vector3 v = _cam.WorldToViewportPoint(w); Vector2 s = _root.rect.size; p = new Vector2((v.x - .5f) * s.x, (v.y - .5f) * s.y); if (v.z < 0f) p = -p;
            return v.z > 0f && Mathf.Abs(p.x) < s.x * .47f && Mathf.Abs(p.y) < s.y * .45f;
        }

        private void Tag(Vector2 p, string s, Color c, float size = 18f)
        {
            if (_tagCount == _tags.Count) _tags.Add(Text(_flight.transform, Vector2.zero, new Vector2(320f, 50f), 18f, TextAlignmentOptions.Center));
            var t = _tags[_tagCount++]; t.gameObject.SetActive(true); t.rectTransform.anchoredPosition = p; t.text = s; t.color = c; t.fontSize = size;
        }

        /// <summary>Edge arrow pointing at something off screen.</summary>
        private void Arrow(Vector2 p, Color c, string label)
        {
            Vector2 d = p.sqrMagnitude < 1f ? Vector2.up : p.normalized, at = new Vector2(d.x * 560f, d.y * 330f), n = new(-d.y, d.x); _g.Tri(at + d * 26f, at + n * 13f, at - n * 13f, c); if (label != "") Tag(at + Vector2.down * 36f, label, c);
        }

        private static string Dist(float m) => m >= 1000f ? $"{m / 1000f:0.0} km" : $"{m:0} m";

        private void Flight(GameLoopManager gm, FlightController pl, bool touch)
        {
            _g.Begin(); _tagCount = 0; Transform p = pl.transform; Vector3 pos = p.position;
            HurtEdge(Time.time - gm.PlayerPlane.LastHitTime, gm.PlayerPlane);
            // Gun cross and hit marker
            bool aim = Project(pos + p.forward * 1200f, out var nose);
            if (aim) { _g.Circle(nose, 15f, Ink); _g.Rect(nose, new Vector2(4f, 4f), Ink); foreach (float s in new[] { -1f, 1f }) _g.Line(nose + new Vector2(s * 15f, 0f), nose + new Vector2(s * 34f, 0f), Ink); }
            float hit = Time.time - gm.LastHitTime, kill = Time.time - gm.LastKillTime; if (aim && (hit < .15f || kill < .5f)) { Color c = kill < .5f ? Warn : Color.white; for (int i = 0; i < 4; i++) { Vector2 d = Quaternion.Euler(0f, 0f, 45f + i * 90f) * Vector2.up; _g.Line(nose + d * 20f, nose + d * 33f, c, 3f); } }
            if (!touch) Ladder(pos, p);
            // Speed, altitude, heading
            _g.Rect(new(-372, 6), new(172f, 84f), Back); _g.Rect(new(372, 0), new(172f, 100f), Back); _speed.text = $"{pl.Speed * 3.6f:0}"; _alt.text = $"{pl.Altitude:0}"; _g.Brackets(new Vector2(-372f, 0f), 0f, Ink); Frame(new(-372, 0)); Frame(new(372, 0)); Tag(new(-372, 34), "KM/H", Dim); Tag(new(372, 34), "ALT M", Dim); if (pl.HighG > .2f) Tag(new(-372, -56), "HIGH-G", Gold, 24f); if (pl.AltitudeAboveGround < 400f) Tag(new(372, -34), $"GND {Mathf.Max(0f, pl.AltitudeAboveGround):0}", pl.AltitudeAboveGround < 60f && !pl.OnGround ? Warn : Dim);
            _g.Rect(new(-464, -70 + 70f * pl.Throttle), new(6f, 140f * pl.Throttle), Ink); _g.Rect(new(-464, 0), new(1.5f, 140f), Dim);
            float hdg = p.eulerAngles.y; _heading.text = $"{Mathf.Repeat(Mathf.Round(hdg), 360f):000}"; for (int i = -6; i <= 6; i++) { float deg = Mathf.Round(hdg / 10f) * 10f + i * 10f, x = Mathf.DeltaAngle(hdg, deg) * 5f; int r = (int)Mathf.Repeat(deg, 360f); _g.Line(new(x, 426), new(x, r % 30 == 0 ? 438f : 432f), Dim); if (r % 90 == 0) Tag(new(x, 450), "NESW"[r / 90].ToString(), Ink, 20f); }
            _objective.text = gm.IsCampaignMode ? gm.Sequencer.ObjectiveText : gm.IsRun ? gm.Run.Objective() : Skirmish(gm.Targets.FindAll(t => t != null && t.IsAlive).Count);

            Contacts(gm, pl, pos); Hull(gm, touch); Radar(gm, pl, touch);
            bool missile = Missile.Inbound.Count > 0, blink = Mathf.Repeat(Time.time, .4f) < .26f; string alert = missile ? "MISSILE" : gm.RadarDetectionPct > 1f ? $"RADAR DETECTION {gm.RadarDetectionPct:0}%" : !pl.OnGround && p.forward.y < -.15f && pl.AltitudeAboveGround < 260f ? "PULL UP" : "";
            _alert.text = blink || !missile ? alert : ""; if (missile) foreach (var m in Missile.Inbound) if (m != null) { bool on = Project(m.transform.position, out var mp); if (on) { _g.Brackets(mp, 16f, Warn, 3f); Tag(mp + Vector2.down * 30f, Dist(Vector3.Distance(m.transform.position, pos)), Warn); } else Arrow(mp, Warn, "MISSILE"); }
            float since = Time.time - gm.PlayerPlane.LastHitTime; if (since < 1f) { Vector3 l = p.InverseTransformDirection(gm.PlayerPlane.LastHitDir); float a = Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg; var c = Warn; c.a = 1f - since; _g.Arc(Vector2.zero, 190f, a - 22f, a + 22f, c, 7f); }
            for (int i = _tagCount; i < _tags.Count; i++) if (_tags[i].gameObject.activeSelf) _tags[i].gameObject.SetActive(false); _g.End();
        }

        private static string Skirmish(int n) => $"Clear the skies   |   {n} contact{(n == 1 ? "" : "s")} left";

        private static float Rnd(float x, float y) => Mathf.Repeat(Mathf.Sin(x * 12.99f + y * 78.23f) * 437.58f, 1f);

        /// <summary>A hit sparks briefly on the side it came from. As the hull drops, soot and cracks creep in from the corners.</summary>
        private void HurtEdge(float since, Airframe plane)
        {
            Vector2 h = _root.rect.size / 2f; const float b = 24f; float worn = Mathf.InverseLerp(.8f, .12f, plane.IntegrityRatio);
            if (worn > 0f)
            {
                float reach = Mathf.Lerp(2f, 8.5f, worn); int span = Mathf.CeilToInt(reach * 1.6f);
                for (int k = 0; k < 4; k++)
                {
                    Vector2 c = new(k % 2 == 0 ? -1f : 1f, k < 2 ? -1f : 1f);
                    for (int x = 0; x < span; x++) for (int y = 0; y < span; y++)
                    {
                        float r = Rnd(x + k * 31, y + 7), far = (x + y * 1.35f + r * 2.4f) / reach; if (far > 1f) continue; Vector2 at = new(c.x * (h.x - (x + .5f) * b), c.y * (h.y - (y + .5f) * b));
                        _g.Rect(at, new(b, b), new Color(.045f, .04f, .045f, Mathf.Lerp(.8f, .22f, far))); if (r > .86f && far > .45f) _g.Rect(at, new(b * .5f, b * .5f), new Color(1f, .42f, .1f, worn * (.3f + .3f * Mathf.Sin(Time.time * 5f + r * 90f))));
                    }
                    int cracks = Mathf.CeilToInt(worn * 3f); for (int n = 0; n < cracks; n++)
                    {
                        Vector2 at = new(c.x * h.x, c.y * h.y), step = new(-c.x * Mathf.Lerp(.35f, 1f, Rnd(n, k)), -c.y * Mathf.Lerp(1f, .3f, Rnd(n, k))); int len = (int)(Mathf.Lerp(12f, 34f, worn) * Mathf.Lerp(.6f, 1f, Rnd(k, n + 3)));
                        for (int q = 0; q < len; q++) { bool side = Rnd(q + n * 17, k + 5) < Mathf.Abs(step.x) / (Mathf.Abs(step.x) + Mathf.Abs(step.y)); at += side ? new Vector2(Mathf.Sign(step.x) * 8f, 0f) : new Vector2(0f, Mathf.Sign(step.y) * 8f); _g.Rect(at, new(8f, 8f), new Color(.82f, .92f, .96f, .5f * (1f - q / (float)len))); }
                    }
                }
            }
            float glow = 1f - since / .38f; if (glow <= 0f || since < 0f) return; glow *= glow; Vector3 l = CameraRig.Instance.Cam.transform.InverseTransformDirection(plane.LastHitDir); Vector2 d = new(l.x, l.y); if (d.magnitude < .3f) d = new(d.x, l.z < 0f ? -1f : 1f); d.Normalize();
            float seed = Mathf.Floor((Time.time - since) * 50f) % 97f; Vector2 hit = d * Mathf.Min(h.x / Mathf.Max(.001f, Mathf.Abs(d.x)), h.y / Mathf.Max(.001f, Mathf.Abs(d.y))); bool flank = Mathf.Abs(hit.x) > h.x - 1f; Vector2 along = flank ? Vector2.up : Vector2.right, inward = flank ? new(-Mathf.Sign(hit.x), 0f) : new(0f, -Mathf.Sign(hit.y));
            for (int a = -11; a <= 11; a++) { float r = Rnd(a, seed), near = 1f - Mathf.Abs(a) / 12f; int deep = Mathf.RoundToInt(near * (1f + 3f * r)); for (int q = 0; q < deep; q++) { float k = 1f - q / (float)deep; _g.Rect(hit + along * (a * b) + inward * ((q + .5f) * b), new(b, b), Color.Lerp(new Color(1f, .45f, .1f), new Color(1f, .93f, .75f), k * near) * new Color(1f, 1f, 1f, glow * k * (.45f + .45f * near))); } }
        }

        private void Frame(Vector2 c) { Vector2 h = new(80f, 21f); _g.Line(c + new Vector2(-h.x, h.y), c + h, Dim); _g.Line(c + new Vector2(-h.x, -h.y), c + new Vector2(h.x, -h.y), Dim); }

        private void Ladder(Vector3 pos, Transform p)
        {
            Vector3 flat = Vector3.ProjectOnPlane(p.forward, Vector3.up).normalized; if (flat.sqrMagnitude < .5f) return; Vector3 right = Vector3.Cross(Vector3.up, flat);
            for (int deg = -60; deg <= 60; deg += 10)
            {
                Vector3 d = Quaternion.AngleAxis(-deg, right) * flat; if (Vector3.Angle(d, p.forward) > 17f) continue; if (!Project(pos + d * 5000f, out var c) || !Project(pos + d * 5000f + right * 100f, out var c2)) continue; Vector2 x = (c2 - c).normalized; float w = deg == 0 ? 210f : 120f;
                foreach (float s in new[] { -1f, 1f }) { _g.Line(c + x * (s * 74f), c + x * (s * w), Dim, deg == 0 ? 2f : 1.5f); if (deg != 0) { Vector2 y = new Vector2(-x.y, x.x) * (deg > 0 ? -9f : 9f); _g.Line(c + x * (s * w), c + x * (s * w) + y, Dim, 1.5f); } } if (deg != 0) Tag(c + x * (w + 24f), deg.ToString(), Dim, 16f);
            }
        }

        private void Contacts(GameLoopManager gm, FlightController pl, Vector3 pos)
        {
            _markers.Clear(); gm.Mission?.CollectMarkers(_markers);
            foreach (var m in _markers) { bool on = Project(m.Pos, out var s); float d = Vector3.Distance(m.Pos, pos); if (on) { float r = m.Guide ? 16f : 8f; var q = new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left }; for (int i = 0; i < 4; i++) _g.Line(s + q[i] * r, s + q[(i + 1) % 4] * r, m.Colour, m.Guide ? 3f : 2f); if (m.Label != "") Tag(s + Vector2.up * (r + 20f), $"{m.Label}  {Dist(d)}", m.Colour); } else if (m.Guide) Arrow(s, m.Colour, $"{m.Label}  {Dist(d)}"); }
            var cur = pl.CurrentTarget; _target.text = "";
            foreach (var t in gm.Targets)
            {
                if (t == null || !t.IsAlive || t == cur) continue; Vector3 tp = t.transform.position; if (!Project(tp, out var s)) continue; float d = Vector3.Distance(tp, pos); if (d > 7000f) continue; Color c = t.IsSide ? Dim : new Color(1f, .5f, .4f, Mathf.Lerp(.85f, .3f, d / 6000f)); _g.Brackets(s, 11f, c, 1.5f);
            }
            if (cur == null || !cur.IsAlive) return;
            {
                Vector3 tp = cur.transform.position; float d = Vector3.Distance(tp, pos); bool on = Project(tp, out var s), locked = pl.WeaponsAllowed && pl.HasMissileLock; Color c = locked ? Warn : Gold;
                if (on) { float px = Mathf.Clamp(cur.Radius / d * _root.rect.height / (2f * Mathf.Tan(_cam.fieldOfView * .5f * Mathf.Deg2Rad)) * 1.3f, 20f, 130f); _g.Brackets(s, px, c, 2.5f); if (locked) _g.Circle(s, px * 1.25f, c); Tag(s + Vector2.down * (px + 18f), Dist(d), c); if (cur.CoreExposed) Tag(s + Vector2.up * (px + 20f), "CORE EXPOSED", Warn, 21f); } else Arrow(s, c, $"{cur.Label}  {Dist(d)}");
                if (d < FlightController.GunRange && pl.WeaponsAllowed && Project(Guns.Lead(pos, pl.Velocity, tp, cur.Velocity), out var lead)) { _g.Circle(lead, 9f, Gold, 2.5f); _g.Line(s, lead, new Color(1f, .86f, .42f, .35f), 1.5f); }
                _target.text = $"<b>{cur.Label}</b>\n{Dist(d)}   ALT {tp.y:0} m\n" + (cur.CoreExposed ? "<color=#FF5533>CORE EXPOSED</color>" : locked ? "<color=#FF5533>MISSILE LOCK</color>" : cur.JamsRadar ? "JAMMING RADAR" : "TRACKING"); _target.color = Gold;
            }
        }

        private void Hull(GameLoopManager gm, bool touch)
        {
            var a = gm.PlayerPlane; var pl = gm.Player; Vector2 s = _root.rect.size / 2f, c = touch ? new(s.x - 130f, s.y - 260f) : new(s.x - 130f, -s.y + 290f);
            Color H(float r) => r > .66f ? Ink : r > .33f ? Gold : r > 0f ? Warn : new Color(.4f, .08f, .05f, .8f);
            _g.Fill(c + new Vector2(-9, -44), c + new Vector2(-5, 48), c + new Vector2(5, 48), c + new Vector2(9, -44), H(a.IntegrityRatio)); foreach (float k in new[] { -1f, 1f }) { Color w = H(k < 0f ? a.LeftWingRatio : a.RightWingRatio); _g.Fill(c + new Vector2(k * 12f, 14f), c + new Vector2(k * 58f, -10f), c + new Vector2(k * 58f, -20f), c + new Vector2(k * 12f, -16f), w); _g.Fill(c + new Vector2(k * 11f, -34f), c + new Vector2(k * 26f, -46f), c + new Vector2(k * 26f, -52f), c + new Vector2(k * 11f, -48f), H(a.EngineRatio)); }
            Tag(c + Vector2.up * 72f, $"HULL {a.IntegrityRatio * 100f:0}%", H(a.IntegrityRatio), 21f);
            string St(string n, float cd) => cd > 0f ? $"<color=#8899A0>{n}  {cd:0.0}s</color>" : $"{n}  READY"; _weapons.gameObject.SetActive(!touch); _weapons.text = (pl.WeaponsAllowed ? "GUNS  READY\n" + (pl.MissilesJammed ? "<color=#8899A0>MISSILE  JAMMED</color>" : St("MISSILE", pl.MissileCooldownRemaining)) + "\n" : (pl.CargoText ?? "UNARMED") + "\n") + St("FLARES", pl.FlareCooldownRemaining);
        }

        private void Radar(GameLoopManager gm, FlightController pl, bool touch)
        {
            Vector2 s = _root.rect.size / 2f, c = touch ? new(-s.x + 230f, s.y - 150f) : new(-s.x + 165f, -s.y + 165f); for (int i = 0; i < 24; i++) { float a = i * 15f * Mathf.Deg2Rad, b = (i + 1) * 15f * Mathf.Deg2Rad; _g.Tri(c, c + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * RadarRadius, c + new Vector2(Mathf.Sin(b), Mathf.Cos(b)) * RadarRadius, new Color(0f, .06f, .06f, .5f)); }
            _g.Circle(c, RadarRadius, Dim); _g.Circle(c, RadarRadius / 2f, new Color(.5f, 1f, .8f, .2f), 1.5f); float yaw = pl.transform.eulerAngles.y; Vector3 o = pl.transform.position;
            bool Blip(Vector3 w, out Vector2 q, bool clamp) { Vector3 d = Quaternion.Euler(0f, -yaw, 0f) * (w - o); q = new Vector2(d.x, d.z) / RadarRange; bool far = q.magnitude > 1f; if (far) q = q.normalized; q = c + q * (RadarRadius - 5f); return !far || clamp; }
            bool jam = false; foreach (var t in gm.Targets) if (t != null && t.IsAlive && t.JamsRadar) jam = true;
            if (jam) for (int i = 0; i < 70; i++) { Vector2 q = Random.insideUnitCircle * RadarRadius; _g.Rect(c + q, new Vector2(Random.Range(2f, 14f), 2f), new Color(.6f, 1f, .85f, Random.Range(.1f, .5f))); }
            foreach (var m in _markers) if (Blip(m.Pos, out var q, true)) _g.Rect(q, new Vector2(6f, 6f), m.Colour); if (!jam) foreach (var t in gm.Targets) if (t != null && t.IsAlive && Blip(t.transform.position, out var q, t == pl.CurrentTarget)) { _g.Rect(q, Vector2.one * (t == pl.CurrentTarget ? 9f : 6f), t == pl.CurrentTarget ? Gold : Warn); }
            foreach (var m in Missile.Inbound) if (m != null && Blip(m.transform.position, out var q, true)) _g.Circle(q, 5f, Warn, 3f); _g.Tri(c + new Vector2(0f, 10f), c + new Vector2(-6f, -7f), c + new Vector2(6f, -7f), Color.white); if (jam) Tag(c + Vector2.down * 130f, "RADAR JAMMED", Warn); else Tag(c + Vector2.down * 130f, $"{RadarRange / 1000f:0} KM", Dim, 16f);
        }
    }
}
