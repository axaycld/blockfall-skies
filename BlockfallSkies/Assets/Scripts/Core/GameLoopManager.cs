using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    public enum LoopState { Briefing, Playing, Won, Lost, Choosing }

    /// <summary>Owns game state: briefing, the active mission or skirmish, enemy missile pressure, retries and results.</summary>
    public class GameLoopManager : MonoBehaviour
    {
        public static GameLoopManager Instance { get; private set; }
        public FlightController Player { get; private set; }
        public Airframe PlayerPlane { get; private set; }
        public List<EnemyCraft> Targets { get; } = new();
        public LoopState State { get; private set; } = LoopState.Briefing;
        public int SalvageBlocks { get; private set; }
        public float HullBonus { get; private set; }
        public string EndSummaryText { get; private set; } = "";
        public string BriefingTitle { get; private set; } = "";
        public string BriefingBody { get; private set; } = "";
        public float CheckpointToastTimer { get; private set; }
        public string ToastText { get; private set; } = "";
        public SalvageRun Run { get; private set; }
        public bool IsRun => CurrentMissionNumber == SalvageRun.Mode;
        public float RadarDetectionPct { get; set; }
        public int CurrentMissionNumber { get; private set; } = 1;
        public bool IsCampaignMode => CurrentMissionNumber > 0;
        public MissionSequencer Sequencer { get; private set; }
        public float MissionTimer { get; set; }
        public float LastHitTime { get; private set; } = -9f;
        public float LastKillTime { get; private set; } = -9f;
        public bool IsPaused { get; private set; }
        public bool InCutscene => IsCampaignMode && State == LoopState.Playing && Sequencer.IsRunning && Sequencer.CurrentMode == MissionMode.Cutscene;
        public bool CombatActive => State == LoopState.Playing && Player.WeaponsAllowed && Player.ControlAllowed;
        /// <summary>Share of incoming damage that lands. Falls with every retry, so nobody gets stuck.</summary>
        public float Assist => Options.DamageTaken * (IsRun ? .6f * (1f + .1f * SalvageRun.Threat) * Loadout.DamageTaken : .7f / (1f + .35f * Mathf.Min(Sequencer.Retries, 4)));
        /// <summary>Heater batteries spent in Mission 1, mentioned again in Mission 2. -1 until Mission 1 is flown.</summary>
        public int CratesLost { get; set; } = -1;
        public MissionBase Mission => IsCampaignMode ? _missions[CurrentMissionNumber - 1] : null;

        private MissionBase[] _missions;
        private float _missileTimer = 14f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance == null) StudioIntro.Begin(() => new GameObject("GameManager").AddComponent<GameLoopManager>());
        }

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            EnemyCraft.OnDestroyed += HandleDestroyed;
            foreach (var v in FindObjectsByType<UnityEngine.Rendering.Volume>()) v.enabled = false;     // Atmosphere supplies its own
            gameObject.AddComponent<Fx>();
            gameObject.AddComponent<Destruction>();
            gameObject.AddComponent<Sfx>(); gameObject.AddComponent<Score>();
            SalvageBlocks = Story.Number("salvage", 0); HullBonus = Story.Number("hull", 0) * .15f; CratesLost = Story.Number("crates", -1);
            gameObject.AddComponent<Guns>();
            gameObject.AddComponent<DialogueSystem>();
            gameObject.AddComponent<CameraRig>();
            Sequencer = gameObject.AddComponent<MissionSequencer>(); Run = gameObject.AddComponent<SalvageRun>();
            gameObject.AddComponent<AirFeel>(); gameObject.AddComponent<Rumble>(); _missions = new MissionBase[] { gameObject.AddComponent<Mission1NightFreight>(), gameObject.AddComponent<Mission2HighwayRunway>(), gameObject.AddComponent<Mission3CandleRun>(),
                gameObject.AddComponent<Mission4ItGrewBack>(), gameObject.AddComponent<Mission5CanyonSignal>(), gameObject.AddComponent<Mission6Glasswing>(), gameObject.AddComponent<Mission7FriendlyVoices>(),
                gameObject.AddComponent<Mission8TheDefector>(), gameObject.AddComponent<Mission9EveryWing>(), gameObject.AddComponent<Mission10HollowSun>() };
            WorldBuilder.Build();
            gameObject.AddComponent<Atmosphere>(); gameObject.AddComponent<Clouds>();
            var go = new GameObject("Kite");
            PlayerPlane = go.AddComponent<Airframe>();
            Player = go.AddComponent<FlightController>();
            gameObject.AddComponent<GameHUD>(); GraphicsLevel.Apply();
        }

        private void Start() => ShowTitle();

        /// <summary>Main menu, with the fighter hanging over the bay at dawn.</summary>
        public void ShowTitle() { ShowBriefing(Story.Next); Player.SetCargoHandling(false); PlayerPlane.BuildFighter(); Atmosphere.Instance.Set(TimeOfDay.Dawn); GameMenu.Home = MenuPage.Title; }

        private void OnDestroy()
        {
            EnemyCraft.OnDestroyed -= HandleDestroyed;
            Time.timeScale = 1f;
        }

        private void ClearField()
        {
            SetPaused(false); Run.Stop();
            foreach (var m in _missions) m.Cleanup();
            Sequencer.StopMission();
            DialogueSystem.Instance.ClearAll();
            Missile.ClearAll(); Guns.Clear(); Fx.ClearAll();
            RadarDetectionPct = 0f;
            _missileTimer = 14f;
            EndSummaryText = "";
            Destruction.Restore(); Score.Auto(); EnemyCraft.Ceiling = 1100f; Player.MissilesJammed = false; PlayerPlane.Guarded = false; foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetPower(1f); WorldBuilder.PutOut(0f);
        }

        public void ShowBriefing(int missionNum)
        {
            ClearField();
            CurrentMissionNumber = missionNum;
            State = LoopState.Briefing;
            Player.SetMissionPermissions(false, false);
            Player.ResetFlight(new Vector3(0f, 900f, -6000f), Quaternion.identity);
            Atmosphere.Instance.Set(missionNum switch { 1 or 6 or 9 => TimeOfDay.Dusk, 2 or 5 or 8 => TimeOfDay.Dawn, 3 or 7 or 10 => TimeOfDay.Night, _ => TimeOfDay.Day });

            (BriefingTitle, BriefingBody) = Briefing(missionNum); GameMenu.Home = MenuPage.Brief;
        }

        private static (string, string) Briefing(int n) => n switch
        {
            1 => ("CHAPTER 1: NIGHT FREIGHT", "Valmora floats its power on the Lattice, a ring of platforms that beam heat and light to every home. Across the border, Korrin's towns have gone two winters without either.\n\nYou are Kite. You fly cargo, you never talk on the radio, and tonight you have ten heater batteries for the flats in District Four. One of them is for Noor, the girl who waits on your roof every night until your plane comes home.\n\nFREIGHTER. No guns. Flares, and whatever is in the hold."),
            2 => ("CHAPTER 2: HIGHWAY RUNWAY", "Korrin took the Lattice in one night. All forty-one pilots of Valkyrie Wing were sent south two hours before it happened. Nobody will say who signed the order.\n\nWhat is left is a motorway, a fuel truck, and Patchwork Squadron. They have bolted fighter wings to your cargo cockpit. Anvil thinks it is a joke. Prove him wrong.\n\nYou lose if the runway takes five hits or the fuel truck is destroyed."),
            3 => ("CHAPTER 3: CANDLE RUN", "St. Orsa's Hospital has twenty minutes of battery left and a ward full of children. Four fuel trucks are driving up a cliff road in the dark.\n\nFly ahead of them. Drop flares so they can see the bends. Clear everything waiting in the hills.\n\nYou lose if fewer than two trucks survive."),
            4 => ("CHAPTER 4: IT GREW BACK", "The thing that rose behind the hospital is parked over the bay, and four thousand people live in its shadow.\n\nTake it apart: escorts, guns, engines. Then find out what it does when it dies.\n\nThere are people inside it. Remember that. Others will."),
            5 => ("CHAPTER 5: CANYON SIGNAL", "The drone core in your wing keeps repeating four digits: zero four, one seven. Pip has worked out that it is an address.\n\nFly alone, below 150 metres, up the northern canyon to an old relay tower. Stay close and listen to what someone left there.\n\nGetting in is the easy part."),
            6 => ("CHAPTER 6: GLASSWING", "Everyone has heard the tape. Marshal Sefa Drenn, the best pilot Korrin has, wants to talk about it. In the air. Alone. With you.\n\nThere is a storm over the bay.\n\nAnvil has lit the lamp."),
            7 => ("CHAPTER 7: FRIENDLY VOICES", "Contacts from the south, squawking Valmoran codes. After nineteen days, Valkyrie Wing is coming home.\n\nCommander Varga has asked you to go up and bring them in. She said please."),
            8 => ("CHAPTER 8: THE DEFECTOR", "The Lattice has run out of Valmoran aircraft to eat, so it has started on Korrin's. Marshal Drenn is calling for help on every channel she has.\n\nShe has the man who built it aboard an old freighter, and she cannot protect him alone."),
            9 => ("CHAPTER 9: EVERY WING", "Three shields guard the way to the core. Every pilot who can still fly is going, theirs and ours, in whatever paint was left.\n\nYou will not be able to be everywhere at once.\n\nVarga has made a promise."),
            10 => ("CHAPTER 10: HOLLOW SUN", "Four locks. Four numbers. One old machine that only ever wanted to put things back.\n\nWhen it stops, every light in two countries goes out for good. Noor says not to worry about that.\n\nCome home."),
            SalvageRun.Mode => ("SALVAGE RUN", SalvageRun.Briefing()),
            _ => ("FREE SKIRMISH", "Clear daylight over Valmora Bay. Shoot down three drones and two Lattice rebuilders. Break a rebuilder's armour, then destroy its exposed core before the plates return.")
        };

        public void LaunchFromBriefing() => StartMission(CurrentMissionNumber);
        public void RestartMission() => StartMission(CurrentMissionNumber);
        public void NextChapter() { if (IsRun) ShowBriefing(SalvageRun.Mode); else if (CurrentMissionNumber is >= 1 and < Story.Chapters) ShowBriefing(CurrentMissionNumber + 1); else ShowTitle(); }
        public void ResetCampaignFromBeginning() { Story.Clear(); SalvageBlocks = 0; HullBonus = 0f; CratesLost = -1; ShowBriefing(1); }

        /// <summary>Counts every start and every retry, so the HUD can announce the first task again.</summary>
        public int Attempt { get; private set; }
        public void StartMission(int number)
        {
            Attempt++;
            ClearField();
            CurrentMissionNumber = number;
            State = LoopState.Playing;
            MissionTimer = 0f;
            Sequencer.Retries = 0;
            if (IsCampaignMode) Mission.Begin(Sequencer); else if (IsRun) Run.Begin(); else StartSkirmish();
        }

        private void StartSkirmish()
        {
            foreach (var c in WorldBuilder.Citadels) c.GetComponent<Citadel>().SetAlert(0f);
            Atmosphere.Instance.Set(TimeOfDay.Day);
            Player.SetCargoHandling(false);
            PlayerPlane.BuildFighter();
            Player.SetMissionPermissions(true, true);
            Player.ResetFlight(new Vector3(-300f, 420f, -900f), Quaternion.Euler(0f, 8f, 0f));
            CameraRig.Instance.Chase();
            foreach (var (x, y, z, i) in new[] { (-500f, 420f, 1500f, 0), (300f, 470f, 1900f, 1), (900f, 520f, 1300f, 2), (-900f, 500f, 2500f, 3), (600f, 560f, 2700f, 4) })
                Targets.Add(EnemyCraft.Spawn(i < 3 ? CraftKind.Drone : CraftKind.Rebuilder, i < 3 ? $"DRONE {i + 1}" : $"REBUILDER {i - 2}", new Vector3(x, y, z), i < 3 ? 34f : 50f));
            Player.CycleTarget(Targets);
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Clear the five contacts. Watch the rebuilders.", 4.5f);
        }

        public void RetryFromCheckpoint()
        {
            if (!IsCampaignMode || !Sequencer.Checkpoint.Valid) { RestartMission(); return; }
            SetPaused(false);
            Missile.ClearAll(); Guns.Clear(); Fx.ClearAll(); DialogueSystem.Instance.ClearAll();
            State = LoopState.Playing; EndSummaryText = ""; _missileTimer = 14f; Sequencer.Retries++; Attempt++;
            Player.SetCargoHandling(CurrentMissionNumber == 1);
            if (CurrentMissionNumber == 1) PlayerPlane.BuildFreighter(); else PlayerPlane.BuildFighter();
            Mission.Restore(Sequencer.Checkpoint);
        }

        public string ComputeMissionRank()
        {
            float hull = PlayerPlane.IntegrityRatio; int r = Sequencer.Retries;
            return r == 0 && hull >= .7f ? "S" : r <= 1 && hull >= .4f ? "A" : r <= 2 ? "B" : "C";
        }

        public void CompleteCampaignMission(string summary) { State = LoopState.Won; EndSummaryText = summary; Story.Finish(CurrentMissionNumber); SaveProgress(); }
        /// <summary>Marks the last chapter done while the outro still plays.</summary>
        public void FinishStory() { Story.Finish(Story.Chapters); SaveProgress(); }
        private void SaveProgress() { Story.SetNumber("salvage", SalvageBlocks); Story.SetNumber("hull", Mathf.RoundToInt(HullBonus / .15f)); Story.SetNumber("crates", CratesLost); }
        public void FailCampaignMission(string summary) { State = LoopState.Lost; EndSummaryText = summary; }
        public void EndRun(bool won, string summary) { State = won ? LoopState.Won : LoopState.Lost; EndSummaryText = summary; SaveProgress(); }
        public void SetChoosing(bool on) => State = on ? LoopState.Choosing : LoopState.Playing;
        public void TriggerCheckpointToast() => Toast("CHECKPOINT REACHED");
        public void Toast(string text) { ToastText = text; CheckpointToastTimer = 2.6f; }
        public void Shake(float k) => CameraRig.Instance.Shake(k);
        public void NotifyHit(bool kill) { if (kill) { LastKillTime = Time.time; Sfx.Ui(Sfx.Clip.Kill, .4f); Rumble.Pulse(.45f, .3f, .22f); } else LastHitTime = Time.time; }

        public void SetPaused(bool on)
        {
            if (on && Outro.Showing) return;
            IsPaused = on && State == LoopState.Playing;
            Time.timeScale = IsPaused ? 0f : 1f;
            AudioListener.pause = IsPaused;
        }

        /// <summary>Spends 15 salvage on 15% more hull for every later sortie, up to 45%.</summary>
        public void ReinforceHull()
        {
            if (SalvageBlocks < 15 || HullBonus >= .44f) return;
            SalvageBlocks -= 15; HullBonus += .15f; SaveProgress(); Sfx.Ui(Sfx.Clip.Assemble, .5f, .8f);
        }

        private void HandleDestroyed(EnemyCraft target, int salvage)
        {
            SalvageBlocks += salvage;
            if (Player.CurrentTarget == target) Player.CycleTarget(Targets);
            if (IsCampaignMode || IsRun || State != LoopState.Playing) return;
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip, target.Rebuilds ? "Core hit! Rebuilder is down for good." : "Splash one! Keep moving, Kite.", 3.5f);
            if (Targets.Exists(t => t != null && t.IsAlive)) return;
            CompleteCampaignMission("SKIRMISH CLEAR");
            DialogueSystem.Instance.Enqueue(SpeakerId.Varga, "Sky's clear. Bring that patchwork bird home.", 4f);
        }

        private void Update()
        {
            if (CheckpointToastTimer > 0f) CheckpointToastTimer -= Time.deltaTime;
            Sfx.Alarm(State == LoopState.Playing && !IsPaused && Player.ControlAllowed && Missile.Inbound.Count > 0);
            if (State != LoopState.Playing) return;
            MissionTimer += Time.deltaTime;
            if (CombatActive) LaunchMissiles();
            if (!PlayerPlane.IsDestroyed) return;
            if (IsRun) Run.Finish(false); else { State = LoopState.Lost; EndSummaryText = Player.CrashedInto != null ? $"AIRCRAFT LOST\nYou flew into {Player.CrashedInto}." : "AIRCRAFT LOST"; }
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Kite's down! Rescue boats, move!", 4f);
        }

        /// <summary>The player stayed outside the map for too long.</summary>
        public void LeftArea() { if (State != LoopState.Playing) return; if (IsRun) Run.Finish(false); else State = LoopState.Lost; EndSummaryText = "OUT OF AREA\nYou left Valmora Bay for more than 30 seconds."; DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "We've lost Kite's signal.", 3f); }

        /// <summary>Paces enemy missiles: one launch at a time, only from a craft that is in range and roughly facing the player.</summary>
        private void LaunchMissiles()
        {
            _missileTimer -= Time.deltaTime;
            if (_missileTimer > 0f || Missile.Inbound.Count > 0) return;
            Vector3 p = Player.transform.position; EnemyCraft best = null; float score = float.MaxValue;
            foreach (var t in Targets)
            {
                if (t == null || !t.CanLaunch) continue;
                Vector3 d = p - t.transform.position; float dist = d.magnitude;
                if (dist < 650f || dist > 3000f || Vector3.Angle(t.transform.forward, d) > 55f) continue;
                if (dist < score) { score = dist; best = t; }
            }
            if (best == null) { _missileTimer = .5f; return; }
            _missileTimer = Random.Range(13f, 20f) * Loadout.MissileGap * Options.MissileGap;
            Missile.FireAtPlayer(best.transform.position - best.transform.up * 3f, (p - best.transform.position).normalized, best.Velocity.magnitude);
            DialogueSystem.Instance.Say(SpeakerId.Anvil, $"Missile inbound! Flares ({Player.Hint("Flare")}){(Player.IsHeavy ? "" : $" or high-G turn ({Player.Hint("HighG")})")}!", 2.6f);
        }
    }
}
