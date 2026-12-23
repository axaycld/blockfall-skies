using System.Collections.Generic;
using UnityEngine;

namespace BlockfallSkies
{
    public enum LoopState { Briefing, Playing, Won, Lost }

    /// <summary>
    /// Stage 1 playable loop with stylized voxel ocean, floating Lattice sky platforms + energy beams,
    /// and volumetric-style voxel cloud clusters for speed/altitude sensation.
    /// </summary>
    public class GameLoopManager : MonoBehaviour
    {
        public static GameLoopManager Instance { get; private set; }

        public FlightController Player { get; private set; }
        public VoxelPlane PlayerPlane { get; private set; }
        public List<VoxelTarget> Targets { get; } = new();
        public LoopState State { get; private set; } = LoopState.Playing;
        public int SalvageBlocks { get; private set; }
        public int TargetsRemaining { get; private set; }
        public string RadioLine { get; private set; } = "Varga: Clear the five contacts. Watch the rebuilders.";
        public string EndSummaryText { get; private set; } = "";
        public string BriefingTitle { get; private set; } = "";
        public string BriefingBody { get; private set; } = "";
        public float CheckpointToastTimer { get; private set; }
        public float RadarDetectionPct { get; set; }
        public bool IsCampaignMode { get; private set; } = true;
        public int CurrentMissionNumber { get; private set; } = 1;
        public MissionSequencer Sequencer { get; private set; }
        public float MissionTimer { get; set; }

        private Mission1NightFreight _mission1;
        private Mission2HighwayRunway _mission2;
        private Mission3CandleRun _mission3;
        private float _lockCountdown = 14f;
        private float _lockImpactTimer = 0f;
        private Transform _camTf;
        private Transform _cutscenePillarFocus;
        private Transform _cutsceneDroneFocus;
        private Transform _cutsceneVesselFocus;
        private Transform _cutFollowTarget;
        private Transform _cutLookTarget;
        private Vector3 _cutFollowOffset;
        private Vector3? _customCutPos;
        private Vector3? _customCutLook;
        private Vector3 _cutStartPos;
        private Quaternion _cutStartRot;
        private float _cutsceneBlend;
        private bool _introOverviewCamera;

        public void SetCutsceneFollowTarget(Transform followTarget, Vector3 localOffset, Transform lookTarget = null)
        {
            _cutFollowTarget = followTarget;
            _cutFollowOffset = localOffset;
            _cutLookTarget = lookTarget;
        }

        public void SetCustomCutsceneCamera(Vector3? pos, Vector3? look)
        {
            if (pos.HasValue && (!_customCutPos.HasValue || Vector3.Distance(_customCutPos.Value, pos.Value) > 0.1f))
            {
                if (_camTf != null) { _cutStartPos = _camTf.position; _cutStartRot = _camTf.rotation; }
                _cutsceneBlend = 0f;
            }
            _customCutPos = pos;
            _customCutLook = look;
        }

        public void SetCutscenePillarFocus(Transform pillar)
        {
            if (pillar != null && _camTf != null) { _cutStartPos = _camTf.position; _cutStartRot = _camTf.rotation; }
            _cutscenePillarFocus = pillar;
            _cutsceneBlend = 0f;
        }

        public void SetCutsceneDroneFocus(Transform drone)
        {
            if (drone != null && _camTf != null) { _cutStartPos = _camTf.position; _cutStartRot = _camTf.rotation; }
            _cutsceneDroneFocus = drone;
            _cutsceneBlend = 0f;
        }

        public void SetCutsceneVesselFocus(Transform vessel)
        {
            if (vessel != null && _camTf != null) { _cutStartPos = _camTf.position; _cutStartRot = _camTf.rotation; }
            _cutsceneVesselFocus = vessel;
            _cutsceneBlend = 0f;
        }

        public void SetIntroOverviewCamera(bool active) => _introOverviewCamera = active;
        public Mission1NightFreight Mission1 => _mission1;
        public Mission2HighwayRunway Mission2 => _mission2;
        public Mission3CandleRun Mission3 => _mission3;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (Instance != null) return;
            var gmGo = GameObject.Find("GameManager") ?? new GameObject("GameManager");
            if (gmGo.GetComponent<GameLoopManager>() == null) gmGo.AddComponent<GameLoopManager>();
            if (gmGo.GetComponent<GameHUD>() == null) gmGo.AddComponent<GameHUD>();
        }

        private void Awake()
        {
            Instance = this;
            VoxelTarget.OnTargetDestroyed += HandleTargetDestroyed;
            if (GetComponent<DialogueSystem>() == null) gameObject.AddComponent<DialogueSystem>();
            Sequencer = GetComponent<MissionSequencer>() ?? gameObject.AddComponent<MissionSequencer>();
            _mission1 = GetComponent<Mission1NightFreight>() ?? gameObject.AddComponent<Mission1NightFreight>();
            _mission2 = GetComponent<Mission2HighwayRunway>() ?? gameObject.AddComponent<Mission2HighwayRunway>();
            _mission3 = GetComponent<Mission3CandleRun>() ?? gameObject.AddComponent<Mission3CandleRun>();
            if (GetComponent<WarAtmosphere>() == null) gameObject.AddComponent<WarAtmosphere>();
        }

        private void OnDestroy()
        {
            VoxelTarget.OnTargetDestroyed -= HandleTargetDestroyed;
        }

        private void Start()
        {
            SetupEnvironment();
            SpawnPlayer();
            ShowBriefing(1);
        }

        public void ShowBriefing(int missionNum)
        {
            IsCampaignMode = missionNum > 0;
            CurrentMissionNumber = missionNum;
            RadioLine = "";
            _mission1.Cleanup();
            _mission2.Cleanup();
            _mission3.Cleanup();
            _cutFollowTarget = null;
            Sequencer.StopMission();
            DialogueSystem.Instance.ClearAll();
            RadarDetectionPct = 0f;
            State = LoopState.Briefing;
            Player.SetMissionPermissions(false, false);

            switch (missionNum)
            {
                case 1:
                    BriefingTitle = "CHAPTER 1: NIGHT FREIGHT";
                    BriefingBody =
                        "THE WORLD: Valmora floats its power grid on the Lattice. Twelve years ago Dr. Vale built it to stop another Great Freeze. After Valmora tripled export prices, the neighbouring Korrin Directorate amassed ships on the northern border.\n\n" +
                        "YOUR JOB: You are Kite, a civilian cargo pilot hauling thermal batteries to District Four. Follow the six-ring approach corridor and stay clear of border noise.\n\n" +
                        "AIRCRAFT: C-130 Freighter (Unarmed, Flares Only).";
                    break;
                case 2:
                    BriefingTitle = "CHAPTER 2: HIGHWAY RUNWAY";
                    BriefingBody =
                        "SITUATION: Korrin seized the Lattice overnight. All 41 alert fighters of Valkyrie Wing vanished south before the strike. Only Patchwork Squadron remains, flying rebuilt wrecks off Highway Nine.\n\n" +
                        "YOUR JOB: Mechanics bolted salvaged fighter wings onto your cargo nose, leaving the humming 04-17 drone core sealed inside. Hold Highway Nine and protect Anvil's fuel truck across four waves.\n\n" +
                        "FAILURE CONDITION: Highway Runway destroyed (5 Hits).";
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
                    BriefingBody = "Clear 3 conventional drones and 2 Lattice Rebuilder frigates. Destroy exposed cores before reconstruction completes.";
                    break;
            }
        }

        public void LaunchFromBriefing()
        {
            if (CurrentMissionNumber == 1) StartMission1();
            else if (CurrentMissionNumber == 2) StartMission2();
            else if (CurrentMissionNumber == 3) StartMission3();
            else StartSkirmish();
        }

        public void TriggerCheckpointToast() => CheckpointToastTimer = 2.6f;

        public void RetryFromCheckpoint()
        {
            if (!Sequencer.Checkpoint.Valid)
            {
                RestartMission();
                return;
            }
            State = LoopState.Playing;
            Sequencer.Retries++;
            RadarDetectionPct = 0f;
            if (PlayerPlane.IntegrityRatio < 0.6f) PlayerPlane.RepairMissingWithSalvage(Palette.PatchMismatched, 14);
            if (CurrentMissionNumber == 1) _mission1.RestoreCheckpoint(Sequencer.Checkpoint);
            else if (CurrentMissionNumber == 2) _mission2.RestoreCheckpoint(Sequencer.Checkpoint);
            else if (CurrentMissionNumber == 3) _mission3.RestoreCheckpoint(Sequencer.Checkpoint);
        }

        public string ComputeMissionRank()
        {
            int r = Sequencer != null ? Sequencer.Retries : 0;
            float hull = PlayerPlane != null ? PlayerPlane.IntegrityRatio : 1f;
            if (r == 0 && hull >= 0.75f) return "S";
            if (r <= 1 && hull >= 0.50f) return "A";
            if (r <= 2) return "B";
            return "C";
        }

        public void StartMission1()
        {
            IsCampaignMode = true;
            CurrentMissionNumber = 1;
            State = LoopState.Playing;
            MissionTimer = 0f;
            EndSummaryText = "";
            _mission2.Cleanup();
            _mission3.Cleanup();
            foreach (var t in Targets) if (t != null) Destroy(t.gameObject);
            Targets.Clear();
            TargetsRemaining = 0;
            _mission1.Begin(Sequencer);
        }

        public void StartMission2()
        {
            IsCampaignMode = true;
            CurrentMissionNumber = 2;
            State = LoopState.Playing;
            MissionTimer = 0f;
            EndSummaryText = "";
            _mission1.Cleanup();
            _mission3.Cleanup();
            foreach (var t in Targets) if (t != null) Destroy(t.gameObject);
            Targets.Clear();
            TargetsRemaining = 0;
            _mission2.Begin(Sequencer);
        }

        public void StartMission3()
        {
            IsCampaignMode = true;
            CurrentMissionNumber = 3;
            State = LoopState.Playing;
            MissionTimer = 0f;
            EndSummaryText = "";
            _mission1.Cleanup();
            _mission2.Cleanup();
            foreach (var t in Targets) if (t != null) Destroy(t.gameObject);
            Targets.Clear();
            TargetsRemaining = 0;
            _mission3.Begin(Sequencer);
        }

        public void StartSkirmish()
        {
            IsCampaignMode = false;
            CurrentMissionNumber = 0;
            _mission1.Cleanup();
            _mission2.Cleanup();
            _mission3.Cleanup();
            Sequencer.StopMission();
            State = LoopState.Playing;
            MissionTimer = 0f;
            EndSummaryText = "";
            _lockCountdown = 14f;
            Player.SetCargoHandling(false);
            Player.SetMissionPermissions(true, true);
            PlayerPlane.BuildPatchworkFighter();
            Player.ResetFlight(new Vector3(0f, 75f, -140f), Quaternion.identity);
            SpawnTargets();
            DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Clear the five contacts. Watch the rebuilders.", 4.5f);
        }

        public void CompleteCampaignMission(string summary)
        {
            State = LoopState.Won;
            EndSummaryText = summary;
        }

        public void FailCampaignMission(string summary)
        {
            State = LoopState.Lost;
            EndSummaryText = summary;
        }

        private void SetupEnvironment()
        {
            // Deep starry night sky & subtle horizon fog matching reference
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Palette.SkyHorizon;
            RenderSettings.fogDensity = 0.0011f;

            // Stylized Voxel Ocean
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "VoxelOcean";
            sea.transform.position = Vector3.zero;
            sea.transform.localScale = new Vector3(450f, 1f, 450f);
            Destroy(sea.GetComponent<Collider>());
            Shader oceanShader = Shader.Find("BlockfallSkies/VoxelOcean");
            if (oceanShader != null)
            {
                sea.GetComponent<MeshRenderer>().sharedMaterial = new Material(oceanShader);
            }
            else
            {
                Shader lit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                sea.GetComponent<MeshRenderer>().sharedMaterial = new Material(lit) { color = Palette.SeaBase };
            }

            Shader flatShader = Shader.Find("BlockfallSkies/VoxelFlatAO")
                ?? Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard");

            var platformMat = new Material(flatShader);
            platformMat.SetColor("_BaseColor", Palette.HullSecondary);
            var beamMat = new Material(flatShader);
            beamMat.SetColor("_BaseColor", Palette.EngineGlow);
            beamMat.SetColor("_EmissionColor", Palette.EngineGlow * 2.4f);
            var beaconMat = new Material(flatShader);
            beaconMat.SetColor("_BaseColor", Palette.LatticeCore);
            beaconMat.SetColor("_EmissionColor", Palette.LatticeCore * 2.5f);
            var starMat = new Material(flatShader);
            starMat.SetColor("_BaseColor", Palette.HudText);
            starMat.SetColor("_EmissionColor", Palette.HudText * 1.5f);
            var runwayMat = new Material(flatShader);
            runwayMat.SetColor("_BaseColor", Palette.HudPanel);
            var lampMat = new Material(flatShader);
            lampMat.SetColor("_BaseColor", Palette.TargetAccent);
            lampMat.SetColor("_EmissionColor", Palette.TargetAccent * 1.5f);
            var cityMat = new Material(flatShader);
            cityMat.SetColor("_BaseColor", Palette.HullSecondary);

            // Starry night sky voxels
            for (int s = 0; s < 90; s++)
            {
                Vector3 sp = Random.onUnitSphere * 950f;
                if (sp.y < 140f) sp.y = Mathf.Abs(sp.y) + 160f;
                var star = GameObject.CreatePrimitive(PrimitiveType.Cube);
                star.transform.position = sp;
                star.transform.localScale = Vector3.one * Random.Range(1.5f, 3.0f);
                Destroy(star.GetComponent<Collider>());
                star.GetComponent<MeshRenderer>().sharedMaterial = starMat;
            }

            // Massive Stepped Floating Lattice Sky Citadels + Wide Cyan Energy Beams
            for (int i = 0; i < 6; i++)
            {
                float ang = (i / 6f) * Mathf.PI * 2f;
                Vector3 basePos = new Vector3(Mathf.Cos(ang) * 320f, 185f + (i % 2) * 30f, Mathf.Sin(ang) * 320f);

                var plat = new GameObject($"LatticePlatform_{i}");
                plat.transform.position = basePos;

                // Lower stepped tier (5x5 uniform 14m cubes) + upper tier (3x3)
                for (int gx = -2; gx <= 2; gx++)
                for (int gz = -2; gz <= 2; gz++)
                {
                    if (Mathf.Abs(gx) == 2 && Mathf.Abs(gz) == 2) continue;
                    var cell = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    cell.transform.SetParent(plat.transform, false);
                    cell.transform.localPosition = new Vector3(gx * 14f, 0f, gz * 14f);
                    cell.transform.localScale = Vector3.one * 14f;
                    Destroy(cell.GetComponent<Collider>());
                    cell.GetComponent<MeshRenderer>().sharedMaterial = platformMat;
                }
                for (int gx = -1; gx <= 1; gx++)
                for (int gz = -1; gz <= 1; gz++)
                {
                    var upper = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    upper.transform.SetParent(plat.transform, false);
                    upper.transform.localPosition = new Vector3(gx * 14f, 14f, gz * 14f);
                    upper.transform.localScale = Vector3.one * 14f;
                    Destroy(upper.GetComponent<Collider>());
                    upper.GetComponent<MeshRenderer>().sharedMaterial = platformMat;
                }

                // Central spire + red aviation beacon
                for (int gy = 2; gy <= 3; gy++)
                {
                    var spire = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    spire.transform.SetParent(plat.transform, false);
                    spire.transform.localPosition = new Vector3(0f, gy * 14f, 0f);
                    spire.transform.localScale = Vector3.one * (gy == 3 ? 6f : 14f);
                    Destroy(spire.GetComponent<Collider>());
                    spire.GetComponent<MeshRenderer>().sharedMaterial = gy == 3 ? beaconMat : platformMat;
                }

                // Wide luminous cyan energy beam column pouring into the city
                var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
                beam.transform.SetParent(plat.transform, false);
                beam.transform.localPosition = new Vector3(0f, -basePos.y * 0.5f, 0f);
                beam.transform.localScale = new Vector3(11f, basePos.y, 11f);
                Destroy(beam.GetComponent<Collider>());
                beam.GetComponent<MeshRenderer>().sharedMaterial = beamMat;
            }

            // Valmora Highway Runway built from uniform 8m voxel tiles
            for (int z = -256; z <= -48; z += 8)
            {
                for (int x = -8; x <= 8; x += 8)
                {
                    var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    tile.transform.position = new Vector3(x, 1f, z);
                    tile.transform.localScale = Vector3.one * 8f;
                    Destroy(tile.GetComponent<Collider>());
                    tile.GetComponent<MeshRenderer>().sharedMaterial = runwayMat;
                }
                if (z % 24 == 0)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var lamp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        lamp.transform.position = new Vector3(side * 12f, 6f, z);
                        lamp.transform.localScale = Vector3.one * 1.6f;
                        Destroy(lamp.GetComponent<Collider>());
                        lamp.GetComponent<MeshRenderer>().sharedMaterial = lampMat;
                    }
                }
            }

            // Dense Valmora voxel city towers
            for (int b = 0; b < 68; b++)
            {
                float x = Random.Range(-220f, 220f);
                if (Mathf.Abs(x) < 26f) x += (x >= 0f ? 30f : -30f);
                float z = Random.Range(-250f, 180f);
                int stories = Random.Range(2, 6);
                for (int y = 0; y < stories; y++)
                {
                    var blk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    blk.transform.position = new Vector3(x, 5f + y * 10f, z);
                    blk.transform.localScale = Vector3.one * 10f;
                    Destroy(blk.GetComponent<Collider>());
                    blk.GetComponent<MeshRenderer>().sharedMaterial = cityMat;
                }
            }
        }

        private void SpawnPlayer()
        {
            var go = new GameObject("Kite_PatchworkFighter");
            go.transform.position = new Vector3(0f, 75f, -140f);
            PlayerPlane = go.AddComponent<VoxelPlane>();
            Player = go.AddComponent<FlightController>();

            var cam = Camera.main;
            if (cam != null)
            {
                _camTf = cam.transform;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Palette.SkyZenith;
                cam.fieldOfView = 60f;
                cam.farClipPlane = 2600f;
            }
        }

        private void SpawnTargets()
        {
            foreach (var t in Targets)
            {
                if (t != null) Destroy(t.gameObject);
            }
            Targets.Clear();

            Vector3[] positions =
            {
                new(-60f, 75f, 40f),
                new(60f, 85f, 60f),
                new(0f, 95f, 110f),
                new(-90f, 85f, 140f),
                new(90f, 90f, 150f)
            };

            for (int i = 0; i < positions.Length; i++)
            {
                var go = new GameObject(i < 3 ? $"Drone_{i + 1}" : $"Rebuilder_{i - 2}");
                go.transform.position = positions[i];
                var vt = go.AddComponent<VoxelTarget>();
                vt.isLatticeLinked = i >= 3;
                Targets.Add(vt);
            }

            TargetsRemaining = Targets.Count;
            Player.CycleTarget(Targets);
        }

        private void HandleTargetDestroyed(VoxelTarget target, int salvage)
        {
            SalvageBlocks += salvage;
            TargetsRemaining = Targets.FindAll(t => t != null && t.IsAlive).Count;
            if (!IsCampaignMode)
            {
                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Pip,
                    target.isLatticeLinked ? "Core hit! Rebuilder is down for good." : "Splash one! Keep moving, Kite.", 3.5f);

                if (TargetsRemaining <= 0)
                {
                    State = LoopState.Won;
                    EndSummaryText = "SKIRMISH CLEAR";
                    DialogueSystem.Instance.Enqueue(SpeakerId.Varga, "Sky's clear. Bring that patchwork bird home.", 4f);
                }
            }
            if (Player.CurrentTarget == target)
            {
                Player.CycleTarget(Targets);
            }
        }

        private void Update()
        {
            UpdateCamera();
            if (CheckpointToastTimer > 0f) CheckpointToastTimer -= Time.deltaTime;
            if (State != LoopState.Playing) return;

            MissionTimer += Time.deltaTime;
            bool combatActive = !IsCampaignMode || (Sequencer != null && Sequencer.CurrentMode == MissionMode.Combat);
            if (combatActive) UpdateIncomingMissilePressure();

            if (PlayerPlane.IsDestroyed)
            {
                State = LoopState.Lost;
                EndSummaryText = "AIRCRAFT LOST";
                DialogueSystem.Instance.ClearAndPlay(SpeakerId.Varga, "Kite's down! Rescue boats, move!", 4f);
            }
        }

        private void UpdateIncomingMissilePressure()
        {
            if (!Player.IsLockedOnByEnemy)
            {
                _lockCountdown -= Time.deltaTime;
                if (_lockCountdown <= 0f)
                {
                    Player.IsLockedOnByEnemy = true;
                    _lockImpactTimer = 4.5f;
                    _lockCountdown = 15f;
                    RadioLine = "Anvil: Missile lock on your six! Pop flares (R / X)!";
                }
            }
            else
            {
                _lockImpactTimer -= Time.deltaTime;
                if (_lockImpactTimer <= 0f)
                {
                    Player.IsLockedOnByEnemy = false;
                    Vector3 side = Random.value > 0.5f ? Player.transform.right : -Player.transform.right;
                    PlayerPlane.DamageAtWorldPoint(Player.transform.position + side * 2f, 4);
                    RadioLine = "Pip: Wing hit! Compensate roll!";
                }
            }
        }

        private void UpdateCamera()
        {
            if (_camTf == null || Player == null) return;

            if (State == LoopState.Briefing)
            {
                // Ace Combat-style live 3D camera flyover during Pre-Sortie Briefing
                float t = Time.time * 0.14f;
                Vector3 focus = CurrentMissionNumber == 3 ? new Vector3(0f, 35f, 220f) : new Vector3(0f, 75f, 20f);
                Vector3 orbitPos = focus + new Vector3(Mathf.Cos(t) * 210f, 95f + Mathf.Sin(t * 1.5f) * 20f, Mathf.Sin(t) * 210f);
                _camTf.position = Vector3.Lerp(_camTf.position, orbitPos, 2.5f * Time.deltaTime);
                _camTf.rotation = Quaternion.Slerp(_camTf.rotation, Quaternion.LookRotation(focus - _camTf.position, Vector3.up), 3f * Time.deltaTime);
                return;
            }

            if (_cutFollowTarget != null)
            {
                Vector3 desired = _cutFollowTarget.TransformPoint(_cutFollowOffset);
                _camTf.position = Vector3.Lerp(_camTf.position, desired, 9f * Time.deltaTime);
                Vector3 lookAt = _cutLookTarget != null ? _cutLookTarget.position : _cutFollowTarget.position;
                _camTf.rotation = Quaternion.Slerp(_camTf.rotation, Quaternion.LookRotation(lookAt - _camTf.position, Vector3.up), 10f * Time.deltaTime);
                return;
            }

            if (_customCutPos.HasValue && _customCutLook.HasValue)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, 1f, Time.deltaTime / 2.2f);
                float ease = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);
                _camTf.position = Vector3.Lerp(_cutStartPos, _customCutPos.Value, ease);
                Quaternion targetRot = Quaternion.LookRotation(_customCutLook.Value - _customCutPos.Value, Vector3.up);
                _camTf.rotation = Quaternion.Slerp(_cutStartRot, targetRot, ease);
                return;
            }

            if (_introOverviewCamera)
            {
                float t = Mathf.Clamp01(Sequencer != null ? Sequencer.BeatElapsed / 6.2f : 1f);
                float ease = Mathf.SmoothStep(0f, 1f, t);
                Vector3 startPos = new Vector3(-65f, 115f, -40f);
                Vector3 endPos = Player.transform.position - Player.transform.forward * 19f + Player.transform.up * 6f + Player.transform.right * 8f;
                _camTf.position = Vector3.Lerp(startPos, endPos, ease);
                Vector3 lookTarget = Vector3.Lerp(new Vector3(0f, 55f, 60f), Player.transform.position + Vector3.up * 2f, ease);
                _camTf.rotation = Quaternion.LookRotation(lookTarget - _camTf.position, Vector3.up);
                return;
            }

            Quaternion lookRot = Quaternion.Euler(Player.FreeLookAngles.y, Player.FreeLookAngles.x, 0f);
            Vector3 orbitOffset = Player.transform.rotation * lookRot * new Vector3(0f, 5.0f, -16.5f);
            Vector3 chasePos = Player.transform.position + orbitOffset;
            Vector3 chaseLook = (Player.FollowTargetHeld && Player.CurrentTarget != null && Player.CurrentTarget.IsAlive && !Player.IsFreeLooking)
                ? Player.CurrentTarget.transform.position
                : (Player.FreeLookAngles.sqrMagnitude > 4f
                    ? Player.transform.position + Vector3.up * 1.5f
                    : Player.transform.position + Player.transform.forward * 30f);
            Quaternion chaseRot = Quaternion.LookRotation(chaseLook - chasePos, Player.transform.up);

            if (_cutsceneVesselFocus != null)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, 1f, Time.deltaTime / 2.0f);
                float ease = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);

                Vector3 toVessel = (_cutsceneVesselFocus.position - Player.transform.position).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, toVessel).normalized;
                Vector3 cutPos = Player.transform.position - toVessel * 48f + side * 22f - Vector3.up * 6f;
                Vector3 cutLook = Player.transform.position + toVessel * 26f + Vector3.up * 18f;
                Quaternion cutRot = Quaternion.LookRotation(cutLook - cutPos, Vector3.up);

                _camTf.position = Vector3.Lerp(_cutStartPos, cutPos, ease);
                _camTf.rotation = Quaternion.Slerp(_cutStartRot, cutRot, ease);
                return;
            }

            if (_cutsceneDroneFocus != null)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, 1f, Time.deltaTime / 1.8f);
                float ease = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);

                Vector3 cutPos = Player.transform.position + Player.transform.forward * 22f + Player.transform.right * 12f + Vector3.up * 5f;
                Vector3 cutLook = Vector3.Lerp(Player.transform.position, _cutsceneDroneFocus.position, 0.45f);
                Quaternion cutRot = Quaternion.LookRotation(cutLook - cutPos, Vector3.up);

                _camTf.position = Vector3.Lerp(_cutStartPos, cutPos, ease);
                _camTf.rotation = Quaternion.Slerp(_cutStartRot, cutRot, ease);
                return;
            }

            if (_cutscenePillarFocus != null)
            {
                _cutsceneBlend = Mathf.MoveTowards(_cutsceneBlend, 1f, Time.deltaTime / 2.0f);
                float ease = Mathf.SmoothStep(0f, 1f, _cutsceneBlend);

                Vector3 toPillar = (_cutscenePillarFocus.position - Player.transform.position).normalized;
                Vector3 side = Vector3.Cross(Vector3.up, toPillar).normalized;
                Vector3 cutPos = Player.transform.position - toPillar * 38f + side * 14f + Vector3.up * 5f;
                Vector3 cutLook = Player.transform.position + toPillar * 12f + Vector3.up * 6f;
                Quaternion cutRot = Quaternion.LookRotation(cutLook - cutPos, Vector3.up);

                _camTf.position = Vector3.Lerp(_cutStartPos, cutPos, ease);
                _camTf.rotation = Quaternion.Slerp(_cutStartRot, cutRot, ease);
                return;
            }

            _camTf.position = Vector3.Lerp(_camTf.position, chasePos, 10f * Time.deltaTime);
            _camTf.rotation = Quaternion.Slerp(_camTf.rotation, chaseRot, 12f * Time.deltaTime);
        }

        public void RepairPlayerWithSalvage()
        {
            if (SalvageBlocks < 5) return;
            int fixedCount = PlayerPlane.RepairMissingWithSalvage(Palette.PatchMismatched, 5);
            if (fixedCount > 0) SalvageBlocks -= 5;
        }

        public void ResetCampaignFromBeginning()
        {
            SalvageBlocks = 0;
            _mission1.Cleanup();
            _mission2.Cleanup();
            _mission3.Cleanup();
            DialogueSystem.Instance.ClearAll();
            StartMission1();
        }

        public void RestartMission()
        {
            if (IsCampaignMode && CurrentMissionNumber == 3) StartMission3();
            else if (IsCampaignMode && CurrentMissionNumber == 2) StartMission2();
            else if (IsCampaignMode) StartMission1();
            else StartSkirmish();
        }
    }
}
