using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlockfallSkies
{
    /// <summary>Flight HUD, radar, radio subtitles, touch controls, and the briefing, pause and result screens.</summary>
    public class GameHUD : MonoBehaviour
    {
        private const float RadarRange = 3000f, RadarRadius = 112f;
        private static readonly Color Ink = new(.55f, 1f, .78f, .92f), Dim = new(.6f, 1f, .82f, .85f), Back = new(0f, .04f, .05f, .42f), Warn = new(1f, .33f, .2f, 1f), Gold = new(1f, .86f, .42f, 1f), Panel = new(.03f, .05f, .08f, .92f);

        private Canvas _canvas; private RectTransform _root; private Camera _cam; private HudLines _g; private Material _textMat;
        private readonly List<TextMeshProUGUI> _tags = new(); private int _tagCount;
        private readonly List<Marker> _markers = new();
        private TextMeshProUGUI _speed, _alt, _heading, _objective, _target, _weapons, _alert, _toast, _speaker, _line, _briefTitle, _briefBody, _salvage, _endTitle, _endBody, _hullButton;
        private float _bars; private TextMeshProUGUI _card; private readonly TextMeshProUGUI[] _chapters = new TextMeshProUGUI[Story.Chapters];
        private GameObject _flight, _radio, _barTop, _barBot, _briefing, _pause, _end, _touch, _retry, _next, _pauseButton, _launch, _resume, _restart;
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
            _speed = Text(_flight.transform, new(-372, 0), new(150, 40), 30, TextAlignmentOptions.Right); _alt = Text(_flight.transform, new(372, 0), new(150, 40), 30, TextAlignmentOptions.Left);
            _heading = Text(_flight.transform, new(0, 398), new(120, 34), 24, TextAlignmentOptions.Center);
            _objective = Text(_flight.transform, new(0, 492), new(1150, 64), 27, TextAlignmentOptions.Center); _objective.color = Color.white;
            _target = Text(_flight.transform, new(-44, -44), new(420, 110), 25, TextAlignmentOptions.TopRight, new(1, 1));
            _weapons = Text(_flight.transform, new(-44, 44), new(300, 150), 24, TextAlignmentOptions.BottomRight, new(1, 0));
            _alert = Text(_flight.transform, new(0, 235), new(900, 60), 36, TextAlignmentOptions.Center); _alert.color = Warn;
            _toast = Text(_root, new(0, 320), new(600, 50), 32, TextAlignmentOptions.Center); _toast.color = Gold;
            _card = Text(_root, new(0, 300), new(1500, 260), 40, TextAlignmentOptions.Center);
            _barTop = Bar(1f); _barBot = Bar(0f);

            var radio = Box(_root, "Radio", new(0, 46), new(1060, 104), new Color(.02f, .07f, .06f, .78f), new(.5f, 0)); _radio = radio.gameObject;
            _speaker = Text(radio.transform, new(24, -8), new(500, 30), 21, TextAlignmentOptions.Left, new(0, 1)); _line = Text(radio.transform, new(24, -36), new(1012, 62), 25, TextAlignmentOptions.TopLeft, new(0, 1)); _line.color = Color.white;
            var wave = new GameObject("Waveform", typeof(RectTransform)); wave.transform.SetParent(radio.transform, false); _wave = wave.AddComponent<HudLines>(); _wave.raycastTarget = false; Stretch(_wave.rectTransform);

            BuildTouch(); BuildBriefing(); BuildPause(); BuildEnd(); BuildOffer();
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

        private GameObject Btn(Transform parent, string label, Vector2 pos, Vector2 size, System.Action onClick, bool primary = false)
        {
            var im = Box(parent, label, pos, size, Color.white, null, true); var b = im.gameObject.AddComponent<Button>(); var c = b.colors; Color n = primary ? new Color(.13f, .46f, .42f, .95f) : new Color(.12f, .17f, .22f, .95f);
            c.normalColor = n; c.highlightedColor = c.selectedColor = Color.Lerp(n, new Color(.4f, 1f, .8f, 1f), .35f); c.pressedColor = n * .7f; c.disabledColor = new Color(.1f, .12f, .14f, .6f); c.fadeDuration = .08f; b.colors = c;
            b.onClick.AddListener(() => { Sfx.Ui(Sfx.Clip.Click); onClick(); }); var t = Text(im.transform, Vector2.zero, size - new Vector2(16f, 0f), 23, TextAlignmentOptions.Center); t.text = label; t.color = Color.white; return im.gameObject;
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
            _pauseButton = Btn(_root, "II", new(0, 0), new(64, 54), () => Gm.SetPaused(true)); var r = (RectTransform)_pauseButton.transform; r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f); r.anchoredPosition = new Vector2(28f, -28f);
        }

        private void BuildBriefing()
        {
            _briefing = Box(_root, "Briefing", new(-430, 0), new(860, 940), Panel, null, true).gameObject; var t = _briefing.transform;
            var brand = Text(t, new(0, 420), new(780, 40), 24, TextAlignmentOptions.Left); brand.text = "BLOCKFALL SKIES"; brand.color = Gold; Btn(t, "QUIT", new(330, 420), new(120, 44), Application.Quit);
            _briefTitle = Text(t, new(0, 370), new(780, 54), 38, TextAlignmentOptions.Left); _briefTitle.color = Color.white; _briefBody = Text(t, new(0, 80), new(780, 500), 23, TextAlignmentOptions.TopLeft); _briefBody.color = new Color(.86f, .9f, .94f);
            _launch = Btn(t, "LAUNCH", new(-200, -235), new(380, 70), () => Gm.LaunchFromBriefing(), true); _hullButton = Btn(t, "REINFORCE HULL", new(200, -235), new(380, 70), () => Gm.ReinforceHull()).GetComponentInChildren<TextMeshProUGUI>();
            for (int i = 0; i < Story.Chapters; i++) { int m = i + 1; _chapters[i] = Btn(t, $"{m}", new(-342f + i * 63f, -320), new(57, 54), () => Gm.ShowBriefing(m)).GetComponentInChildren<TextMeshProUGUI>(); } Btn(t, "SKIRMISH", new(316f, -320), new(148, 54), () => Gm.ShowBriefing(0));
            BuildSound(t, new(680, -340)); Btn(t, "SALVAGE RUN", new(0, -385), new(780, 54), () => Gm.ShowBriefing(SalvageRun.Mode)); _salvage = Text(t, new(0, -442), new(780, 50), 18, TextAlignmentOptions.TopLeft); _salvage.color = new Color(.7f, .78f, .82f);
        }

        private void BuildPause()
        {
            var shade = Box(_root, "Pause", Vector2.zero, Vector2.zero, new Color(0f, .01f, .02f, .7f), null, true); Stretch(shade.rectTransform); _pause = shade.gameObject; var t = shade.transform;
            var h = Text(t, new(0, 330), new(600, 60), 44, TextAlignmentOptions.Center); h.text = "PAUSED"; h.color = Color.white;
            _resume = Btn(t, "RESUME", new(0, 235), new(460, 62), () => Gm.SetPaused(false), true); Btn(t, "RETRY FROM CHECKPOINT", new(0, 162), new(460, 62), () => Gm.RetryFromCheckpoint()); Btn(t, "RESTART MISSION", new(0, 89), new(460, 62), () => Gm.RestartMission()); Btn(t, "MISSION SELECT", new(0, 16), new(460, 62), () => Gm.ShowBriefing(Gm.CurrentMissionNumber)); Btn(t, "RESET STORY PROGRESS", new(0, -57), new(460, 62), () => Gm.ResetCampaignFromBeginning()); Btn(t, "QUIT GAME", new(0, -130), new(460, 62), Application.Quit);
            BuildSound(t, new(500, 110)); var c = Text(t, new(0, -310), new(1000, 260), 22, TextAlignmentOptions.Top); c.color = new Color(.82f, .88f, .9f);
            c.text = "<b>KEYBOARD</b>   W/S pitch   A/D roll   Q/E yaw   Shift/Ctrl throttle   <b>C + pitch high-G turn</b>   Space guns   F missile   Tab target (hold to track)   R flares   Right mouse look   Esc pause\n\n<b>GAMEPAD</b>   Left stick fly   LB/RB yaw   RT/LT throttle   <b>LT+RT + pitch high-G turn</b>   A guns   B missile   Y target (hold to track)   X flares   Right stick look   Start pause";
        }

        /// <summary>Three rows of minus, level, plus.</summary>
        private void BuildSound(Transform t, Vector2 at)
        {
            var box = Box(t, "Sound", at, new(420, 250), Panel, null, true).transform; var h = Text(box, new(0, 92), new(380, 40), 26, TextAlignmentOptions.Center); h.text = "SOUND"; h.color = Gold;
            void Row(float y, string label, System.Func<float> get, System.Action<float> set)
            {
                var v = Text(box, new(0, y), new(260, 40), 21, TextAlignmentOptions.Center); v.color = Color.white; void Show() => v.text = $"{label}   {get() * 100f:0}%"; void Step(float d) { set(Mathf.Clamp01(Mathf.Round((get() + d) * 10f) / 10f)); Sfx.SaveVolumes(); _soundRows?.Invoke(); }
                _soundRows += Show; Btn(box, "-", new(-166, y), new(56, 48), () => Step(-.1f)); Btn(box, "+", new(166, y), new(56, 48), () => Step(.1f)); Show();
            }
            Row(38f, "MUSIC", () => Sfx.MusicVolume, x => Sfx.MusicVolume = x); Row(-20f, "EFFECTS", () => Sfx.EffectsVolume, x => Sfx.EffectsVolume = x); Row(-78f, "RADIO", () => Sfx.RadioVolume, x => Sfx.RadioVolume = x);
        }
        private System.Action _soundRows;

        private void BuildEnd()
        {
            _end = Box(_root, "End", new(0, 20), new(900, 430), Panel, null, true).gameObject; var t = _end.transform; _endTitle = Text(t, new(0, 150), new(820, 70), 48, TextAlignmentOptions.Center); _endBody = Text(t, new(0, 40), new(820, 140), 25, TextAlignmentOptions.Center); _endBody.color = Color.white;
            _next = Btn(t, "CONTINUE", new(0, -90), new(380, 62), () => Gm.NextChapter(), true); _retry = Btn(t, "RETRY FROM CHECKPOINT", new(0, -90), new(380, 62), () => Gm.RetryFromCheckpoint(), true); _restart = Btn(t, "RESTART MISSION", new(-200, -162), new(380, 56), () => Gm.RestartMission()); Btn(t, "MISSION SELECT", new(200, -162), new(380, 56), () => Gm.ShowBriefing(Gm.CurrentMissionNumber));
        }

        private GameObject _offer; private readonly TextMeshProUGUI[] _cards = new TextMeshProUGUI[3]; private TextMeshProUGUI _offerHead;

        /// <summary>Three salvaged parts to choose from, below the jet so it stays in view.</summary>
        private void BuildOffer()
        {
            _offer = Group("Offer"); Box(_offer.transform, "HeadBack", new(0, -178), new(1390, 46), Panel); _offerHead = Text(_offer.transform, new(0, -178), new(1500, 44), 28, TextAlignmentOptions.Center); _offerHead.color = Gold;
            for (int i = 0; i < 3; i++) { int n = i; _cards[i] = Btn(_offer.transform, "", new((i - 1) * 470f, -292), new(450, 176), () => Gm.Run.Pick(n)).GetComponentInChildren<TextMeshProUGUI>(); _cards[i].fontSize = 21; }
        }

        private void Offer(GameLoopManager gm)
        {
            var run = gm.Run; bool open = gm.State == LoopState.Choosing && !run.Picked.HasValue; if (_offer.activeSelf != open) _offer.SetActive(open); if (!open) return; bool pad = gm.Player.ActiveInput == InputDeviceType.Gamepad, keys = gm.Player.ActiveInput == InputDeviceType.KeyboardMouse;
            _offerHead.text = $"PICK ONE PART   |   HULL {gm.PlayerPlane.IntegrityRatio * 100f:0}%, repairs 35% when you pick"; for (int i = 0; i < 3; i++)
            {
                bool on = i < run.Offer.Count; _cards[i].transform.parent.gameObject.SetActive(on); if (!on) continue; ((RectTransform)_cards[i].transform.parent).anchoredPosition = new Vector2((i - (run.Offer.Count - 1) * .5f) * 470f, -292f);
                var (name, from, good, bad) = Loadout.About(run.Offer[i]); _cards[i].text = $"<size=26><color=#FFD36B>{(keys ? $"{i + 1}.  " : "")}{name}</color></size>\n<size=17><color=#93A3AC>{from}</color></size>\n\n<color=#7DFFB8>{good}</color>\n<color=#FF8A70>{bad}</color>";
            }
            var kb = Keyboard.current; if (kb == null) return; if (kb.digit1Key.wasPressedThisFrame) run.Pick(0); else if (kb.digit2Key.wasPressedThisFrame) run.Pick(1); else if (kb.digit3Key.wasPressedThisFrame) run.Pick(2);
        }

        // -- Per-frame ------------------------------------------------------------------------------
        private void Update()
        {
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) || (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame)) Gm.SetPaused(!Gm.IsPaused);
        }

        private void LateUpdate()
        {
            var gm = Gm; var pl = gm.Player; bool playing = gm.State == LoopState.Playing, cut = gm.InCutscene, fly = playing && !cut && !gm.IsPaused, touch = pl.ActiveInput == InputDeviceType.Touch;
            _flight.SetActive(fly); _bars = Mathf.MoveTowards(_bars, playing && cut ? 1f : 0f, Time.unscaledDeltaTime / .7f); foreach (var bar in new[] { _barTop, _barBot }) { bar.SetActive(_bars > 0f); ((RectTransform)bar.transform).sizeDelta = new Vector2(0f, 96f * Mathf.SmoothStep(0f, 1f, _bars)); } _touch.SetActive(fly && touch); _pauseButton.SetActive(playing && !gm.IsPaused && touch); _briefing.SetActive(gm.State == LoopState.Briefing); _pause.SetActive(gm.IsPaused); _end.SetActive(gm.State is LoopState.Won or LoopState.Lost);
            var ds = DialogueSystem.Instance; bool talk = ds.HasActiveLine && gm.State != LoopState.Briefing && !gm.IsPaused; _radio.SetActive(talk);
            if (talk) { _speaker.text = ds.CurrentLine.Speaker.ToString().ToUpper(); _speaker.color = DialogueSystem.GetSpeakerColor(ds.CurrentLine.Speaker); _line.text = ds.CurrentLine.Text; Waveform(); }
            float ct = gm.Sequencer.BeatElapsed; string title = playing && cut ? gm.Sequencer.ObjectiveText : ""; bool roll = title.Length > 90; _card.text = title; _card.fontSize = roll ? 25 : 40; _card.color = new Color(1f, .95f, .85f, Mathf.Clamp01(ct - .8f) * Mathf.Clamp01((roll ? 24f : 6f) - ct)); _card.gameObject.SetActive(title != "" && ct < 25f);
            _toast.gameObject.SetActive(playing && gm.CheckpointToastTimer > 0f); _toast.text = gm.ToastText;
            Offer(gm); Panels(gm); if (fly) Flight(gm, pl, touch);
        }

        /// <summary>Radio frame and voice bars.</summary>
        private void Waveform()
        {
            _wave.Begin(); Vector2 h = new(530f, 52f); Color c = new(.35f, .9f, .66f, .75f); foreach (float s in new[] { -1f, 1f }) { _wave.Line(new(-h.x, s * h.y), new(h.x, s * h.y), c, 1.5f); _wave.Line(new(s * h.x, -h.y), new(s * h.x, h.y), c, 1.5f); }
            for (int i = 0; i < 44; i++) { float a = Mathf.PerlinNoise(i * .55f, Time.time * 9f), env = Mathf.Sin((i + .5f) / 44f * Mathf.PI); _wave.Rect(new(300f + i * 5f, 32f), new(2.5f, 2f + 26f * a * a * env), c); }
            _wave.End();
        }

        private void Panels(GameLoopManager gm)
        {
            if (gm.State == LoopState.Briefing)
            {
                _briefTitle.text = gm.BriefingTitle; for (int i = 0; i < Story.Chapters; i++) _chapters[i].color = i + 1 == gm.CurrentMissionNumber ? Gold : Story.Done(i + 1) ? new Color(.45f, 1f, .75f) : Color.white; _briefBody.text = gm.BriefingBody; bool maxed = gm.HullBonus >= .44f; _hullButton.text = maxed ? "HULL AT MAXIMUM" : "REINFORCE HULL (15)"; _hullButton.GetComponentInParent<Button>().interactable = !maxed && gm.SalvageBlocks >= 15;
                _salvage.text = $"SALVAGE {gm.SalvageBlocks}   |   HULL +{gm.HullBonus * 100f:0}%\nChapters in green are finished. Your story and salvage are saved after every chapter.";
            }
            if (_end.activeSelf)
            {
                bool won = gm.State == LoopState.Won; _restart.GetComponentInChildren<TextMeshProUGUI>().text = gm.IsRun ? "NEW RUN" : "RESTART MISSION"; _endTitle.text = gm.IsRun ? won ? "RUN COMPLETE" : "RUN OVER" : won ? $"MISSION CLEAR   {gm.ComputeMissionRank()}" : "MISSION FAILED"; _endTitle.color = won ? Gold : Warn; _endBody.text = gm.EndSummaryText + $"\n<size=85%>TIME {Clock(gm.MissionTimer)}   SALVAGE {gm.SalvageBlocks}</size>";
                bool cp = !won && gm.IsCampaignMode && gm.Sequencer.Checkpoint.Valid; _next.SetActive(won); _retry.SetActive(cp);
            }
            // Give keyboard and gamepad users a focused button whenever a new panel opens
            var open = _briefing.activeSelf ? _briefing : _pause.activeSelf ? _pause : _end.activeSelf ? _end : _offer.activeSelf ? _offer : null; if (open == _openPanel) return; _openPanel = open;
            EventSystem.current?.SetSelectedGameObject(open == _briefing ? _launch : open == _pause ? _resume : open == _offer && open != null ? _cards[0].transform.parent.gameObject : open == _end && open != null ? (_next.activeSelf ? _next : _retry.activeSelf ? _retry : _restart) : null);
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
            HurtEdge(Time.time - gm.PlayerPlane.LastHitTime);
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

        /// <summary>A hit lights red blocks round the edge of the screen and leaves the middle clear.</summary>
        private void HurtEdge(float since)
        {
            float k = 1f - since / .5f; if (k <= 0f || since < 0f) return; const float b = 48f; Vector2 h = _root.rect.size / 2f; int nx = Mathf.CeilToInt(h.x * 2f / b), ny = Mathf.CeilToInt(h.y * 2f / b), seed = Mathf.FloorToInt((Time.time - since) * 50f);
            for (int x = 0; x < nx; x++) for (int y = 0; y < ny; y++)
            {
                int ring = Mathf.Min(Mathf.Min(x, nx - 1 - x), Mathf.Min(y, ny - 1 - y)); if (ring > 1) continue; float r = Mathf.Repeat(Mathf.Sin(x * 12.99f + y * 78.23f + seed) * 437.58f, 1f); if (ring == 1 && r > .45f) continue;
                _g.Rect(new Vector2((x + .5f) * b - h.x, (y + .5f) * b - h.y), new Vector2(b, b), new Color(.85f, .07f, .02f, k * (ring == 0 ? .5f : .28f) * (.55f + .45f * r)));
            }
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
