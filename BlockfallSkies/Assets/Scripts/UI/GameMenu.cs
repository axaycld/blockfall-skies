using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace BlockfallSkies
{
    public enum MenuPage { None, Title, Chapters, Brief, Settings, Controls, Finished }

    /// <summary>Title screen, chapter select, briefings, settings and controls. Settings and controls also open over the pause screen.</summary>
    public class GameMenu : MonoBehaviour
    {
        /// <summary>The page wanted while no mission is running.</summary>
        public static MenuPage Home = MenuPage.Title;
        /// <summary>The camera shows the jet over the bay instead of circling the city.</summary>
        public static bool JetShot => Home != MenuPage.Brief;
        /// <summary>Where the menu jet is on its lap around the city, and which way it is heading.</summary>
        public static Vector3 JetSpot { get; private set; } = new(-740f, 430f, -1250f); public static float JetYaw { get; private set; } private static float _lap = 197f, _height = 430f;
        private static readonly string[] Names = { "NIGHT FREIGHT", "HIGHWAY RUNWAY", "CANDLE RUN", "IT GREW BACK", "CANYON SIGNAL", "GLASSWING", "FRIENDLY VOICES", "THE DEFECTOR", "EVERY WING", "HOLLOW SUN" };
        private static GameLoopManager Gm => GameLoopManager.Instance;

        private readonly GameObject[] _pages = new GameObject[7]; private readonly GameObject[] _first = new GameObject[7]; private MenuPage _shown, _overlay, _from = MenuPage.Title; private float _in; private RectTransform _root; private HudLines _shade; private PixelText _hint; private bool _erase; private Vector2 _drawn; private float _streak;
        private PixelText _play, _playSub, _name, _kicker, _hull, _resetLabel; private TextMeshProUGUI _body, _wallet; private PixelButton _hullButton; private RawImage _badge; private GameObject _reset; private Action _refresh;
        private readonly PixelPanel[] _cards = new PixelPanel[Story.Chapters]; private readonly PixelText[] _state = new PixelText[Story.Chapters];
        public bool Overlay => _overlay != MenuPage.None;

        public void Build(RectTransform root)
        {
            _root = root; _shade = Ui.Group(root, "MenuShade").AddComponent<HudLines>(); _shade.raycastTarget = false; for (int i = 1; i < 7; i++) { _pages[i] = Ui.Group(root, ((MenuPage)i).ToString()); _pages[i].AddComponent<CanvasGroup>(); _pages[i].SetActive(false); }
            BuildTitle(_pages[1].transform); BuildChapters(_pages[2].transform); BuildBrief(_pages[3].transform); BuildSettings(_pages[4].transform); BuildControls(_pages[5].transform); BuildFinished(_pages[6].transform);
            _hint = Ui.Pixel(root, "", new(60, 38), 3f, Ui.Soft, 0f, Vector2.zero);
        }

        // -- Pages ------------------------------------------------------------------------------------
        private void BuildTitle(Transform t)
        {
            var a = Ui.Pixel(t, "BRICK", new(-860, 388), 20f, new Color(1f, .62f, .20f), 0f); a.Top = new Color(1f, .93f, .62f); a.Depth = 5f; var b = Ui.Pixel(t, "WING", new(-860, 226), 20f, new Color(.42f, .72f, .92f), 0f); b.Top = Ui.White; b.Side = new Color(.08f, .17f, .30f); b.Depth = 5f;
            float y = 96f; PixelButton Row(string s, Action go, float h = 62f, bool main = false) { var x = Ui.Btn(t, s, new(-620, y - h / 2f), new(480, h), go, main, main ? 4f : 3f); y -= h + 12f; return x; }
            var p = Row("PLAY", () => Gm.ShowBriefing(Story.Next), 100f, true); _play = p.Label; _playSub = Ui.Pixel(p.transform, "", new(0, -24), 3f, Ui.White); _first[1] = p.gameObject;
            Row("CHAPTERS", () => Go(MenuPage.Chapters)); Row("SALVAGE RUN", () => Gm.ShowBriefing(SalvageRun.Mode)); Row("SKIRMISH", () => Gm.ShowBriefing(0)); Row("SETTINGS", () => Go(MenuPage.Settings)); Row("CONTROLS", () => Go(MenuPage.Controls)); Row("QUIT", Application.Quit); if (!Application.isMobilePlatform) Ui.Pixel(t, "BEST EXPERIENCED WITH A CONTROLLER", new(-60, 38), 3f, Ui.Gold, 1f, new(1, 0));
        }

        /// <summary>Shown over the menu once, after the outro.</summary>
        private void BuildFinished(Transform t)
        {
            var p = Ui.Panel(t, "Card", Vector2.zero, new(1080, 620), null, null, true).transform; var head = Ui.Pixel(p, "STORY COMPLETE", new(0, 218), 8f, new Color(1f, .66f, .20f)); head.Top = new Color(1f, .84f, .42f); head.Depth = 3f;
            var b = Ui.Text(p, new(0, 88), new(900, 150), 28, TextAlignmentOptions.Center); b.color = new Color(.88f, .92f, .96f); b.text = "You flew all ten chapters and brought Kite home.\nThe sky over Valmora is still yours. Pick a fight whenever you like.";
            _first[6] = Ui.Btn(p, "SALVAGE RUN", new(-250, -62), new(460, 92), () => Gm.ShowBriefing(SalvageRun.Mode), true, 4f).gameObject; Ui.Btn(p, "SKIRMISH", new(250, -62), new(460, 92), () => Gm.ShowBriefing(0), true, 4f); Ui.Pixel(p, "WAVES, UPGRADES, ONE LIFE", new(-250, -132), 2f, Ui.Soft); Ui.Pixel(p, "ONE QUICK FIGHT", new(250, -132), 2f, Ui.Soft); Ui.Btn(p, "MAIN MENU", new(0, -218), new(460, 66), () => Go(MenuPage.Title));
        }

        private void BuildChapters(Transform t)
        {
            var head = Ui.Pixel(t, "CHAPTERS", new(-900, 446), 10f, new Color(1f, .66f, .20f), 0f); head.Top = new Color(1f, .84f, .42f); head.Depth = 3f;
            for (int i = 0; i < Story.Chapters; i++)
            {
                int n = i + 1; var c = Ui.Btn(t, "", new(-728 + i % 5 * 364f, i < 5 ? 186f : -186f), new(344, 352), () => Gm.ShowBriefing(n)); c.Label.gameObject.SetActive(false); var p = _cards[i] = (PixelPanel)c.targetGraphic; p.Thick = 18f; p.Step = 7f; c.Paint(); if (i == 0) _first[2] = c.gameObject;
                var art = Ui.Place<RawImage>(c.transform, "Picture", new(0, 60), new(304, 190)); art.texture = PixelArt.Badge(n); var line = Ui.Place<Image>(c.transform, "Line", new(0, -39), new(308, 8)); _lines[i] = line;
                Ui.Pixel(c.transform, $"CHAPTER {n}", new(0, -64), 3f, Ui.Soft); Ui.Pixel(c.transform, Names[i], new(0, -97), 3f, Ui.White); _state[i] = Ui.Pixel(c.transform, "", new(0, -130), 3f, Ui.Good);
            }
            Ui.Btn(t, "BACK", new(-755, -430), new(290, 62), Back);
        }
        private readonly Image[] _lines = new Image[Story.Chapters];

        private void BuildBrief(Transform t)
        {
            var p = Ui.Panel(t, "Card", new(-470, 0), new(840, 900), null, null, true).transform; _badge = Ui.Place<RawImage>(p, "Badge", new(-294, 356), new(176, 110)); _kicker = Ui.Pixel(p, "", new(-180, 382), 3f, Ui.Soft, 0f); _name = Ui.Pixel(p, "", new(-180, 336), 5f, Ui.Gold, 0f);
            _body = Ui.Text(p, new(0, 25), new(760, 500), 25, TextAlignmentOptions.TopLeft); _body.color = new Color(.88f, .92f, .96f); _first[3] = Ui.Btn(p, "LAUNCH", new(0, -262), new(760, 88), () => Gm.LaunchFromBriefing(), true, 5f).gameObject;
            _hullButton = Ui.Btn(p, "", new(-132, -352), new(496, 60), () => { Gm.ReinforceHull(); Refresh(); }); _hull = _hullButton.Label; Ui.Btn(p, "BACK", new(252, -352), new(256, 60), Back); _wallet = Ui.Text(p, new(0, -409), new(760, 34), 19, TextAlignmentOptions.Left); _wallet.color = Ui.Soft;
        }

        private void BuildSettings(Transform t)
        {
            var p = Ui.Panel(t, "Card", Vector2.zero, new(980, 900), null, null, true).transform; Ui.Pixel(p, "SETTINGS", new(0, 385), 7f, Ui.Gold); float y = 290f;
            void Slide(string s, Func<float> get, Action<float> set)
            {
                var row = Ui.Place<Image>(p, s, new(0, y), new(860, 56)); row.color = new Color(1f, 1f, 1f, .03f); row.raycastTarget = true; var k = row.gameObject.AddComponent<PixelSlider>(); k.transition = Selectable.Transition.None; k.Label = Ui.Pixel(row.transform, s, new(-410, 0), 3f, Ui.White, 0f); k.Bar = Ui.Place<HudLines>(row.transform, "Bar", new(240, 0), new(320, 40)); k.Get = get; k.Set = v => { set(v); Sfx.SaveVolumes(); }; _refresh += k.Paint; _first[4] ??= row.gameObject; y -= 68f;
            }
            Slide("MUSIC", () => Sfx.MusicVolume, v => Sfx.MusicVolume = v); Slide("EFFECTS", () => Sfx.EffectsVolume, v => Sfx.EffectsVolume = v); Slide("RADIO", () => Sfx.RadioVolume, v => Sfx.RadioVolume = v); y -= 14f;
            void Flip(string s, Func<bool> get, Action<bool> set) { PixelButton b = null; b = Ui.Btn(p, "", new(0, y), new(860, 48), () => { set(!get()); Refresh(); }); _refresh += () => b.Label.text = $"{s}:  {(get() ? "ON" : "OFF")}"; y -= 53f; }
            PixelButton level = null; level = Ui.Btn(p, "", new(0, y), new(860, 48), () => { Options.Difficulty++; Refresh(); }); _refresh += () => level.Label.text = $"DIFFICULTY:  {Options.DifficultyName}"; y -= 53f;
            PixelButton look = null; look = Ui.Btn(p, "", new(0, y), new(860, 48), () => { GraphicsLevel.Level++; Refresh(); }); _refresh += () => look.Label.text = $"GRAPHICS:  {GraphicsLevel.Names[GraphicsLevel.Level]}"; y -= 53f;
            Flip("INVERT PITCH", () => Options.InvertPitch, v => Options.InvertPitch = v); Flip("CAMERA SHAKE", () => Options.Shake, v => Options.Shake = v); Flip("CONTROLLER VIBRATION", () => Options.Vibration, v => { Options.Vibration = v; if (v) Rumble.Pulse(.6f, .5f, .35f); }); Flip("REDUCE FLASHING", () => Options.Calm, v => Options.Calm = v); if (!Application.isMobilePlatform) Flip("FULL SCREEN", () => _full, v => { _full = v; Screen.fullScreenMode = v ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed; });
            var r = Ui.Btn(p, "", new(0, y - 10f), new(860, 48), () => { if (!_erase) { _erase = true; Refresh(); return; } _erase = false; Gm.ResetCampaignFromBeginning(); Gm.ShowTitle(); }); _reset = r.gameObject; _resetLabel = r.Label; Ui.Btn(p, "BACK", new(0, -392), new(320, 62), Back, true);
        }
        private bool _full;

        private void BuildControls(Transform t)
        {
            var p = Ui.Panel(t, "Card", Vector2.zero, new(1560, 900), null, null, true).transform; Ui.Pixel(p, "CONTROLS", new(0, 385), 7f, Ui.Gold);
            void Column(float x, string head, params (string keys, string what)[] rows)
            {
                Ui.Pixel(p, head, new(x, 310), 4f, Ui.White, 0f); for (int i = 0; i < rows.Length; i++)
                {
                    float y = 246f - i * 56f, kx = x; foreach (var k in rows[i].keys.Split(' ')) { float w = Mathf.Max(48f, new Func<float>(() => { int n = 0; foreach (char c in k) n += 6; return n * 3f + 22f; })()); var cap = Ui.Panel(p, "Key", new(kx + w / 2f, y), new(w, 46), new Color(.80f, .84f, .88f), new Color(.45f, .51f, .58f)); cap.Raise = 1f; cap.Step = 4f; Ui.Pixel(cap.transform, k, Vector2.zero, 3f, new Color(.08f, .10f, .13f)).Shadow = false; kx += w + 8f; }
                    Ui.Pixel(p, rows[i].what, new(x + 290, y), 3f, rows[i].what.StartsWith("HIGH-G") ? Ui.Gold : Ui.Soft, 0f);
                }
            }
            Column(-730, "KEYBOARD", ("W S", "PITCH DOWN / UP"), ("A D", "ROLL"), ("Q E", "RUDDER"), ("SHIFT CTRL", "FASTER / SLOWER"), ("C", "HIGH-G: HOLD AND PULL"), ("SPACE", "GUNS"), ("F", "MISSILE"), ("R", "FLARES"), ("TAB", "NEXT TARGET, HOLD: WATCH"), ("ESC", "PAUSE"));
            Column(50, "GAMEPAD", ("L-STICK", "PITCH AND ROLL"), ("LB RB", "RUDDER"), ("RT LT", "FASTER / SLOWER"), ("LT + RT", "HIGH-G: HOLD AND PULL"), ("A", "GUNS"), ("B", "MISSILE"), ("X", "FLARES"), ("Y", "NEXT TARGET, HOLD: WATCH"), ("R-STICK", "LOOK AROUND"), ("START", "PAUSE"));
            _first[5] = Ui.Btn(p, "BACK", new(0, -385), new(320, 62), Back, true).gameObject;
        }

        // -- Moving about -------------------------------------------------------------------------------
        /// <summary>Opens a page, over the pause screen if a mission is running.</summary>
        public void Go(MenuPage page) { _erase = false; if (Gm.State == LoopState.Briefing) { if (page is MenuPage.Title or MenuPage.Chapters) _from = page; Home = page; } else _overlay = page; }
        public void Back()
        {
            _erase = false; if (Overlay) { _overlay = MenuPage.None; return; } if (Home == MenuPage.Title) return;
            if (Home == MenuPage.Brief && _from == MenuPage.Chapters && Gm.IsCampaignMode) { Gm.ShowTitle(); Go(MenuPage.Chapters); } else Gm.ShowTitle();
        }

        /// <summary>Handles the back button. Returns true when the menu used it.</summary>
        public bool Press(bool back) { if (_shown == MenuPage.None) return false; if (back) Back(); return true; }

        private void Refresh()
        {
            _refresh?.Invoke(); bool fresh = !Story.Done(1), all = true; for (int i = 0; i < Story.Chapters; i++) { bool done = Story.Done(i + 1); all &= done; _state[i].text = done ? "DONE" : i + 1 == Story.Next ? "NEXT" : ""; _state[i].color = done ? Ui.Good : Ui.Gold; }
            _play.text = fresh && Story.Next == 1 ? "NEW GAME" : all ? "PLAY AGAIN" : "CONTINUE"; _play.Offset = _play.rectTransform.anchoredPosition = new Vector2(0f, 14f); _play.transform.parent.GetComponent<PixelButton>().Sub = _playSub; _playSub.text = $"CHAPTER {Story.Next}: {Names[Story.Next - 1]}";
            int m = Gm.CurrentMissionNumber; string full = Gm.BriefingTitle; int cut = full.IndexOf(": ", StringComparison.Ordinal); _kicker.text = cut > 0 ? full[..cut] : m == SalvageRun.Mode ? "REPLAY MODE" : "QUICK FIGHT"; _name.text = cut > 0 ? full[(cut + 2)..] : full; _badge.texture = PixelArt.Badge(m is >= 1 and <= 10 ? m : 11); _body.text = Gm.BriefingBody;
            bool max = Gm.HullBonus >= .44f; _hull.text = max ? "HULL AT MAXIMUM" : "STRONGER HULL: 15 SALVAGE"; _hullButton.interactable = !max && Gm.SalvageBlocks >= 15; _wallet.text = $"SALVAGE  {Gm.SalvageBlocks}      HULL  +{Gm.HullBonus * 100f:0}%"; _reset.SetActive(!Overlay); _resetLabel.text = _erase ? "ERASE ALL STORY PROGRESS? PRESS AGAIN" : "RESET STORY PROGRESS"; _resetLabel.color = _erase ? Ui.Warn : _resetLabel.color;
        }

        /// <summary>Puts the cursor back on the page after the opening logo.</summary>
        public void Refocus() { if (_shown != MenuPage.None) Ui.Focus(_first[(int)_shown]); }

        private void Update()
        {
            var gm = Gm; if (gm == null || _root == null) return; if (gm.State != LoopState.Briefing && !gm.IsPaused) _overlay = MenuPage.None; var want = gm.State == LoopState.Briefing ? Home : _overlay;
            if (want != _shown || want == MenuPage.Brief && _name != null && !gm.BriefingTitle.EndsWith(_name.text == "" ? "?" : _name.text))
            {
                if (_shown != MenuPage.None) _pages[(int)_shown].SetActive(false); _shown = want; _in = 0f; _full = Screen.fullScreen; Shade(); if (want != MenuPage.None) { _pages[(int)want].SetActive(true); Refresh(); var f = want == MenuPage.Chapters ? _cards[Story.Next - 1].gameObject : _first[(int)want]; Ui.Focus(f); }
            }
            _hint.gameObject.SetActive(_shown != MenuPage.None && !Application.isMobilePlatform); if (_shown == MenuPage.None) return; if (_drawn != _root.rect.size) Shade();
            _in = Mathf.Min(1f, _in + Time.unscaledDeltaTime / .22f); float k = 1f - (1f - _in) * (1f - _in); var pg = _pages[(int)_shown]; pg.GetComponent<CanvasGroup>().alpha = k; ((RectTransform)pg.transform).anchoredPosition = new Vector2(Mathf.Round((k - 1f) * 8f) * 7f, 0f);
            _hint.text = (Gamepad.current != null && gm.Player.ActiveInput == InputDeviceType.Gamepad ? "STICK: MOVE    A: SELECT" : "ARROWS: MOVE    ENTER: SELECT") + (_shown == MenuPage.Title ? "" : gm.Player.ActiveInput == InputDeviceType.Gamepad ? "    B: BACK" : "    ESC: BACK");
            var es = EventSystem.current; if (es != null && (es.currentSelectedGameObject == null || !es.currentSelectedGameObject.activeInHierarchy) && Nudged()) Ui.Focus(_first[(int)_shown]);
            if (_shown == MenuPage.Chapters) for (int i = 0; i < _lines.Length; i++) _lines[i].color = _cards[i].Edge;
            if (gm.State == LoopState.Briefing && JetShot) Hover(gm);
        }

        private static bool Nudged() { var kb = Keyboard.current; var gp = Gamepad.current; return kb != null && kb.anyKey.wasPressedThisFrame || gp != null && (gp.leftStick.ReadValue().sqrMagnitude > .25f || gp.dpad.ReadValue().sqrMagnitude > .25f); }

        /// <summary>Holds the jet in front of the camera with air rushing past it.</summary>
        private void Hover(GameLoopManager gm)
        {
            var p = gm.Player.transform; float t = Time.time; const float radius = 3300f, speed = 135f; _lap = Mathf.Repeat(_lap - speed / radius * Mathf.Rad2Deg * Time.deltaTime, 360f); float a = _lap * Mathf.Deg2Rad; JetYaw = _lap - 90f; Vector3 spot = new(250f + Mathf.Sin(a) * radius, 0f, 1900f + Mathf.Cos(a) * radius), ahead = Quaternion.Euler(0f, JetYaw, 0f) * Vector3.forward;
            float need = 430f; for (int i = 0; i <= 3; i++) need = Mathf.Max(need, World.Surface(spot + ahead * (i * 300f)) + 170f, Solids.Top(spot + ahead * (i * 300f), 80f) + 120f); _height = Mathf.MoveTowards(_height, need, 30f * Time.deltaTime); spot.y = _height; JetSpot = spot;
            p.SetPositionAndRotation(spot + new Vector3(0f, Mathf.Sin(t * .7f) * .7f, 0f), Quaternion.Euler(-3f + Mathf.Sin(t * .5f) * 1.5f, JetYaw, 5f + Mathf.Sin(t * .43f) * 7f)); gm.PlayerPlane.Animate(.45f, 0f, 999f);
            if ((_streak -= Time.deltaTime) > 0f) return; _streak = .05f; Vector3 at = p.position + p.forward * 70f + p.right * UnityEngine.Random.Range(-30f, 30f) + p.up * UnityEngine.Random.Range(-16f, 16f); Fx.Tracer(at, -p.forward * 260f, .6f, new Color(.08f, .09f, .11f), .08f);
        }

        /// <summary>Darkens the side with the text in stepped columns of blocks.</summary>
        private void Shade()
        {
            _drawn = _root.rect.size; _shade.Begin(); Vector2 h = _root.rect.size / 2f; const float b = 60f; if (_shown == MenuPage.Title) for (int i = 0; i * b < h.x * 1.5f; i++) for (int j = 0; j * b < h.y * 2f; j++) { float a = Mathf.Clamp01(1f - (i * b + (Mathf.Repeat(Mathf.Sin(i * 12.9f + j * 78.2f) * 437.5f, 1f) - .5f) * 90f) / (h.x * 1.15f)) * .78f; _shade.Rect(new Vector2(-h.x + (i + .5f) * b, -h.y + (j + .5f) * b), new Vector2(b, b), new Color(.02f, .035f, .07f, a)); }
            else if (_shown is not (MenuPage.None or MenuPage.Brief)) _shade.Rect(Vector2.zero, h * 2f, new Color(.02f, .035f, .07f, .72f)); _shade.End();
        }
    }
}
