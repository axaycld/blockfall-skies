using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    public enum LoopState { Briefing, Playing, Won, Lost }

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
        public float Assist => .7f / (1f + .35f * Mathf.Min(Sequencer.Retries, 4));
        /// <summary>Heater batteries spent in Mission 1, mentioned again in Mission 2. -1 until Mission 1 is flown.</summary>
        public int CratesLost { get; set; } = -1;
        public MissionBase Mission => IsCampaignMode ? _missions[CurrentMissionNumber - 1] : null;

        private MissionBase[] _missions;
        private float _missileTimer = 14f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance == null) new GameObject("GameManager").AddComponent<GameLoopManager>();
        }

        private void Awake()
        {
            Instance = this;
            Time.timeScale = 1f;
            EnemyCraft.OnDestroyed += HandleDestroyed;
            foreach (var v in FindObjectsByType<UnityEngine.Rendering.Volume>()) v.enabled = false;     // Atmosphere supplies its own
            gameObject.AddComponent<Fx>();
            gameObject.AddComponent<Destruction>();
            gameObject.AddComponent<Sfx>();
            gameObject.AddComponent<Guns>();
            gameObject.AddComponent<DialogueSystem>();
            gameObject.AddComponent<CameraRig>();
            Sequencer = gameObject.AddComponent<MissionSequencer>();
            _missions = new MissionBase[] { gameObject.AddComponent<Mission1NightFreight>(), gameObject.AddComponent<Mission2HighwayRunway>(), gameObject.AddComponent<Mission3CandleRun>() };
            WorldBuilder.Build();
            gameObject.AddComponent<Atmosphere>(); gameObject.AddComponent<Clouds>();
            var go = new GameObject("Kite");
            PlayerPlane = go.AddComponent<Airframe>();
            Player = go.AddComponent<FlightController>();
            gameObject.AddComponent<GameHUD>();
        }

        private void Start() => ShowBriefing(1);

        private void OnDestroy()
        {
            EnemyCraft.OnDestroyed -= HandleDestroyed;
            Time.timeScale = 1f;
        }

        private void ClearField()
        {
            SetPaused(false);
            foreach (var m in _missions) m.Cleanup();
            Sequencer.StopMission();
            DialogueSystem.Instance.ClearAll();
            Missile.ClearAll(); Guns.Clear(); Fx.ClearAll();
            RadarDetectionPct = 0f;
            _missileTimer = 14f;
            EndSummaryText = "";
            Destruction.Restore();
        }

        public void ShowBriefing(int missionNum)
        {
            ClearField();
            CurrentMissionNumber = missionNum;
            State = LoopState.Briefing;
            Player.SetMissionPermissions(false, false);
            Player.ResetFlight(new Vector3(0f, 900f, -6000f), Quaternion.identity);
            Atmosphere.Instance.Set(missionNum switch { 1 => TimeOfDay.Dusk, 2 => TimeOfDay.Dawn, 3 => TimeOfDay.Night, _ => TimeOfDay.Day });

            switch (missionNum)
            {
                case 1:
                    BriefingTitle = "CHAPTER 1: NIGHT FREIGHT";
                    BriefingBody =
                        "THE WORLD: Valmora floats its power grid on the Lattice. Twelve years ago Dr. Vale built it to stop another Great Freeze. After Valmora tripled export prices, the neighbouring Korrin Directorate amassed ships on the northern border.\n\n" +
                        "YOUR JOB: You are Kite, a civilian cargo pilot hauling thermal batteries to District Four. Follow the five gates home. Noor, the kid from your building, is waiting on the roof.\n\n" +
                        "AIRCRAFT: C-130 Freighter (no guns, flares only, ten heater batteries in the hold).";
                    break;
                case 2:
                    BriefingTitle = "CHAPTER 2: HIGHWAY RUNWAY";
                    BriefingBody =
                        "SITUATION: Korrin seized the Lattice overnight. All 41 alert fighters of Valkyrie Wing vanished south before the strike. Only Patchwork Squadron remains, flying rebuilt wrecks off Highway Nine.\n\n" +
                        "YOUR JOB: Mechanics bolted salvaged fighter wings onto your cargo nose, leaving the humming 04-17 drone core sealed inside. Hold Highway Nine and protect Anvil's fuel truck across four waves.\n\n" +
                        "FAILURE CONDITION: Highway Runway destroyed (5 hits), or the fuel truck is lost.";
                    break;
                case 3:
                    BriefingTitle = "CHAPTER 3: CANDLE RUN";
                    BriefingBody =
                        "SITUATION: St. Orsa's Hospital on the northern ridge has twenty minutes of reserve battery left. Four fuel trucks are rolling up the blacked-out coastal road.\n\n" +
                        "YOUR JOB: Light the dark mountain hairpins with flares, clear Korrin ambushers and bridge drones, and break the Heavy Gunship blockade.\n\n" +
                        "FAILURE CONDITION: Fewer than 2 of 4 fuel trucks reach St. Orsa's.";
                    break;
                default:
                    BriefingTitle = "FREE SKIRMISH";
                    BriefingBody = "Clear daylight over Valmora Bay. Shoot down three drones and two Lattice rebuilders. Break a rebuilder's armour, then destroy its exposed core before the plates return.";
                    break;
            }
        }

        public void LaunchFromBriefing() => StartMission(CurrentMissionNumber);
        public void RestartMission() => StartMission(CurrentMissionNumber);
        public void NextChapter() => ShowBriefing(CurrentMissionNumber is 1 or 2 ? CurrentMissionNumber + 1 : 0);
        public void ResetCampaignFromBeginning() { SalvageBlocks = 0; HullBonus = 0f; CratesLost = -1; ShowBriefing(1); }

        public void StartMission(int number)
        {
            ClearField();
            CurrentMissionNumber = number;
            State = LoopState.Playing;
            MissionTimer = 0f;
            Sequencer.Retries = 0;
            if (IsCampaignMode) Mission.Begin(Sequencer); else StartSkirmish();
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
            State = LoopState.Playing; EndSummaryText = ""; _missileTimer = 14f; Sequencer.Retries++;
            Player.SetCargoHandling(CurrentMissionNumber == 1);
            if (CurrentMissionNumber == 1) PlayerPlane.BuildFreighter(); else PlayerPlane.BuildFighter();
            Mission.Restore(Sequencer.Checkpoint);
        }

        public string ComputeMissionRank()
        {
            float hull = PlayerPlane.IntegrityRatio; int r = Sequencer.Retries;
            return r == 0 && hull >= .7f ? "S" : r <= 1 && hull >= .4f ? "A" : r <= 2 ? "B" : "C";
        }

        public void CompleteCampaignMission(string summary) { State = LoopState.Won; EndSummaryText = summary; }
        public void FailCampaignMission(string summary) { State = LoopState.Lost; EndSummaryText = summary; }
        public void TriggerCheckpointToast() => CheckpointToastTimer = 2.6f;
        public void Shake(float k) => CameraRig.Instance.Shake(k);
        public void NotifyHit(bool kill) { if (kill) { LastKillTime = Time.time; Sfx.Ui(Sfx.Clip.Kill, .6f); } else LastHitTime = Time.time; }

        public void SetPaused(bool on)
        {
            IsPaused = on && State == LoopState.Playing;
            Time.timeScale = IsPaused ? 0f : 1f;
            AudioListener.pause = IsPaused;
        }

        /// <summary>Spends 15 salvage on 15% more hull for every later sortie, up to 45%.</summary>
        public void ReinforceHull()
        {
            if (SalvageBlocks < 15 || HullBonus >= .44f) return;
            SalvageBlocks -= 15; HullBonus += .15f; Sfx.Ui(Sfx.Clip.Kill, .5f);
        }

        private void HandleDestroyed(EnemyCraft target, int salvage)
        {
            SalvageBlocks += salvage;
            if (Player.CurrentTarget == target) Player.CycleTarget(Targets);
            if (IsCampaignMode || State != LoopState.Playing) return;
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
            State = LoopState.Lost; EndSummaryText = "AIRCRAFT LOST";
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Kite's down! Rescue boats, move!", 4f);
        }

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
            _missileTimer = Random.Range(13f, 20f);
            Missile.FireAtPlayer(best.transform.position - best.transform.up * 3f, (p - best.transform.position).normalized, best.Velocity.magnitude);
            DialogueSystem.Instance.Say(SpeakerId.Anvil, $"Missile inbound! Flares ({Player.Hint("Flare")}) or break hard!", 2.6f);
        }
    }
}
