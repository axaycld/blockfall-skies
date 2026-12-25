using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BlockfallSkies
{
    /// <summary>
    /// Ace-Combat-style uGUI + TextMeshPro HUD with target lock diamond, center gun reticle,
    /// rattling dashboard toy plane, radio bar, and touch controls.
    /// </summary>
    public class GameHUD : MonoBehaviour
    {
        private GameObject _statsPanel;
        private GameObject _targetPanel;
        private TextMeshProUGUI _statsText;
        private TextMeshProUGUI _radioText;
        private TextMeshProUGUI _targetText;
        private TextMeshProUGUI _objectiveText;
        private RectTransform _toyPlaneIcon;
        private RectTransform _targetBox;
        private Image _targetBoxImg;
        private GameObject _letterboxTop;
        private GameObject _letterboxBot;
        private GameObject _briefingPanel;
        private TextMeshProUGUI _briefingTitle;
        private TextMeshProUGUI _briefingBody;
        private TextMeshProUGUI _briefingSalvage;
        private TextMeshProUGUI _checkpointToast;
        private TextMeshProUGUI _radarWarnText;
        private GameObject _endPanel;
        private TextMeshProUGUI _endTitle;
        private GameObject _retryCpBtn;
        private GameObject _nextMissionBtn;
        private GameObject _touchGroup;
        private RectTransform _minimapPanel;
        private readonly List<Image> _minimapBlips = new();
        private TextMeshProUGUI _commsSpeakerText;
        private TextMeshProUGUI _commsCodeText;
        private readonly List<RectTransform> _waveBars = new();
        private readonly List<Image> _waveBarImgs = new();

        private Vector2 _toyBasePos;
        private Camera _cam;

        private void Start()
        {
            _cam = Camera.main;
            BuildCanvas();
        }

        private void BuildCanvas()
        {
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }

            var canvasGo = new GameObject("HUD_Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasGo.AddComponent<GraphicRaycaster>();

            // Center gun reticle
            var retGo = new GameObject("Reticle");
            retGo.transform.SetParent(canvasGo.transform, false);
            var retImg = retGo.AddComponent<Image>();
            retImg.color = new Color(Palette.EngineGlow.r, Palette.EngineGlow.g, Palette.EngineGlow.b, 0.7f);
            var retRt = retImg.rectTransform;
            retRt.anchorMin = retRt.anchorMax = new Vector2(0.5f, 0.5f);
            retRt.sizeDelta = new Vector2(10f, 10f);
            retRt.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // Screen-space Target Lock Diamond
            var tbGo = new GameObject("TargetBox");
            tbGo.transform.SetParent(canvasGo.transform, false);
            _targetBoxImg = tbGo.AddComponent<Image>();
            _targetBoxImg.color = new Color(Palette.TargetAccent.r, Palette.TargetAccent.g, Palette.TargetAccent.b, 0.65f);
            _targetBox = _targetBoxImg.rectTransform;
            _targetBox.sizeDelta = new Vector2(26f, 26f);
            _targetBox.localRotation = Quaternion.Euler(0f, 0f, 45f);

            // Top-left backing + flight stats (positioned below letterbox bar)
            _statsPanel = CreateBackdrop(canvasGo.transform, new Vector2(20, -82), new Vector2(0, 1), new Vector2(460, 110));
            _statsText = CreateLabel(_statsPanel.transform, "Stats", new Vector2(14, -10), new Vector2(0, 1), new Vector2(0, 1), 22);

            // Top-right backing + target info
            _targetPanel = CreateBackdrop(canvasGo.transform, new Vector2(-20, -82), new Vector2(1, 1), new Vector2(440, 92));
            _targetText = CreateLabel(_targetPanel.transform, "Target", new Vector2(-14, -10), new Vector2(1, 1), new Vector2(1, 1), 22);
            _targetText.alignment = TextAlignmentOptions.TopRight;

            // Top-center Mission Objective banner
            _objectiveText = CreateLabel(canvasGo.transform, "Objective", new Vector2(0, -24), new Vector2(0.5f, 1), new Vector2(0.5f, 1), 24);
            _objectiveText.alignment = TextAlignmentOptions.Center;
            _objectiveText.color = Palette.EngineGlow;

            // Cinematic Cutscene Letterbox Bars
            _letterboxTop = CreateLetterbox(canvasGo.transform, true);
            _letterboxBot = CreateLetterbox(canvasGo.transform, false);

            // Bottom-center radio bar
            CreateBackdrop(canvasGo.transform, new Vector2(0, 26), new Vector2(0.5f, 0), new Vector2(960, 62));
            _radioText = CreateLabel(canvasGo.transform, "Radio", new Vector2(0, 38), new Vector2(0.5f, 0), new Vector2(0.5f, 0), 24);
            _radioText.alignment = TextAlignmentOptions.Center;
            _radioText.rectTransform.sizeDelta = new Vector2(920, 50);

            // Missile Lock Warning Badge (hidden during calm flight & briefing; pulses red ONLY on enemy lock!)
            var toyGo = new GameObject("MissileLockWarn");
            toyGo.transform.SetParent(canvasGo.transform, false);
            var toyImg = toyGo.AddComponent<Image>();
            toyImg.color = new Color(0.85f, 0.14f, 0.10f, 0.86f);
            _toyPlaneIcon = toyImg.rectTransform;
            _toyPlaneIcon.anchorMin = _toyPlaneIcon.anchorMax = new Vector2(0.5f, 0.17f);
            _toyPlaneIcon.sizeDelta = new Vector2(310f, 36f);
            _toyBasePos = _toyPlaneIcon.anchoredPosition;
            var warnLbl = CreateLabel(toyGo.transform, "WarnTxt", Vector2.zero, Vector2.zero, Vector2.one, 18);
            warnLbl.alignment = TextAlignmentOptions.Center;
            warnLbl.rectTransform.offsetMin = warnLbl.rectTransform.offsetMax = Vector2.zero;
            warnLbl.text = "MISSILE LOCK - FLARE [R]";
            toyGo.SetActive(false);

            // Minimap Radar (bottom-left)
            BuildMinimap(canvasGo.transform);

            // Reference Emerald-Cyan Radio Waveform Comms Box (bottom-right, Ref Images 1, 3 & 4!)
            BuildRadioWaveformBox(canvasGo.transform);

            // Checkpoint Toast & Radar Detection Warning
            _checkpointToast = CreateLabel(canvasGo.transform, "CheckpointToast", new Vector2(0, -110), new Vector2(0.5f, 1), new Vector2(0.5f, 1), 26);
            _checkpointToast.alignment = TextAlignmentOptions.Center;
            _checkpointToast.color = Palette.EngineGlow;
            _checkpointToast.gameObject.SetActive(false);

            _radarWarnText = CreateLabel(canvasGo.transform, "RadarWarn", new Vector2(0, -155), new Vector2(0.5f, 1), new Vector2(0.5f, 1), 24);
            _radarWarnText.alignment = TextAlignmentOptions.Center;
            _radarWarnText.color = Palette.LatticeCore;
            _radarWarnText.gameObject.SetActive(false);

            // Pre-Sortie Briefing Panel
            BuildBriefingPanel(canvasGo.transform);

            // End-of-loop panel
            _endPanel = new GameObject("EndPanel");
            _endPanel.transform.SetParent(canvasGo.transform, false);
            var bg = _endPanel.AddComponent<Image>();
            bg.color = new Color(Palette.HudPanel.r, Palette.HudPanel.g, Palette.HudPanel.b, 0.92f);
            var endRt = bg.rectTransform;
            endRt.anchorMin = endRt.anchorMax = new Vector2(0.5f, 0.5f);
            endRt.sizeDelta = new Vector2(680, 360);

            _endTitle = CreateLabel(_endPanel.transform, "EndTitle", new Vector2(0, 75), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), 30);
            _endTitle.alignment = TextAlignmentOptions.Center;
            _endTitle.rectTransform.sizeDelta = new Vector2(620, 160);

            _retryCpBtn = CreateButton(_endPanel.transform, "RetryCpBtn", "RETRY CHECKPOINT", new Vector2(-150, -90), () =>
                GameLoopManager.Instance.RetryFromCheckpoint());
            CreateButton(_endPanel.transform, "RestartBtn", "RESTART MISSION", new Vector2(150, -90), () =>
                GameLoopManager.Instance.RestartMission());
            _nextMissionBtn = CreateButton(_endPanel.transform, "NextMissionBtn", "NEXT CHAPTER", new Vector2(-150, -90), () =>
            {
                var gm = GameLoopManager.Instance;
                if (gm.IsCampaignMode && gm.CurrentMissionNumber == 1) gm.ShowBriefing(2);
                else if (gm.IsCampaignMode && gm.CurrentMissionNumber == 2) gm.ShowBriefing(3);
                else gm.ShowBriefing(0);
            });
            _endPanel.SetActive(false);

            // Quick mode switch & full story reset buttons cleanly BELOW top-right target box
            CreateButton(canvasGo.transform, "QuickSwitch", "M1 / M2 / M3 / SKIRMISH", new Vector2(820, 325), () =>
            {
                var gm = GameLoopManager.Instance;
                if (gm.IsCampaignMode && gm.CurrentMissionNumber == 1) gm.ShowBriefing(2);
                else if (gm.IsCampaignMode && gm.CurrentMissionNumber == 2) gm.ShowBriefing(3);
                else if (gm.IsCampaignMode && gm.CurrentMissionNumber == 3) gm.ShowBriefing(0);
                else gm.ShowBriefing(1);
            });
            CreateButton(canvasGo.transform, "ResetStoryBtn", "RESET STORY", new Vector2(820, 255), () =>
                GameLoopManager.Instance.ResetCampaignFromBeginning());

            // Touch buttons
            _touchGroup = new GameObject("TouchControls");
            _touchGroup.transform.SetParent(canvasGo.transform, false);
            var tgRt = _touchGroup.AddComponent<RectTransform>();
            tgRt.anchorMin = Vector2.zero;
            tgRt.anchorMax = Vector2.one;
            tgRt.offsetMin = tgRt.offsetMax = Vector2.zero;

            CreateButton(_touchGroup.transform, "BtnFire", "GUNS", new Vector2(760, -340), () =>
                GameLoopManager.Instance.Player.SetTouchFire(true));
            CreateButton(_touchGroup.transform, "BtnMissile", "MISSILE", new Vector2(760, -230), () =>
                GameLoopManager.Instance.Player.TriggerMissile());
            CreateButton(_touchGroup.transform, "BtnFlare", "FLARE", new Vector2(580, -340), () =>
                GameLoopManager.Instance.Player.TriggerFlare());
            _touchGroup.SetActive(Application.isMobilePlatform || Input.touchSupported);
        }

        private void Update()
        {
            var gm = GameLoopManager.Instance;
            if (gm == null || gm.Player == null) return;
            if (_cam == null) _cam = Camera.main;

            var p = gm.Player;
            var vp = gm.PlayerPlane;

            _statsText.text =
                $"SPD {p.Speed:0}  ALT {p.Altitude:0}m\n" +
                $"HULL {(vp.IntegrityRatio * 100f):0}%  L-WING {(vp.LeftWingRatio * 100f):0}%  R-WING {(vp.RightWingRatio * 100f):0}%\n" +
                $"SALVAGE: {gm.SalvageBlocks}   CONTACTS: {gm.TargetsRemaining}";

            if (p.CurrentTarget != null && p.CurrentTarget.IsAlive)
            {
                float dist = Vector3.Distance(p.transform.position, p.CurrentTarget.transform.position);
                string tag = p.CurrentTarget.IsCoreExposed ? "[CORE EXPOSED!]" :
                             (p.CurrentTarget.isLatticeLinked ? "[REBUILDER]" : "[DRONE]");
                _targetText.text = $"TGT: {p.CurrentTarget.name} {tag}\nDIST: {dist:0}m";
                _targetText.color = p.CurrentTarget.IsCoreExposed ? Palette.LatticeCore : Palette.TargetAccent;

                if (_cam != null)
                {
                    Vector3 screen = _cam.WorldToScreenPoint(p.CurrentTarget.transform.position);
                    bool inFront = screen.z > 0f;
                    _targetBox.gameObject.SetActive(inFront);
                    if (inFront)
                    {
                        _targetBox.position = screen;
                        _targetBoxImg.color = p.CurrentTarget.IsCoreExposed ? Palette.LatticeCore : Palette.TargetAccent;
                    }
                }
            }
            else
            {
                _targetText.text = "NO TARGET";
                _targetText.color = Palette.HudText;
                _targetBox.gameObject.SetActive(false);
            }

            var ds = DialogueSystem.Instance;
            bool radioActive = ds != null && ds.HasActiveLine;
            _radioText.text = radioActive ? ds.GetFormattedLine() : (gm.IsCampaignMode ? "" : gm.RadioLine);
            UpdateRadioWaveformBox(ds, radioActive);

            bool isCutscene = gm.IsCampaignMode && gm.Sequencer != null && gm.Sequencer.CurrentMode == MissionMode.Cutscene;
            _letterboxTop.SetActive(isCutscene);
            _letterboxBot.SetActive(isCutscene);
            _objectiveText.text = (gm.IsCampaignMode && gm.Sequencer != null) ? gm.Sequencer.ObjectiveText : "SKIRMISH: CLEAR ALL CONTACTS";
            UpdateMinimap(gm);

            bool showFlightHud = gm.State != LoopState.Briefing;
            if (_statsPanel != null) _statsPanel.SetActive(showFlightHud);
            if (_targetPanel != null) _targetPanel.SetActive(showFlightHud);

            bool showLockWarn = showFlightHud && p.IsLockedOnByEnemy;
            if (_toyPlaneIcon != null)
            {
                _toyPlaneIcon.gameObject.SetActive(showLockWarn);
                if (showLockWarn)
                    _toyPlaneIcon.anchoredPosition = _toyBasePos + Random.insideUnitCircle * 6f;
            }

            if (gm.State == LoopState.Briefing)
            {
                if (!_briefingPanel.activeSelf) _briefingPanel.SetActive(true);
                _briefingTitle.text = gm.BriefingTitle;
                _briefingBody.text = gm.BriefingBody;
                _briefingSalvage.text = $"SALVAGE: {gm.SalvageBlocks}   HULL: {(vp.IntegrityRatio * 100f):0}%";
                _endPanel.SetActive(false);
                _letterboxTop.SetActive(false);
                _letterboxBot.SetActive(false);
                return;
            }
            if (_briefingPanel.activeSelf) _briefingPanel.SetActive(false);

            _checkpointToast.gameObject.SetActive(gm.CheckpointToastTimer > 0f);
            if (gm.CheckpointToastTimer > 0f) _checkpointToast.text = "[ CHECKPOINT REACHED ]";

            _radarWarnText.gameObject.SetActive(gm.RadarDetectionPct > 1f);
            if (gm.RadarDetectionPct > 1f) _radarWarnText.text = $"RADAR EXPOSURE: {gm.RadarDetectionPct:0}% (DROP BELOW 45m!)";

            if (gm.State != LoopState.Playing && !_endPanel.activeSelf)
            {
                _endPanel.SetActive(true);
                bool won = gm.State == LoopState.Won;
                _retryCpBtn.SetActive(!won && gm.Sequencer != null && gm.Sequencer.Checkpoint.Valid);
                _nextMissionBtn.SetActive(won);
                if (won)
                {
                    int mins = Mathf.FloorToInt(gm.MissionTimer / 60f);
                    int secs = Mathf.FloorToInt(gm.MissionTimer % 60f);
                    _endTitle.text = $"{gm.EndSummaryText}\nTIME: {mins:00}:{secs:00}  |  RANK: {gm.ComputeMissionRank()}  |  SALVAGE: {gm.SalvageBlocks}";
                    _endTitle.color = Palette.EngineGlow;
                }
                else
                {
                    _endTitle.text = string.IsNullOrEmpty(gm.EndSummaryText) ? "AIRCRAFT LOST" : gm.EndSummaryText;
                    _endTitle.color = Palette.HudDanger;
                }
            }
            else if (gm.State == LoopState.Playing && _endPanel.activeSelf)
            {
                _endPanel.SetActive(false);
            }
        }

        private void BuildMinimap(Transform parent)
        {
            var go = new GameObject("MinimapRadar");
            go.transform.SetParent(parent, false);
            var bg = go.AddComponent<Image>();
            bg.color = new Color(Palette.HudPanel.r, Palette.HudPanel.g, Palette.HudPanel.b, 0.72f);
            _minimapPanel = bg.rectTransform;
            _minimapPanel.anchorMin = _minimapPanel.anchorMax = _minimapPanel.pivot = new Vector2(0f, 0f);
            _minimapPanel.anchoredPosition = new Vector2(24f, 24f);
            _minimapPanel.sizeDelta = new Vector2(180f, 180f);

            // Player center marker
            var playerDot = new GameObject("PlayerBlip");
            playerDot.transform.SetParent(_minimapPanel, false);
            var pImg = playerDot.AddComponent<Image>();
            pImg.color = Palette.HudText;
            var pRt = pImg.rectTransform;
            pRt.anchorMin = pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(8f, 10f);

            // Pool 24 radar blips
            for (int i = 0; i < 24; i++)
            {
                var b = new GameObject($"Blip_{i}");
                b.transform.SetParent(_minimapPanel, false);
                var img = b.AddComponent<Image>();
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                img.rectTransform.sizeDelta = new Vector2(7f, 7f);
                b.SetActive(false);
                _minimapBlips.Add(img);
            }
        }

        private void UpdateMinimap(GameLoopManager gm)
        {
            if (_minimapPanel == null || gm.Player == null) return;
            int idx = 0;
            Transform pTf = gm.Player.transform;
            float range = 700f;
            float halfSize = 80f;

            bool jammed = false;
            foreach (var t in gm.Targets)
                if (t != null && t.IsAlive && t.showRadarJam) { jammed = true; break; }

            void PlotBlip(Vector3 worldPos, Color col, float size = 7f)
            {
                if (idx >= _minimapBlips.Count) return;
                Vector3 delta = worldPos - pTf.position;
                if (jammed) delta += new Vector3(Random.Range(-120f, 120f), 0f, Random.Range(-120f, 120f));
                float yawRad = pTf.eulerAngles.y * Mathf.Deg2Rad;
                float rx = delta.x * Mathf.Cos(yawRad) - delta.z * Mathf.Sin(yawRad);
                float rz = delta.x * Mathf.Sin(yawRad) + delta.z * Mathf.Cos(yawRad);
                Vector2 uiPos = Vector2.ClampMagnitude(new Vector2(rx, rz) / range, 1f) * halfSize;

                var blip = _minimapBlips[idx++];
                blip.gameObject.SetActive(true);
                blip.color = col;
                blip.rectTransform.anchoredPosition = uiPos;
                blip.rectTransform.sizeDelta = new Vector2(size, size);
            }

            if (gm.IsCampaignMode && gm.CurrentMissionNumber == 1 && gm.Mission1 != null)
            {
                foreach (var ring in gm.Mission1.ActiveRings)
                    if (ring != null) PlotBlip(ring.transform.position, Palette.EngineGlow, 9f);
                if (gm.Mission1.RedPlatform != null)
                    PlotBlip(gm.Mission1.RedPlatform.transform.position, Palette.LatticeCore, 10f);
                if (gm.Mission1.EnemyVessel != null)
                    PlotBlip(gm.Mission1.EnemyVessel.transform.position, Palette.PatchMismatched, 11f);
                foreach (var d in gm.Mission1.DroneSwarm)
                    if (d != null) PlotBlip(d.transform.position, Palette.LatticeCore, 7f);
            }
            else
            {
                foreach (var t in gm.Targets)
                {
                    if (t != null && t.IsAlive)
                        PlotBlip(t.transform.position, t.isLatticeLinked ? Palette.LatticeCore : Palette.TargetAccent, 8f);
                }
            }

            for (int i = idx; i < _minimapBlips.Count; i++)
                _minimapBlips[i].gameObject.SetActive(false);
        }

        /// <summary>
        /// Translucent emerald-cyan Radio Waveform Comms Box matching Ref Images 1, 3 & 4 (bottom-right corner):
        /// glowing cyan-emerald frame, frequency header ("0417.90A0.0"), broadcast icon, speaker name & 22 live equalizer bars.
        /// </summary>
        private void BuildRadioWaveformBox(Transform parent)
        {
            Color borderCol = new Color(0.24f, 0.88f, 0.68f, 0.85f);
            Color fillCol   = new Color(0.03f, 0.13f, 0.14f, 0.72f);

            var panel = new GameObject("RadioWaveformPanel");
            panel.transform.SetParent(parent, false);
            var bg = panel.AddComponent<Image>();
            bg.color = fillCol;
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-24f, 22f);
            rt.sizeDelta = new Vector2(290f, 114f);

            // Crisp 2px glowing emerald border lines
            void AddEdge(string n, Vector2 min, Vector2 max, Vector2 size, Vector2 pos)
            {
                var e = new GameObject(n);
                e.transform.SetParent(rt, false);
                var img = e.AddComponent<Image>();
                img.color = borderCol;
                var ert = img.rectTransform;
                ert.anchorMin = min; ert.anchorMax = max;
                ert.anchoredPosition = pos; ert.sizeDelta = size;
            }
            AddEdge("TopLine",   new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 2f), new Vector2(0f, -1f));
            AddEdge("BotLine",   new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 2f), new Vector2(0f, 1f));
            AddEdge("LeftLine",  new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(2f, 0f), new Vector2(1f, 0f));
            AddEdge("RightLine", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(2f, 0f), new Vector2(-1f, 0f));

            // Tiny tech frequency code perched above top-right edge (Ref Images 3 & 4!)
            _commsCodeText = CreateLabel(rt, "CommsCode", new Vector2(-4f, 20f), new Vector2(1f, 1f), new Vector2(1f, 1f), 13);
            _commsCodeText.alignment = TextAlignmentOptions.BottomRight;
            _commsCodeText.color = new Color(0.45f, 0.94f, 0.78f, 0.80f);
            _commsCodeText.rectTransform.sizeDelta = new Vector2(180f, 22f);
            _commsCodeText.text = "0417.90A0.0";

            // Broadcast antenna glyph box on the left
            var iconGo = new GameObject("SignalIcon");
            iconGo.transform.SetParent(rt, false);
            var iconTxt = iconGo.AddComponent<TextMeshProUGUI>();
            iconTxt.text = "((o))";
            iconTxt.fontSize = 20;
            iconTxt.alignment = TextAlignmentOptions.Center;
            iconTxt.color = new Color(0.32f, 0.95f, 0.74f, 0.92f);
            var irt = iconTxt.rectTransform;
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(12f, 8f);
            irt.sizeDelta = new Vector2(60f, 54f);

            // Speaker callsign name ("Pip", "Varga", "Anvil", "Tower")
            _commsSpeakerText = CreateLabel(rt, "CommsSpeaker", new Vector2(80f, -12f), new Vector2(0f, 1f), new Vector2(0f, 1f), 22);
            _commsSpeakerText.alignment = TextAlignmentOptions.TopLeft;
            _commsSpeakerText.color = new Color(0.72f, 0.98f, 0.88f, 0.96f);
            _commsSpeakerText.rectTransform.sizeDelta = new Vector2(195f, 34f);
            _commsSpeakerText.text = "Pip";

            // 22 vertical glowing emerald audio-spectrum bars along the bottom
            int barCount = 22;
            float startX = 82f;
            float spacing = 8.8f;
            for (int i = 0; i < barCount; i++)
            {
                var bar = new GameObject($"WaveBar_{i}");
                bar.transform.SetParent(rt, false);
                var bImg = bar.AddComponent<Image>();
                bImg.color = new Color(0.32f, 0.96f, 0.72f, 0.90f);
                var brt = bImg.rectTransform;
                brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0f, 0f);
                brt.anchoredPosition = new Vector2(startX + i * spacing, 10f);
                brt.sizeDelta = new Vector2(4.2f, 8f);
                _waveBars.Add(brt);
                _waveBarImgs.Add(bImg);
            }
        }

        private void UpdateRadioWaveformBox(DialogueSystem ds, bool active)
        {
            if (_waveBars.Count == 0) return;
            float t = Time.time;

            if (active && ds != null)
            {
                var line = ds.CurrentLine;
                string spk = line.IsSpoof ? $"{line.Speaker}?" : line.Speaker.ToString();
                if (_commsSpeakerText != null) _commsSpeakerText.text = spk;
            }
            else if (_commsSpeakerText != null)
            {
                _commsSpeakerText.text = "CH-04.17";
            }

            Color activeCol = new Color(0.36f, 0.98f, 0.76f, 0.94f);
            Color idleCol   = new Color(0.20f, 0.62f, 0.54f, 0.50f);
            int count = _waveBars.Count;
            for (int i = 0; i < count; i++)
            {
                float norm = (float)i / (count - 1);
                float env = Mathf.Sin(norm * Mathf.PI); // taller center peaks like voice audio!
                float h;
                if (active)
                {
                    float w1 = Mathf.Abs(Mathf.Sin(t * (9.5f + (i % 5) * 2.1f) + i * 0.75f));
                    float w2 = Mathf.Abs(Mathf.Cos(t * (16.0f + (i % 3) * 3.4f) - i * 1.3f));
                    h = Mathf.Lerp(5f, 50f, (w1 * 0.62f + w2 * 0.38f) * (0.35f + 0.65f * env));
                }
                else
                {
                    float idle = 0.5f + 0.5f * Mathf.Sin(t * 2.4f + i * 0.6f);
                    h = Mathf.Lerp(3f, 9f, idle * (0.4f + 0.6f * env));
                }
                _waveBars[i].sizeDelta = new Vector2(4.2f, h);
                _waveBarImgs[i].color = active ? activeCol : idleCol;
            }
        }

        private GameObject CreateLetterbox(Transform parent, bool top)
        {
            var go = new GameObject(top ? "LetterboxTop" : "LetterboxBot");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Color.black;
            var rt = img.rectTransform;
            rt.anchorMin = new Vector2(0f, top ? 1f : 0f);
            rt.anchorMax = new Vector2(1f, top ? 1f : 0f);
            rt.pivot = new Vector2(0.5f, top ? 1f : 0f);
            rt.sizeDelta = new Vector2(0f, 74f);
            go.SetActive(false);
            return go;
        }

        private GameObject CreateBackdrop(Transform parent, Vector2 pos, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject("Panel");
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = new Color(Palette.HudPanel.r, Palette.HudPanel.g, Palette.HudPanel.b, 0.58f);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return go;
        }

        private TextMeshProUGUI CreateLabel(Transform parent, string name, Vector2 pos, Vector2 min, Vector2 max, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.fontSize = size;
            tmp.color = Palette.HudText;
            var rt = tmp.rectTransform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = min;
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(700, 140);
            return tmp;
        }

        private void BuildBriefingPanel(Transform parent)
        {
            // Ace Combat-style side/bottom tactical briefing overlay leaving 75% of the live 3D world flyover visible
            _briefingPanel = new GameObject("BriefingPanel");
            _briefingPanel.transform.SetParent(parent, false);
            var bg = _briefingPanel.AddComponent<Image>();
            bg.color = new Color(Palette.HudPanel.r, Palette.HudPanel.g, Palette.HudPanel.b, 0.84f);
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(28f, 28f);
            rt.sizeDelta = new Vector2(680f, 430f);

            _briefingTitle = CreateLabel(_briefingPanel.transform, "BriefTitle", new Vector2(24, -18), new Vector2(0f, 1f), new Vector2(0f, 1f), 28);
            _briefingTitle.alignment = TextAlignmentOptions.TopLeft;
            _briefingTitle.color = Palette.EngineGlow;

            _briefingBody = CreateLabel(_briefingPanel.transform, "BriefBody", new Vector2(24, -66), new Vector2(0f, 1f), new Vector2(0f, 1f), 17);
            _briefingBody.alignment = TextAlignmentOptions.TopLeft;
            _briefingBody.rectTransform.sizeDelta = new Vector2(630f, 260f);

            _briefingSalvage = CreateLabel(_briefingPanel.transform, "BriefSalvage", new Vector2(24, -340), new Vector2(0f, 1f), new Vector2(0f, 1f), 18);
            _briefingSalvage.color = Palette.TargetAccent;

            CreateButton(_briefingPanel.transform, "BriefRepairBtn", "REPAIR (-5 SALVAGE)", new Vector2(-130, -170), () =>
                GameLoopManager.Instance.RepairPlayerWithSalvage());
            CreateButton(_briefingPanel.transform, "BriefLaunchBtn", "LAUNCH SORTIE", new Vector2(140, -170), () =>
                GameLoopManager.Instance.LaunchFromBriefing());
        }

        private GameObject CreateButton(Transform parent, string name, string label, Vector2 pos, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = Palette.HullSecondary;
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(210, 60);

            var txt = CreateLabel(go.transform, "Text", Vector2.zero, Vector2.zero, Vector2.one, 20);
            txt.alignment = TextAlignmentOptions.Center;
            txt.rectTransform.offsetMin = txt.rectTransform.offsetMax = Vector2.zero;
            txt.text = label;
            return go;
        }
    }
}
